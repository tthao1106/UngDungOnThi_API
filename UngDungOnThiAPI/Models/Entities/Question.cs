using System;
using System.Collections.Generic;

namespace UngDungOnThiAPI.Models.Entities;

public partial class Question
{
    public string QuestionId { get; set; } = null!;

    public string QuestionContent { get; set; } = null!;

    public string? QuestionType { get; set; }

    public string? Difficulty { get; set; }

    public string ScopeType { get; set; } = null!;

    public string? SchoolId { get; set; }

    public string? Explanation { get; set; }

    public string? TopicId { get; set; }

    public string? ImageSource { get; set; }

    public string AccountId { get; set; } = null!;

    public string? ImageAnswer { get; set; }

    // Quy trình duyệt của Giáo viên / Trưởng bộ môn: DRAFT, PENDING, APPROVED, REJECTED, HIDDEN
    public string ApprovalStatus { get; set; } = "APPROVED";

    public string? RejectReason { get; set; }

    public DateTime? CreatedDate { get; set; }

    public virtual Account Account { get; set; } = null!;

    public virtual ICollection<Answer> Answers { get; set; } = new List<Answer>();

    public virtual ICollection<ExamQuestion> ExamQuestions { get; set; } = new List<ExamQuestion>();

    public virtual School? School { get; set; }

    public virtual ICollection<StudentAnswer> StudentAnswers { get; set; } = new List<StudentAnswer>();

    public virtual Topic? Topic { get; set; }
}
