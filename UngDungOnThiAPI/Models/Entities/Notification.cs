using System;
using System.Collections.Generic;

namespace UngDungOnThiAPI.Models.Entities;

public partial class Notification
{
    public string NotificationId { get; set; } = null!;

    public string Title { get; set; } = null!;

    public string Content { get; set; } = null!;

    public string NotificationType { get; set; } = null!;

    public DateTime CreatedDate { get; set; }

    public DateTime? SentDate { get; set; }

    public bool IsSent { get; set; } = true;

    public int RecipientCount { get; set; }

    public string? AudienceRoleNames { get; set; }

    public string? SchoolId { get; set; }

    public string CreatedBy { get; set; } = null!;

    public virtual Account CreatedByNavigation { get; set; } = null!;

    public virtual ICollection<UserNotification> UserNotifications { get; set; } = new List<UserNotification>();
}
