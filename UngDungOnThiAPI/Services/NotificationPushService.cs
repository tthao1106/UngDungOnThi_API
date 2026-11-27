using FirebaseAdmin.Messaging;
using Microsoft.EntityFrameworkCore;
using UngDungOnThiAPI.DataAccess;
using FirebaseNotification = FirebaseAdmin.Messaging.Notification;

namespace UngDungOnThiAPI.Services;

public sealed class NotificationPushService
{
    private const int MaximumBatchSize = 500;
    private readonly StudyAppContext _context;
    private readonly ILogger<NotificationPushService> _logger;

    public NotificationPushService(
        StudyAppContext context,
        ILogger<NotificationPushService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task SendToAccountsAsync(
        IEnumerable<string> accountIds,
        string notificationId,
        string title,
        string content,
        CancellationToken cancellationToken = default)
    {
        var recipientIds = accountIds.Distinct().ToArray();
        if (recipientIds.Length == 0)
        {
            return;
        }

        var tokens = new List<string>();
        foreach (var accountBatch in recipientIds.Chunk(MaximumBatchSize))
        {
            tokens.AddRange(await _context.Devices
                .Where(device => device.Fcmtoken != null
                    && device.Fcmtoken != ""
                    && accountBatch.Contains(device.AccountId))
                .Select(device => device.Fcmtoken!)
                .ToListAsync(cancellationToken));
        }

        foreach (var tokenBatch in tokens.Distinct().Chunk(MaximumBatchSize))
        {
            var message = new MulticastMessage
            {
                Tokens = tokenBatch,
                Notification = new FirebaseNotification
                {
                    Title = title,
                    Body = content
                },
                Data = new Dictionary<string, string>
                {
                    ["notificationId"] = notificationId
                }
            };

            BatchResponse response;
            try
            {
                response = await FirebaseMessaging.DefaultInstance
                    .SendEachForMulticastAsync(message, cancellationToken);
            }
            catch (FirebaseMessagingException exception)
            {
                _logger.LogError(
                    exception,
                    "Failed to send push notification {NotificationId}.",
                    notificationId);
                continue;
            }

            for (var index = 0; index < response.Responses.Count; index++)
            {
                var sendResponse = response.Responses[index];
                if (sendResponse.IsSuccess || sendResponse.Exception is null)
                {
                    continue;
                }

                if (sendResponse.Exception is FirebaseMessagingException messagingException
                    && messagingException.MessagingErrorCode == MessagingErrorCode.Unregistered)
                {
                    await _context.Devices
                        .Where(device => device.Fcmtoken == tokenBatch[index])
                        .ExecuteDeleteAsync(cancellationToken);
                }

                _logger.LogWarning(
                    sendResponse.Exception,
                    "Push delivery failed for notification {NotificationId}.",
                    notificationId);
            }
        }
    }
}
