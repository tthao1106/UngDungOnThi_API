using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace UngDungOnThiAPI.Models.Entities;

[Table("ASSIGNMENT")]
public class Assignment
{
    [Key] public string AssignmentId { get; set; } = null!;
    public string Title { get; set; } = "";
    public string ExamId { get; set; } = null!;
    public string ClassName { get; set; } = "";
    public string TeacherId { get; set; } = null!;
    public string SchoolId { get; set; } = null!;
    public string SubjectId { get; set; } = null!;
    public DateTime StartTime { get; set; }   
    public DateTime DueTime { get; set; }     
    public string? Note { get; set; }
    public DateTime CreatedDate { get; set; }
    public string Status { get; set; } = "ACTIVE";
}


[Table("ASSIGNMENT_SUBMISSION")]
public class AssignmentSubmission
{
    [Key] public string SubmissionId { get; set; } = null!;
    public string AssignmentId { get; set; } = null!;
    public string StudentId { get; set; } = null!;
    public string Content { get; set; } = "";
    public DateTime SubmittedDate { get; set; }
    public double? Score { get; set; }
    public string? Comment { get; set; }

    public string Status { get; set; } = "SUBMITTED";
    public DateTime? GradedDate { get; set; }
}
