using System;
using System.Collections.Generic;

namespace UngDungOnThiAPI.Models.Entities;

public partial class UserNotification
{
    public string NotificationId { get; set; } = null!;

    public string AccountId { get; set; } = null!;

    public int IsRead { get; set; }

    public DateTime ReceivedDate { get; set; }

    public DateTime? ReadDate { get; set; }

    public virtual Account Account { get; set; } = null!;

    public virtual Notification Notification { get; set; } = null!;
}
