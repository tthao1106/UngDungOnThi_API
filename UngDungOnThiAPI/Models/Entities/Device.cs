using System;
using System.Collections.Generic;

namespace UngDungOnThiAPI.Models.Entities;

public partial class Device
{
    public string DeviceId { get; set; } = null!;

    public string AccountId { get; set; } = null!;

    public string? Fcmtoken { get; set; }

    public string? DeviceName { get; set; }

    public string? OperatingSystem { get; set; }

    public DateTime LastActive { get; set; }

    public virtual Account Account { get; set; } = null!;
}
