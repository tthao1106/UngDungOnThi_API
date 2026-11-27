using Microsoft.EntityFrameworkCore;
using UngDungOnThiAPI.DataAccess;
using UngDungOnThiAPI.Models.Entities;

namespace UngDungOnThiAPI.Services;

public sealed class NotificationScheduler : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(15);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NotificationScheduler> _logger;

    public NotificationScheduler(
        IServiceScopeFactory scopeFactory,
        ILogger<NotificationScheduler> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval);
        do
        {
            await DispatchDueNotifications(stoppingToken);
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task DispatchDueNotifications(CancellationToken stoppingToken)
    {
        List<string> dueIds;
        using (var scope = _scopeFactory.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<StudyAppContext>();
            dueIds = await context.Notifications
                .Where(notification => !notification.IsSent
                    && notification.SentDate != null
                    && notification.SentDate <= DateTime.UtcNow)
                .OrderBy(notification => notification.SentDate)
                .Select(notification => notification.NotificationId)
                .Take(100)
                .ToListAsync(stoppingToken);
        }

        foreach (var notificationId in dueIds)
        {
            stoppingToken.ThrowIfCancellationRequested();
            try
            {
                await Dispatch(notificationId, stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(
                    exception,
                    "Failed to send scheduled notification {NotificationId}.",
                    notificationId);
            }
        }
    }

    private async Task Dispatch(string notificationId, CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<StudyAppContext>();
        var notification = await context.Notifications
            .FirstOrDefaultAsync(
                item => item.NotificationId == notificationId
                    && !item.IsSent
                    && item.SentDate != null
                    && item.SentDate <= DateTime.UtcNow,
                stoppingToken);
        if (notification is null)
        {
            return;
        }

        var recipients = context.Accounts
            .Where(account => account.Status == 1);
        var schoolIds = notification.SchoolId?
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (schoolIds is { Length: > 0 })
        {
            recipients = recipients.Where(
                account => account.SchoolId != null && schoolIds.Contains(account.SchoolId));
        }

        var roleNames = notification.AudienceRoleNames?
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (roleNames is { Length: > 0 })
        {
            recipients = recipients.Where(
                account => roleNames.Contains(account.Role.RoleName));
        }

        var accountIds = await recipients
            .Select(account => account.AccountId)
            .ToListAsync(stoppingToken);
        var receivedAt = DateTime.UtcNow;
        foreach (var accountId in accountIds)
        {
            context.UserNotifications.Add(new UserNotification
            {
                NotificationId = notification.NotificationId,
                AccountId = accountId,
                IsRead = 0,
                ReceivedDate = receivedAt
            });
        }

        notification.RecipientCount = accountIds.Count;
        notification.IsSent = true;
        await context.SaveChangesAsync(stoppingToken);

        var notificationPushService = scope.ServiceProvider
            .GetRequiredService<NotificationPushService>();
        await notificationPushService.SendToAccountsAsync(
            accountIds,
            notification.NotificationId,
            notification.Title,
            notification.Content,
            stoppingToken);
    }
}
