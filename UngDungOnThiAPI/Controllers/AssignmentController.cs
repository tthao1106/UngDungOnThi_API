using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UngDungOnThiAPI.DataAccess;
using UngDungOnThiAPI.Models.Entities;

namespace UngDungOnThiAPI.Controllers;


[Route("api/assignments")]
[ApiController]
[Authorize]
public class AssignmentController : ControllerBase
{
    private readonly StudyAppContext _db;
    public AssignmentController(StudyAppContext db) { _db = db; }

    public sealed class AssignmentBody
    {
        public string ExamId { get; set; } = "";
        public string ClassName { get; set; } = "";
        public DateTime StartTime { get; set; }
        public DateTime DueTime { get; set; }
        public string? Note { get; set; }
    }

    public sealed class GradeBody
    {
        public double Score { get; set; }
        public string? Comment { get; set; }
        public bool ReturnResult { get; set; }   
    }

    public sealed class SubmitBody
    {
        public string Content { get; set; } = "";
    }


    private IActionResult Fail(int code, string message) => StatusCode(code, new { message });

    private static DateTime AsUtc(DateTime t) =>
        t.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(t, DateTimeKind.Utc) : t.ToUniversalTime();

    private static string StateOf(Assignment a, DateTime now) =>
        now < a.StartTime ? "UPCOMING" : now < a.DueTime ? "OPEN" : "CLOSED";

    private static string NewId(string prefix) =>
        prefix + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();

    private void Notify(string accountId, string title, string content, string type, StaffIdentity me)
    {
        var now = DateTime.UtcNow;
        var n = new Notification
        {
            NotificationId = NewId("NTF"),
            Title = title,
            Content = content,
            NotificationType = type,
            CreatedDate = now,
            SentDate = now,
            IsSent = true,
            RecipientCount = 1,
            SchoolId = me.SchoolId,
            CreatedBy = me.AccountId
        };
        _db.Notifications.Add(n);
        _db.UserNotifications.Add(new UserNotification
        {
            NotificationId = n.NotificationId,
            AccountId = accountId,
            IsRead = 0,
            ReceivedDate = now
        });
    }

    private Task<Assignment?> OwnAssignmentAsync(string id, StaffIdentity me) =>
        _db.Assignments.FirstOrDefaultAsync(a => a.AssignmentId == id && a.TeacherId == me.AccountId
                                                 && a.SchoolId == me.SchoolId && a.SubjectId == me.SubjectId);

    
    [HttpGet]
    [Authorize(Roles = "R02")]
    public async Task<IActionResult> List()
    {
        var me = User.GetStaff();
        if (!me.HasScope) return Fail(400, "Tài khoản chưa được gán trường hoặc môn học.");
        var now = DateTime.UtcNow;

        var rows = await _db.Assignments
            .Where(a => a.TeacherId == me.AccountId && a.Status == "ACTIVE")
            .OrderByDescending(a => a.StartTime).ToListAsync();
        var ids = rows.Select(a => a.AssignmentId).ToList();
        var subs = await _db.AssignmentSubmissions.Where(s => ids.Contains(s.AssignmentId))
            .Select(s => new { s.AssignmentId, s.Status }).ToListAsync();
        var examIds = rows.Select(a => a.ExamId).Distinct().ToList();
        var exams = await _db.Exams.Where(e => examIds.Contains(e.ExamId))
            .ToDictionaryAsync(e => e.ExamId);
        var studentCount = await _db.Accounts
            .CountAsync(a => a.RoleId == "R01" && a.SchoolId == me.SchoolId && a.Status == 1);

        return Ok(rows.Select(a => new
        {
            id = a.AssignmentId,
            title = a.Title,
            examId = a.ExamId,
            duration = exams.TryGetValue(a.ExamId, out var e) ? e.Duration : 0,
            totalQuestions = exams.TryGetValue(a.ExamId, out var e2) ? e2.TotalQuestions : 0,
            className = a.ClassName,
            startTime = a.StartTime,
            dueTime = a.DueTime,
            note = a.Note,
            state = StateOf(a, now),
            submittedCount = subs.Count(s => s.AssignmentId == a.AssignmentId),
            gradedCount = subs.Count(s => s.AssignmentId == a.AssignmentId && s.Status == "RETURNED"),
            studentCount
        }));
    }

