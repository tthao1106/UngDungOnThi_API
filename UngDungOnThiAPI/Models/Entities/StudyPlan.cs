using System;
using System.Collections.Generic;

namespace UngDungOnThiAPI.Models.Entities;

public partial class StudyPlan
{
    public string StudyPlanId { get; set; } = null!;

    public string AccountId { get; set; } = null!;

    public string? PlanName { get; set; }

    public DateTime? StartDate { get; set; }

    public DateTime? TargetExamDate { get; set; }

    public string? Goal { get; set; }

    public string? PlanStatus { get; set; }

    public virtual Account Account { get; set; } = null!;

    public virtual ICollection<StudyPlanDetail> StudyPlanDetails { get; set; } = new List<StudyPlanDetail>();
}
