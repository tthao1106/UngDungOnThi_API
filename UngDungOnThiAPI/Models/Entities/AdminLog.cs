using System;
using System.Collections.Generic;

namespace UngDungOnThiAPI.Models.Entities;

public partial class AdminLog
{
    public string LogId { get; set; } = null!;

    public string? AccountId { get; set; }

    public string? Action { get; set; }

    public string? AffectedTable { get; set; }

    public DateTime? ActionTime { get; set; }

    public virtual Account? Account { get; set; }
}
