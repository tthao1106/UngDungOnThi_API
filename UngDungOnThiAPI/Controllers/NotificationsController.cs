using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UngDungOnThiAPI.DataAccess;

namespace UngDungOnThiAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public sealed class NotificationsController : ControllerBase
{
    private readonly StudyAppContext _context;

    public NotificationsController(StudyAppContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetMine()
    {
        var accountId = CurrentAccountId();
        var notifications = await _context.UserNotifications
            .Where(item => item.AccountId == accountId)
            .OrderByDescending(item => item.ReceivedDate)
            .Select(item => new
            {
                item.NotificationId,
                item.Notification.Title,
                item.Notification.Content,
                item.Notification.NotificationType,
                item.Notification.SentDate,
                item.ReceivedDate,
                IsRead = item.IsRead == 1
            })
            .ToListAsync();

        return Ok(notifications);
    }

    [HttpPost("{notificationId}/read")]
    public async Task<IActionResult> MarkRead(string notificationId)
    {
        var accountId = CurrentAccountId();
        var recipient = await _context.UserNotifications
            .FirstOrDefaultAsync(item =>
                item.NotificationId == notificationId
                && item.AccountId == accountId);
        if (recipient is null)
        {
            return NotFound();
        }

        if (recipient.IsRead != 1)
        {
            recipient.IsRead = 1;
            recipient.ReadDate = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }

        return NoContent();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead()
    {
        var accountId = CurrentAccountId();
        var unreadNotifications = await _context.UserNotifications
            .Where(item => item.AccountId == accountId && item.IsRead != 1)
            .ToListAsync();
        var readAt = DateTime.UtcNow;
        foreach (var recipient in unreadNotifications)
        {
            recipient.IsRead = 1;
            recipient.ReadDate = readAt;
        }

        if (unreadNotifications.Count > 0)
        {
            await _context.SaveChangesAsync();
        }

        return NoContent();
    }

    private string CurrentAccountId() =>
        User.FindFirstValue(JwtRegisteredClaimNames.Sub)
        ?? User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new UnauthorizedAccessException("Token không có mã tài khoản.");
}