    [HttpPost]
    [Authorize(Roles = "R02")]
    public async Task<IActionResult> Create([FromBody] AssignmentBody body)
    {
        var me = User.GetStaff();
        if (!me.HasScope) return Fail(400, "Tài khoản chưa được gán trường hoặc môn học.");

        var cls = (body.ClassName ?? "").Trim();
        if (cls.Length == 0 || cls.Length > 20) return Fail(400, "Hãy nhập tên lớp (tối đa 20 ký tự).");

        var exam = await _db.Exams.FirstOrDefaultAsync(e => e.ExamId == body.ExamId && !e.IsDeleted && e.Status == 1
            && e.SubjectId == me.SubjectId
            && (e.ScopeType == "SYSTEM" ||
                (e.ScopeType == "SCHOOL" && e.SchoolId == me.SchoolId && e.ApprovalStatus == Approval.Approved)));
        if (exam == null) return Fail(400, "Chỉ giao được đề đã duyệt của môn bạn dạy.");

        var now = DateTime.UtcNow;
        var start = AsUtc(body.StartTime);
        var due = AsUtc(body.DueTime);
        if (start < now.AddMinutes(-5)) return Fail(400, "Thời gian giao bài không được nằm trong quá khứ.");
        if (due <= start) return Fail(400, "Hạn nộp phải sau thời gian giao bài.");
        if (due < now) return Fail(400, "Hạn nộp đã qua.");
        if ((due - start).TotalMinutes < exam.Duration)
            return Fail(400, $"Từ lúc giao đến hạn nộp phải tối thiểu bằng thời gian làm bài ({exam.Duration} phút).");
        if ((due - start).TotalDays > 90) return Fail(400, "Hạn nộp không được cách thời gian giao quá 90 ngày.");

        var a = new Assignment
        {
            AssignmentId = NewId("ASG"),
            Title = exam.ExamName,
            ExamId = exam.ExamId,
            ClassName = cls,
            TeacherId = me.AccountId,
            SchoolId = me.SchoolId!,
            SubjectId = me.SubjectId!,
            StartTime = start,
            DueTime = due,
            Note = string.IsNullOrWhiteSpace(body.Note) ? null : body.Note.Trim(),
            CreatedDate = now,
            Status = "ACTIVE"
        };
        _db.Assignments.Add(a);
        await _db.SaveChangesAsync();
        return Ok(new { id = a.AssignmentId });
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "R02")]
    public async Task<IActionResult> Delete(string id)
    {
        var me = User.GetStaff();
        var a = await OwnAssignmentAsync(id, me);
        if (a == null) return Fail(404, "Không tìm thấy bài đã giao.");
        if (await _db.AssignmentSubmissions.AnyAsync(s => s.AssignmentId == id))
            return Fail(409, "Bài đã có học sinh nộp, không thể xoá.");
        _db.Assignments.Remove(a);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("{id}/results")]
    [Authorize(Roles = "R02")]
    public async Task<IActionResult> Results(string id)
    {
        var me = User.GetStaff();
        var a = await OwnAssignmentAsync(id, me);
        if (a == null) return Fail(404, "Không tìm thấy bài đã giao.");

        var students = await _db.Accounts
            .Where(s => s.RoleId == "R01" && s.SchoolId == me.SchoolId && s.Status == 1)
            .OrderBy(s => s.FullName).Select(s => new { s.AccountId, s.FullName }).ToListAsync();
        var subs = await _db.AssignmentSubmissions.Where(s => s.AssignmentId == id).ToListAsync();
        var studentIds = students.Select(s => s.AccountId).ToList();
        var attempts = await _db.Attempts
            .Where(t => t.ExamId == a.ExamId && studentIds.Contains(t.AccountId) && t.Score != null)
            .ToListAsync();

        var rows = students.Select(s =>
        {
            var sub = subs.FirstOrDefault(x => x.StudentId == s.AccountId);
            var att = attempts.Where(t => t.AccountId == s.AccountId)
                .OrderByDescending(t => t.StartTime).FirstOrDefault();
            double? score = sub is { Status: "RETURNED" } ? sub.Score : att?.Score;
            DateTime? at = sub?.SubmittedDate;
            if (at == null && att?.EndTime != null && DateTime.TryParse(att.EndTime, out var parsed)) at = parsed;
            return new
            {
                studentId = s.AccountId,
                name = s.FullName,
                submitted = sub != null || att != null,
                submittedAt = at,
                score
            };
        }).ToList();

        var scores = rows.Where(r => r.score != null).Select(r => r.score!.Value).ToList();
        int Bucket(double s) => s < 5 ? 0 : s < 6 ? 1 : s < 7 ? 2 : s < 8 ? 3 : s < 9 ? 4 : 5;
        var dist = new int[6];
        foreach (var s in scores) dist[Bucket(s)]++;

        return Ok(new
        {
            id = a.AssignmentId,
            title = a.Title,
            className = a.ClassName,
            dueTime = a.DueTime,
            state = StateOf(a, DateTime.UtcNow),
            submittedCount = rows.Count(r => r.submitted),
            studentCount = rows.Count,
            avgScore = scores.Count == 0 ? (double?)null : Math.Round(scores.Average(), 1),
            maxScore = scores.Count == 0 ? (double?)null : scores.Max(),
            distribution = dist,
            students = rows
        });
    }

    [HttpGet("grading")]
    [Authorize(Roles = "R02")]
    public async Task<IActionResult> Grading()
    {
        var me = User.GetStaff();
        var rows = await (from s in _db.AssignmentSubmissions
                          join a in _db.Assignments on s.AssignmentId equals a.AssignmentId
                          join st in _db.Accounts on s.StudentId equals st.AccountId
                          where a.TeacherId == me.AccountId
                          orderby s.SubmittedDate descending
                          select new
                          {
                              id = s.SubmissionId,
                              assignmentId = a.AssignmentId,
                              assignmentTitle = a.Title,
                              className = a.ClassName,
                              studentName = st.FullName,
                              content = s.Content,
                              submittedAt = s.SubmittedDate,
                              score = s.Score,
                              comment = s.Comment,
                              status = s.Status,
                              gradedAt = s.GradedDate
                          }).ToListAsync();
        return Ok(rows);
    }

    [HttpPut("submissions/{sid}/grade")]
    [Authorize(Roles = "R02")]
    public async Task<IActionResult> Grade(string sid, [FromBody] GradeBody body)
    {
        var me = User.GetStaff();
        if (double.IsNaN(body.Score) || body.Score < 0 || body.Score > 10)
            return Fail(400, "Điểm phải nằm trong khoảng 0 - 10.");
        var comment = body.Comment?.Trim();
        if (comment != null && comment.Length > 1000) return Fail(400, "Nhận xét tối đa 1000 ký tự.");

        var sub = await _db.AssignmentSubmissions.FirstOrDefaultAsync(s => s.SubmissionId == sid);
        if (sub == null) return Fail(404, "Không tìm thấy bài nộp.");
        var a = await OwnAssignmentAsync(sub.AssignmentId, me);
        if (a == null) return Fail(403, "Bài nộp này không thuộc bài bạn đã giao.");

        var wasReturned = sub.Status == "RETURNED";
        sub.Score = Math.Round(body.Score, 2);
        sub.Comment = string.IsNullOrWhiteSpace(comment) ? null : comment;
        if (body.ReturnResult)
        {
            sub.Status = "RETURNED";
            sub.GradedDate = DateTime.UtcNow;
            Notify(sub.StudentId,
                wasReturned ? "Điểm bài làm được cập nhật" : "Bài làm đã được chấm",
                $"{a.Title}: {sub.Score:0.##}/10" + (sub.Comment == null ? "" : $" - {sub.Comment}"),
                "UPDATE", me);
        }
        else if (!wasReturned)
        {
            sub.Status = "DRAFT";
        }
        await _db.SaveChangesAsync();
        return NoContent();
    }

    
    [HttpPost("{id}/submit")]
    [Authorize(Roles = "R01")]
    public async Task<IActionResult> Submit(string id, [FromBody] SubmitBody body)
    {
        var accountId = User.GetStaff().AccountId;
        var student = await _db.Accounts.FirstOrDefaultAsync(a => a.AccountId == accountId);
        var a = await _db.Assignments.FirstOrDefaultAsync(x => x.AssignmentId == id && x.Status == "ACTIVE");
        if (student == null || a == null || a.SchoolId != student.SchoolId) return Fail(404, "Không tìm thấy bài được giao.");

        var now = DateTime.UtcNow;
        if (now < a.StartTime) return Fail(409, "Chưa đến thời gian làm bài.");
        if (now >= a.DueTime) return Fail(409, "Bài tập đã đóng, không nhận bài nộp nữa.");
        if (string.IsNullOrWhiteSpace(body.Content)) return Fail(400, "Bài làm không được để trống.");
        if (body.Content.Length > 20000) return Fail(400, "Bài làm quá dài.");

        var sub = await _db.AssignmentSubmissions.FirstOrDefaultAsync(s => s.AssignmentId == id && s.StudentId == accountId);
        if (sub == null)
        {
            _db.AssignmentSubmissions.Add(new AssignmentSubmission
            {
                SubmissionId = NewId("SUB"),
                AssignmentId = id,
                StudentId = accountId,
                Content = body.Content.Trim(),
                SubmittedDate = now,
                Status = "SUBMITTED"
            });
        }
        else
        {
            if (sub.Status == "RETURNED") return Fail(409, "Bài đã được chấm, không thể nộp lại.");
            sub.Content = body.Content.Trim();
            sub.SubmittedDate = now;
            sub.Status = "SUBMITTED";
            sub.Score = null;
            sub.Comment = null;
        }
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
