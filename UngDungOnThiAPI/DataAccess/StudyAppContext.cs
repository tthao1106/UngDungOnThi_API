using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using UngDungOnThiAPI.Models.Entities;

namespace UngDungOnThiAPI.DataAccess;

public partial class StudyAppContext : DbContext
{
    public StudyAppContext(DbContextOptions<StudyAppContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Account> Accounts { get; set; }

    public virtual DbSet<AdminLog> AdminLogs { get; set; }

    public virtual DbSet<Answer> Answers { get; set; }

    public virtual DbSet<Attempt> Attempts { get; set; }

    public virtual DbSet<Device> Devices { get; set; }

    public virtual DbSet<Exam> Exams { get; set; }

    public virtual DbSet<ExamQuestion> ExamQuestions { get; set; }

    public virtual DbSet<Notification> Notifications { get; set; }

    public virtual DbSet<Assignment> Assignments { get; set; }

    public virtual DbSet<AssignmentSubmission> AssignmentSubmissions { get; set; }

    public virtual DbSet<Question> Questions { get; set; }

    public virtual DbSet<Report> Reports { get; set; }

    public virtual DbSet<Role> Roles { get; set; }

    public virtual DbSet<School> Schools { get; set; }

    public virtual DbSet<StudentAnswer> StudentAnswers { get; set; }

    public virtual DbSet<StudyMaterial> StudyMaterials { get; set; }

    public virtual DbSet<StudyPlan> StudyPlans { get; set; }

    public virtual DbSet<StudyPlanDetail> StudyPlanDetails { get; set; }

    public virtual DbSet<StudySession> StudySessions { get; set; }

    public virtual DbSet<Subject> Subjects { get; set; }

    public virtual DbSet<Topic> Topics { get; set; }

    public virtual DbSet<UserNotification> UserNotifications { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Account>(entity =>
        {
            entity.ToTable("ACCOUNT");

            entity.HasIndex(e => e.Email, "IX_ACCOUNT_Email").IsUnique();

            entity.Property(e => e.AccountId).HasColumnName("AccountID");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(e => e.RoleId).HasColumnName("RoleID");
            entity.Property(e => e.SchoolId).HasColumnName("SchoolID");
            entity.Property(e => e.Status).HasDefaultValue(1);
            entity.Property(e => e.SubjectId).HasColumnName("SubjectID");

            entity.HasOne(d => d.Role).WithMany(p => p.Accounts)
                .HasForeignKey(d => d.RoleId)
                .OnDelete(DeleteBehavior.ClientSetNull);

            entity.HasOne(d => d.School).WithMany(p => p.Accounts).HasForeignKey(d => d.SchoolId);

            entity.HasOne(d => d.Subject).WithMany(p => p.Accounts).HasForeignKey(d => d.SubjectId);
        });

        modelBuilder.Entity<AdminLog>(entity =>
        {
            entity.HasKey(e => e.LogId);

            entity.ToTable("ADMIN_LOG");

            entity.Property(e => e.LogId).HasColumnName("LogID");
            entity.Property(e => e.AccountId).HasColumnName("AccountID");

            entity.HasOne(d => d.Account).WithMany(p => p.AdminLogs).HasForeignKey(d => d.AccountId);
        });

        modelBuilder.Entity<Answer>(entity =>
        {
            entity.HasKey(e => new { e.AnswerId, e.QuestionId });

            entity.ToTable("ANSWER");

            entity.HasIndex(e => e.QuestionId, "IX_Answer_Question");

            entity.Property(e => e.AnswerId).HasColumnName("AnswerID");
            entity.Property(e => e.QuestionId).HasColumnName("QuestionID");

            entity.HasOne(d => d.Question).WithMany(p => p.Answers)
                .HasForeignKey(d => d.QuestionId)
                .OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<Attempt>(entity =>
        {
            entity.ToTable("ATTEMPT");

            entity.HasIndex(e => e.AccountId, "IX_Attempt_Account");

            entity.Property(e => e.AttemptId).HasColumnName("AttemptID");
            entity.Property(e => e.AccountId).HasColumnName("AccountID");
            entity.Property(e => e.ExamId).HasColumnName("ExamID");

            entity.HasOne(d => d.Account).WithMany(p => p.Attempts)
                .HasForeignKey(d => d.AccountId)
                .OnDelete(DeleteBehavior.ClientSetNull);

            entity.HasOne(d => d.Exam).WithMany(p => p.Attempts)
                .HasForeignKey(d => d.ExamId)
                .OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<Device>(entity =>
        {
            entity.ToTable("DEVICE");

            entity.Property(e => e.DeviceId).HasColumnName("DeviceID");
            entity.Property(e => e.AccountId).HasColumnName("AccountID");
            entity.Property(e => e.Fcmtoken).HasColumnName("FCMToken");
            entity.Property(e => e.LastActive).HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasOne(d => d.Account).WithMany(p => p.Devices).HasForeignKey(d => d.AccountId);
        });

        modelBuilder.Entity<Exam>(entity =>
        {
            entity.ToTable("EXAM");

            entity.Property(e => e.ExamId).HasColumnName("ExamID");
            entity.Property(e => e.AccountId).HasColumnName("AccountID");
            entity.Property(e => e.SchoolId).HasColumnName("SchoolID");
            entity.Property(e => e.ScopeType).HasDefaultValue("SYSTEM");
            entity.Property(e => e.Status).HasDefaultValue(1);
            entity.Property(e => e.SubjectId).HasColumnName("SubjectID");
            entity.Property(e => e.IsDeleted)
    .HasColumnName("IsDeleted")
    .HasDefaultValue(false);

            entity.HasOne(d => d.Account).WithMany(p => p.Exams).HasForeignKey(d => d.AccountId);

            entity.HasOne(d => d.School).WithMany(p => p.Exams).HasForeignKey(d => d.SchoolId);

            entity.HasOne(d => d.Subject).WithMany(p => p.Exams).HasForeignKey(d => d.SubjectId);
        });

        modelBuilder.Entity<ExamQuestion>(entity =>
        {
            entity.HasKey(e => new { e.ExamId, e.QuestionId });

            entity.ToTable("EXAM_QUESTION");

            entity.HasIndex(e => new { e.ExamId, e.QuestionOrder }, "IX_EXAM_QUESTION_ExamID_QuestionOrder").IsUnique();

            entity.Property(e => e.ExamId).HasColumnName("ExamID");
            entity.Property(e => e.QuestionId).HasColumnName("QuestionID");
            entity.Property(e => e.PartNumber).HasColumnName("PartNumber");

            entity.HasOne(d => d.Exam).WithMany(p => p.ExamQuestions)
                .HasForeignKey(d => d.ExamId)
                .OnDelete(DeleteBehavior.ClientSetNull);

            entity.HasOne(d => d.Question).WithMany(p => p.ExamQuestions)
                .HasForeignKey(d => d.QuestionId)
                .OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<Notification>(entity =>
        {
            entity.ToTable("NOTIFICATION");

            entity.Property(e => e.NotificationId).HasColumnName("NotificationID");
            entity.Property(e => e.CreatedDate).HasDefaultValueSql("CURRENT_TIMESTAMP");
            entity.Property(e => e.NotificationType).HasDefaultValue("OTHER");
            entity.Property(e => e.IsSent).HasDefaultValue(true);
            entity.Property(e => e.RecipientCount).HasDefaultValue(0);
            entity.Property(e => e.AudienceRoleNames).HasColumnName("AudienceRoleNames");
            entity.Property(e => e.SchoolId).HasColumnName("SchoolID");

            entity.HasOne(d => d.CreatedByNavigation).WithMany(p => p.Notifications)
                .HasForeignKey(d => d.CreatedBy)
                .OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<Question>(entity =>
        {
            entity.ToTable("QUESTION");

            entity.HasIndex(e => e.TopicId, "IX_Question_Topic");

            entity.Property(e => e.QuestionId).HasColumnName("QuestionID");
            entity.Property(e => e.QuestionType).HasColumnName("QuestionType");
            entity.Property(e => e.AccountId).HasColumnName("AccountID");
            entity.Property(e => e.SchoolId).HasColumnName("SchoolID");
            entity.Property(e => e.ScopeType).HasDefaultValue("SYSTEM");
            entity.Property(e => e.TopicId).HasColumnName("TopicID");

            entity.HasOne(d => d.Account).WithMany(p => p.Questions)
                .HasForeignKey(d => d.AccountId)
                .OnDelete(DeleteBehavior.ClientSetNull);

            entity.HasOne(d => d.School).WithMany(p => p.Questions).HasForeignKey(d => d.SchoolId);

            entity.HasOne(d => d.Topic).WithMany(p => p.Questions).HasForeignKey(d => d.TopicId);
        });

        modelBuilder.Entity<Report>(entity =>
        {
            entity.ToTable("REPORT");

            entity.Property(e => e.ReportId).HasColumnName("ReportID");
            entity.Property(e => e.AccountId).HasColumnName("AccountID");

            entity.HasOne(d => d.Account).WithMany(p => p.Reports).HasForeignKey(d => d.AccountId);
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("ROLE");

            entity.Property(e => e.RoleId).HasColumnName("RoleID");
        });

        modelBuilder.Entity<School>(entity =>
        {
            entity.ToTable("SCHOOL");

            entity.Property(e => e.SchoolId).HasColumnName("SchoolID");
        });

        modelBuilder.Entity<StudentAnswer>(entity =>
        {
            entity.ToTable("STUDENT_ANSWER");

            entity.HasIndex(e => new { e.AttemptId, e.QuestionId }, "IX_STUDENT_ANSWER_AttemptID_QuestionID").IsUnique();

            entity.HasIndex(e => e.AttemptId, "IX_StudentAnswer_Att");

            entity.Property(e => e.StudentAnswerId).HasColumnName("StudentAnswerID");
            entity.Property(e => e.AnswerId).HasColumnName("AnswerID");
            entity.Property(e => e.AttemptId).HasColumnName("AttemptID");
            entity.Property(e => e.IsCorrect).HasDefaultValue(0);
            entity.Property(e => e.IsMarked).HasDefaultValue(0);
            entity.Property(e => e.QuestionId).HasColumnName("QuestionID");

            entity.HasOne(d => d.Attempt).WithMany(p => p.StudentAnswers)
                .HasForeignKey(d => d.AttemptId)
                .OnDelete(DeleteBehavior.ClientSetNull);

            entity.HasOne(d => d.Question).WithMany(p => p.StudentAnswers)
                .HasForeignKey(d => d.QuestionId)
                .OnDelete(DeleteBehavior.ClientSetNull);

            entity.HasOne(d => d.Answer).WithMany(p => p.StudentAnswers).HasForeignKey(d => new { d.AnswerId, d.QuestionId });
        });

        modelBuilder.Entity<StudyMaterial>(entity =>
        {
            entity.HasKey(e => e.MaterialId);

            entity.ToTable("STUDY_MATERIAL");

            entity.Property(e => e.MaterialId).HasColumnName("MaterialID");
            entity.Property(e => e.AccountId).HasColumnName("AccountID");
            entity.Property(e => e.SchoolId).HasColumnName("SchoolID");
            entity.Property(e => e.ScopeType).HasDefaultValue("SYSTEM");

            entity.HasOne(d => d.Account).WithMany(p => p.StudyMaterials).HasForeignKey(d => d.AccountId);

            entity.HasOne(d => d.School).WithMany(p => p.StudyMaterials).HasForeignKey(d => d.SchoolId);
        });

        modelBuilder.Entity<StudyPlan>(entity =>
        {
            entity.ToTable("STUDY_PLAN");

            entity.Property(e => e.StudyPlanId).HasColumnName("StudyPlanID");
            entity.Property(e => e.AccountId).HasColumnName("AccountID");

            entity.HasOne(d => d.Account).WithMany(p => p.StudyPlans)
                .HasForeignKey(d => d.AccountId)
                .OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<StudyPlanDetail>(entity =>
        {
            entity.ToTable("STUDY_PLAN_DETAIL");

            entity.Property(e => e.StudyPlanDetailId).HasColumnName("StudyPlanDetailID");
            entity.Property(e => e.StudyPlanId).HasColumnName("StudyPlanID");
            entity.Property(e => e.SubjectId).HasColumnName("SubjectID");
            entity.Property(e => e.TopicId).HasColumnName("TopicID");

            entity.HasOne(d => d.StudyPlan).WithMany(p => p.StudyPlanDetails)
                .HasForeignKey(d => d.StudyPlanId)
                .OnDelete(DeleteBehavior.ClientSetNull);

            entity.HasOne(d => d.Subject).WithMany(p => p.StudyPlanDetails)
                .HasForeignKey(d => d.SubjectId)
                .OnDelete(DeleteBehavior.ClientSetNull);

            entity.HasOne(d => d.Topic).WithMany(p => p.StudyPlanDetails).HasForeignKey(d => d.TopicId);
        });

        modelBuilder.Entity<StudySession>(entity =>
        {
            entity.ToTable("STUDY_SESSION");

            entity.Property(e => e.StudySessionId).HasColumnName("StudySessionID");
            entity.Property(e => e.AccountId).HasColumnName("AccountID");
            entity.Property(e => e.BreakDuration).HasDefaultValue(5);
            entity.Property(e => e.StudyDuration).HasDefaultValue(25);

            entity.HasOne(d => d.Account).WithMany(p => p.StudySessions)
                .HasForeignKey(d => d.AccountId)
                .OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<Subject>(entity =>
        {
            entity.ToTable("SUBJECT");

            entity.Property(e => e.SubjectId).HasColumnName("SubjectID");
            entity.Property(e => e.Status).HasDefaultValue(1);
        });

        modelBuilder.Entity<Topic>(entity =>
        {
            entity.ToTable("TOPIC");

            entity.Property(e => e.TopicId).HasColumnName("TopicID");
            entity.Property(e => e.Status).HasDefaultValue(1);
            entity.Property(e => e.SubjectId).HasColumnName("SubjectID");

            entity.HasOne(d => d.Subject).WithMany(p => p.Topics)
                .HasForeignKey(d => d.SubjectId)
                .OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<UserNotification>(entity =>
        {
            entity.HasKey(e => new { e.NotificationId, e.AccountId });

            entity.ToTable("USER_NOTIFICATION");

            entity.HasIndex(e => new { e.AccountId, e.IsRead }, "IX_UserNoti_Account");

            entity.Property(e => e.NotificationId).HasColumnName("NotificationID");
            entity.Property(e => e.AccountId).HasColumnName("AccountID");
            entity.Property(e => e.ReceivedDate).HasDefaultValueSql("CURRENT_TIMESTAMP");

            entity.HasOne(d => d.Account).WithMany(p => p.UserNotifications)
                .HasForeignKey(d => d.AccountId)
                .OnDelete(DeleteBehavior.ClientSetNull);

            entity.HasOne(d => d.Notification).WithMany(p => p.UserNotifications).HasForeignKey(d => d.NotificationId);
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
