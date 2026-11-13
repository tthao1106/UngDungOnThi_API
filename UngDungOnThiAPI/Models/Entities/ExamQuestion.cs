using System;
using System.Collections.Generic;

namespace UngDungOnThiAPI.Models.Entities;

public partial class ExamQuestion
{
    public string ExamId { get; set; } = null!;

    public string QuestionId { get; set; } = null!;

    public int QuestionOrder { get; set; }

    public int? PartNumber { get; set; }

    public virtual Exam Exam { get; set; } = null!;

    public virtual Question Question { get; set; } = null!;
}
