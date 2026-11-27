using System;
using System.Collections.Generic;

namespace UngDungOnThiAPI.Models.Entities;

public partial class Exam
{
    public string ExamId { get; set; } = null!;

    public string ExamName { get; set; } = null!;

    public string? Description { get; set; }

    public int? Duration { get; set; }

    public int? TotalQuestions { get; set; }

    public string ScopeType { get; set; } = null!;

    public string? SchoolId { get; set; }

    public string? AccountId { get; set; }

    public string? ExamType { get; set; }

    public DateTime? CreatedDate { get; set; }

    public int? Status { get; set; }

    public string? SubjectId { get; set; }

    public virtual Account? Account { get; set; }

    public virtual ICollection<Attempt> Attempts { get; set; } = new List<Attempt>();

    public virtual ICollection<ExamQuestion> ExamQuestions { get; set; } = new List<ExamQuestion>();

    public virtual School? School { get; set; }

    public virtual Subject? Subject { get; set; }
    public bool IsDeleted { get; set; } = false;


    public string ApprovalStatus { get; set; } = "APPROVED";

    public string? RejectReason { get; set; }
}
