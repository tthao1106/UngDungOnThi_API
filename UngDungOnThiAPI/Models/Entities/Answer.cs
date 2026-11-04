using System;
using System.Collections.Generic;

namespace UngDungOnThiAPI.Models.Entities;

public partial class Answer
{
    public string AnswerId { get; set; } = null!;

    public string AnswerContent { get; set; } = null!;

    public string AnswerLetter { get; set; } = null!;

    public int? IsCorrect { get; set; }

    public string QuestionId { get; set; } = null!;

    public virtual Question Question { get; set; } = null!;

    public virtual ICollection<StudentAnswer> StudentAnswers { get; set; } = new List<StudentAnswer>();
}
