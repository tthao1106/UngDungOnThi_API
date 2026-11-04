using System;
using System.Collections.Generic;

namespace UngDungOnThiAPI.Models.Entities;

public partial class StudentAnswer
{
    public string StudentAnswerId { get; set; } = null!;

    public string AttemptId { get; set; } = null!;

    public string QuestionId { get; set; } = null!;

    public string? AnswerId { get; set; }

    public int? IsCorrect { get; set; }

    public int? IsMarked { get; set; }

    public string? AnsweredAt { get; set; }

    public virtual Answer? Answer { get; set; }

    public virtual Attempt Attempt { get; set; } = null!;

    public virtual Question Question { get; set; } = null!;
}
