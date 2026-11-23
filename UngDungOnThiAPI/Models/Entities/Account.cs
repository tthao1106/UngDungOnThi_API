using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace UngDungOnThiAPI.Models.Entities;

public partial class Account
{
    public string? FirebaseUid { get; set; }
    public string AccountId { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string? Password { get; set; }

    public string FullName { get; set; } = null!;

    public string? Avatar { get; set; }

    public string RoleId { get; set; } = null!;

    public string? SchoolId { get; set; }

    public string? SubjectId { get; set; }

    public DateOnly? AppointmentDate { get; set; }

    public int Status { get; set; }

    public DateTime CreatedDate { get; set; }

    public virtual ICollection<AdminLog> AdminLogs { get; set; } = new List<AdminLog>();

    public virtual ICollection<Attempt> Attempts { get; set; } = new List<Attempt>();

    public virtual ICollection<Device> Devices { get; set; } = new List<Device>();

    public virtual ICollection<Exam> Exams { get; set; } = new List<Exam>();

    public virtual ICollection<Notification> Notifications { get; set; } = new List<Notification>();

    public virtual ICollection<Question> Questions { get; set; } = new List<Question>();

    public virtual ICollection<Report> Reports { get; set; } = new List<Report>();

    public virtual Role Role { get; set; } = null!;

    public virtual School? School { get; set; }

    public virtual ICollection<StudyMaterial> StudyMaterials { get; set; } = new List<StudyMaterial>();

    public virtual ICollection<StudyPlan> StudyPlans { get; set; } = new List<StudyPlan>();

    public virtual ICollection<StudySession> StudySessions { get; set; } = new List<StudySession>();

    public virtual Subject? Subject { get; set; }

    public virtual ICollection<UserNotification> UserNotifications { get; set; } = new List<UserNotification>();
}
