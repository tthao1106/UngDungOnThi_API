using System;
using System.Collections.Generic;

namespace UngDungOnThiAPI.Models.Entities;

public partial class Topic
{
    public string TopicId { get; set; } = null!;

    public string TopicName { get; set; } = null!;

    public string SubjectId { get; set; } = null!;

    public string? Description { get; set; }

    public int? Status { get; set; }

    public virtual ICollection<Question> Questions { get; set; } = new List<Question>();

    public virtual ICollection<StudyPlanDetail> StudyPlanDetails { get; set; } = new List<StudyPlanDetail>();

    public virtual Subject Subject { get; set; } = null!;
}
