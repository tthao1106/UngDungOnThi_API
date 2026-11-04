using System;
using System.Collections.Generic;

namespace UngDungOnThiAPI.Models.Entities;

public partial class StudySession
{
    public string StudySessionId { get; set; } = null!;

    public string AccountId { get; set; } = null!;

    public DateTime StartTime { get; set; }

    public DateTime? EndTime { get; set; }

    public int TotalDuration { get; set; }

    public string? Status { get; set; }

    public int StudyDuration { get; set; }

    public int BreakDuration { get; set; }

    public int TotalCycles { get; set; }

    public int CurrentCycle { get; set; }

    public virtual Account Account { get; set; } = null!;
}
