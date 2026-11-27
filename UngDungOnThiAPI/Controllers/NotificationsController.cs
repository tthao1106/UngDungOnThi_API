using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UngDungOnThiAPI.DataAccess;
using UngDungOnThiAPI.Models.Entities;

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

    [HttpDelete("{notificationId}")]
    public async Task<IActionResult> DeleteMine(string notificationId)
    {
        var recipient = await _context.UserNotifications
            .FirstOrDefaultAsync(item =>
                item.NotificationId == notificationId
                && item.AccountId == CurrentAccountId());
        if (recipient is null)
        {
            return NotFound();
        }

        _context.UserNotifications.Remove(recipient);
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("device")]
    public async Task<IActionResult> RegisterDevice(DeviceRegistrationInput input)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var accountId = CurrentAccountId();
        var devices = await _context.Devices
            .Where(device => device.Fcmtoken == input.Token)
            .ToListAsync();
        var device = devices.FirstOrDefault();
        if (device is null)
        {
            device = new Device
            {
                DeviceId = Guid.NewGuid().ToString("N"),
                AccountId = accountId,
                Fcmtoken = input.Token,
                LastActive = DateTime.UtcNow
            };
            _context.Devices.Add(device);
        }
        else
        {
            device.AccountId = accountId;
            device.LastActive = DateTime.UtcNow;
            _context.Devices.RemoveRange(devices.Skip(1));
        }

        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("device/unregister")]
    public async Task<IActionResult> UnregisterDevice(DeviceRegistrationInput input)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var accountId = CurrentAccountId();
        var devices = await _context.Devices
            .Where(device =>
                device.AccountId == accountId && device.Fcmtoken == input.Token)
            .ToListAsync();
        if (devices.Count > 0)
        {
            _context.Devices.RemoveRange(devices);
            await _context.SaveChangesAsync();
        }

        return NoContent();
    }

    private string CurrentAccountId() =>
        User.FindFirstValue(JwtRegisteredClaimNames.Sub)
        ?? User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new UnauthorizedAccessException("Token không có mã tài khoản.");
}

public sealed class DeviceRegistrationInput
{
    [System.ComponentModel.DataAnnotations.Required]
    public string Token { get; set; } = "";
}
