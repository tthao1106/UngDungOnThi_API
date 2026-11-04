using System;
using System.Collections.Generic;

namespace UngDungOnThiAPI.Models.Entities;

public partial class Attempt
{
    public string AttemptId { get; set; } = null!;

    public string AccountId { get; set; } = null!;

    public string ExamId { get; set; } = null!;

    public string? StartTime { get; set; }

    public string? EndTime { get; set; }

    public double? Score { get; set; }

    public string? AttemptStatus { get; set; }

    public virtual Account Account { get; set; } = null!;

    public virtual Exam Exam { get; set; } = null!;

    public virtual ICollection<StudentAnswer> StudentAnswers { get; set; } = new List<StudentAnswer>();
}
