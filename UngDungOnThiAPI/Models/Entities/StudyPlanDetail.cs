using System;
using System.Collections.Generic;

namespace UngDungOnThiAPI.Models.Entities;

public partial class StudyPlanDetail
{
    public string StudyPlanDetailId { get; set; } = null!;

    public string StudyPlanId { get; set; } = null!;

    public string SubjectId { get; set; } = null!;

    public string? TopicId { get; set; }

    public DateTime? StudyDate { get; set; }

    public string? Content { get; set; }

    public string? Status { get; set; }

    public string? Note { get; set; }

    public virtual StudyPlan StudyPlan { get; set; } = null!;

    public virtual Subject Subject { get; set; } = null!;

    public virtual Topic? Topic { get; set; }
}
