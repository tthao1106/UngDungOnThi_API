using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UngDungOnThiAPI.DataAccess;
using UngDungOnThiAPI.Models.Entities;

namespace UngDungOnThiAPI.Controllers;

[Route("api/content")]
[ApiController]
[Authorize(Roles = "R02,R03")]
public class ContentWriteController : ControllerBase
{
    private static readonly string[] Levels = { "Nhận biết", "Thông hiểu", "Vận dụng", "Vận dụng cao" };

    private readonly StudyAppContext _db;
    public ContentWriteController(StudyAppContext db) { _db = db; }

    public sealed class AnswerBody
    {
        public string Letter { get; set; } = "";
        public string Content { get; set; } = "";
        public bool IsCorrect { get; set; }
    }

    public sealed class QuestionBody
    {
        public string Content { get; set; } = "";
        public string? Difficulty { get; set; }
        public string? TopicName { get; set; }
        public string? Explanation { get; set; }
        public bool IsEssay { get; set; }
        public bool Submit { get; set; }
        public List<AnswerBody> Answers { get; set; } = new();
    }

    public sealed class ExamBody
    {
        public string Name { get; set; } = "";
        public string? Description { get; set; }
        public int Duration { get; set; }
        public string? ExamType { get; set; }
        public bool Submit { get; set; }
        public List<string> QuestionIds { get; set; } = new();
    }

    public sealed class ReasonBody
    {
        public string? Reason { get; set; }
    }

    private static string NewId(string prefix) =>
        prefix + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();

    private static string Short(string s)
    {
        var t = (s ?? "").Replace("\n", " ").Trim();
        return t.Length <= 60 ? t : t[..60] + "...";
    }

    private IActionResult Fail(int code, string message) => StatusCode(code, new { message });

    private IActionResult? RequireScope(StaffIdentity me) =>
        me.HasScope ? null : Fail(400, "Tài khoản chưa được gán trường hoặc môn học.");

    private async Task<Topic?> FindTopicAsync(string subjectId, string? topicName)
    {
        var topics = _db.Topics.Where(t => t.SubjectId == subjectId && t.Status == 1);
        if (!string.IsNullOrWhiteSpace(topicName))
        {
            var found = await topics.FirstOrDefaultAsync(t => t.TopicName == topicName);
            if (found != null) return found;
        }
        return await topics.OrderBy(t => t.TopicName == "Tổng hợp đề thi" ? 0 : 1).ThenBy(t => t.TopicId)
            .FirstOrDefaultAsync();
    }

    private static string? ValidateQuestion(QuestionBody b)
    {
        if (string.IsNullOrWhiteSpace(b.Content)) return "Nội dung câu hỏi không được để trống.";
        var filled = b.Answers.Where(a => !string.IsNullOrWhiteSpace(a.Content)).ToList();
        if (b.IsEssay)
            return filled.Count >= 1 ? null : "Nhập gợi ý trả lời cho câu tự luận.";
        if (filled.Count < 2) return "Cần ít nhất 2 đáp án.";
        if (filled.Count(a => a.IsCorrect) != 1) return "Phải chọn đúng 1 đáp án đúng (và đáp án đó không được để trống).";
        return null;
    }

    private static List<Answer> BuildAnswers(QuestionBody b, string questionId)
    {
        if (b.IsEssay)
        {
            var first = b.Answers.First(a => !string.IsNullOrWhiteSpace(a.Content));
            return new List<Answer>
            {
                new() { AnswerId = NewId("ANS"), QuestionId = questionId, AnswerLetter = "T",
                        AnswerContent = first.Content.Trim(), IsCorrect = 1 }
            };
        }
        return b.Answers
            .Where(a => !string.IsNullOrWhiteSpace(a.Content))
            .Select(a => new Answer
            {
                AnswerId = NewId("ANS"),
                QuestionId = questionId,
                AnswerLetter = a.Letter.Trim().ToUpperInvariant(),
                AnswerContent = a.Content.Trim(),
                IsCorrect = a.IsCorrect ? 1 : 0
            }).ToList();
    }

    private static string? CleanLevel(string? level) =>
        level != null && Levels.Contains(level) ? level : null;

    private void Notify(IEnumerable<string> accountIds, string title, string content, string type, StaffIdentity me)
    {
        var ids = accountIds.Distinct().ToList();
        if (ids.Count == 0) return;
        var now = DateTime.UtcNow;
        var notification = new Notification
        {
            NotificationId = NewId("NTF"),
            Title = title,
            Content = content,
            NotificationType = type,
            CreatedDate = now,
            SentDate = now,
            IsSent = true,
            RecipientCount = ids.Count,
            SchoolId = me.SchoolId,
            CreatedBy = me.AccountId
        };
        _db.Notifications.Add(notification);
        foreach (var id in ids)
        {
            _db.UserNotifications.Add(new UserNotification
            {
                NotificationId = notification.NotificationId,
                AccountId = id,
                IsRead = 0,
                ReceivedDate = now
            });
        }
    }

    private Task<List<string>> HeadIdsAsync(StaffIdentity me) =>
        _db.Accounts
            .Where(a => a.RoleId == "R03" && a.Status == 1 && a.SchoolId == me.SchoolId && a.SubjectId == me.SubjectId)
            .Select(a => a.AccountId).ToListAsync();

    private Task<Question?> SchoolQuestionAsync(string id, StaffIdentity me) =>
        _db.Questions.Include(q => q.Topic)
            .FirstOrDefaultAsync(q => q.QuestionId == id && q.ScopeType == "SCHOOL" && q.SchoolId == me.SchoolId
                                      && q.Topic != null && q.Topic.SubjectId == me.SubjectId);

    private Task<Exam?> SchoolExamAsync(string id, StaffIdentity me) =>
        _db.Exams.Include(e => e.ExamQuestions)
            .FirstOrDefaultAsync(e => e.ExamId == id && !e.IsDeleted && e.ScopeType == "SCHOOL"
                                      && e.SchoolId == me.SchoolId && e.SubjectId == me.SubjectId);


    [HttpPost("questions")]
    [Authorize(Roles = "R02")]
    public async Task<IActionResult> CreateQuestion([FromBody] QuestionBody body)
    {
        var me = User.GetStaff();
        if (RequireScope(me) is { } scopeError) return scopeError;
        var error = ValidateQuestion(body);
        if (error != null) return Fail(400, error);

        var topic = await FindTopicAsync(me.SubjectId!, body.TopicName);
        if (topic == null) return Fail(400, "Môn học chưa có chuyên đề nào.");

        var id = NewId("QUE");
        var question = new Question
        {
            QuestionId = id,
            QuestionContent = body.Content.Trim(),
            QuestionType = body.IsEssay ? "LITERATURE_WRITING" : "MULTIPLE_CHOICE",
            Difficulty = CleanLevel(body.Difficulty),
            ScopeType = "SCHOOL",
            SchoolId = me.SchoolId,
            Explanation = body.Explanation?.Trim(),
            TopicId = topic.TopicId,
            AccountId = me.AccountId,
            ApprovalStatus = body.Submit ? Approval.Pending : Approval.Draft,
            CreatedDate = DateTime.UtcNow,
            Answers = BuildAnswers(body, id)
        };
        _db.Questions.Add(question);

        if (body.Submit)
            Notify(await HeadIdsAsync(me), $"{me.FullName} gửi câu hỏi mới",
                $"\"{Short(question.QuestionContent)}\" đang chờ kiểm duyệt.", "OTHER", me);

        await _db.SaveChangesAsync();
        return Ok(new { id });
    }

    [HttpPut("questions/{id}")]
    [Authorize(Roles = "R02")]
    public async Task<IActionResult> UpdateQuestion(string id, [FromBody] QuestionBody body)
    {
        var me = User.GetStaff();
        if (RequireScope(me) is { } scopeError) return scopeError;
        var error = ValidateQuestion(body);
        if (error != null) return Fail(400, error);

        var question = await SchoolQuestionAsync(id, me);
        if (question == null || question.AccountId != me.AccountId)
            return Fail(404, "Không tìm thấy câu hỏi của bạn.");
        if (question.ApprovalStatus != Approval.Draft && question.ApprovalStatus != Approval.Rejected)
            return Fail(409, "Chỉ sửa được câu hỏi ở trạng thái Nháp hoặc Từ chối.");

        var topic = await FindTopicAsync(me.SubjectId!, body.TopicName);
        if (topic == null) return Fail(400, "Môn học chưa có chuyên đề nào.");

        question.QuestionContent = body.Content.Trim();
        question.Difficulty = CleanLevel(body.Difficulty);
        question.Explanation = body.Explanation?.Trim();
        question.TopicId = topic.TopicId;
        question.ApprovalStatus = body.Submit ? Approval.Pending : Approval.Draft;
        question.RejectReason = null;

        await _db.Answers.Where(a => a.QuestionId == id).ExecuteDeleteAsync();
        _db.Answers.AddRange(BuildAnswers(body, id));

        if (body.Submit)
            Notify(await HeadIdsAsync(me), $"{me.FullName} gửi câu hỏi mới",
                $"\"{Short(question.QuestionContent)}\" đang chờ kiểm duyệt.", "OTHER", me);

        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("questions/{id}/submit")]
    [Authorize(Roles = "R02")]
    public async Task<IActionResult> SubmitQuestion(string id)
    {
        var me = User.GetStaff();
        if (RequireScope(me) is { } scopeError) return scopeError;
        var question = await SchoolQuestionAsync(id, me);
        if (question == null || question.AccountId != me.AccountId)
            return Fail(404, "Không tìm thấy câu hỏi của bạn.");
        if (question.ApprovalStatus != Approval.Draft && question.ApprovalStatus != Approval.Rejected)
            return Fail(409, "Câu hỏi không ở trạng thái có thể gửi duyệt.");

        question.ApprovalStatus = Approval.Pending;
        question.RejectReason = null;
        Notify(await HeadIdsAsync(me), $"{me.FullName} gửi câu hỏi mới",
            $"\"{Short(question.QuestionContent)}\" đang chờ kiểm duyệt.", "OTHER", me);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("questions/{id}")]
    [Authorize(Roles = "R02")]
    public async Task<IActionResult> DeleteQuestion(string id)
    {
        var me = User.GetStaff();
        if (RequireScope(me) is { } scopeError) return scopeError;
        var question = await SchoolQuestionAsync(id, me);
        if (question == null || question.AccountId != me.AccountId)
            return Fail(404, "Không tìm thấy câu hỏi của bạn.");
        if (await _db.ExamQuestions.AnyAsync(x => x.QuestionId == id && !x.Exam.IsDeleted))
            return Fail(409, "Câu hỏi đang nằm trong đề thi, không thể xoá.");
        if (await _db.StudentAnswers.AnyAsync(a => a.QuestionId == id))
            return Fail(409, "Câu hỏi đã có lượt trả lời của học sinh, không thể xoá.");

        await _db.ExamQuestions.Where(x => x.QuestionId == id).ExecuteDeleteAsync(); 
        await _db.Answers.Where(a => a.QuestionId == id).ExecuteDeleteAsync();
        _db.Questions.Remove(question);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    
    private async Task<string?> CheckExamQuestionsAsync(ExamBody body, StaffIdentity me)
    {
        if (string.IsNullOrWhiteSpace(body.Name)) return "Tên đề không được để trống.";
        if (body.Duration <= 0 || body.Duration > 300) return "Thời gian làm bài không hợp lệ.";
        var ids = body.QuestionIds.Distinct().ToList();
        if (ids.Count == 0) return "Đề cần ít nhất 1 câu hỏi.";

        var okCount = await _db.Questions.CountAsync(q => ids.Contains(q.QuestionId)
            && q.ApprovalStatus == Approval.Approved
            && q.Topic != null && q.Topic.SubjectId == me.SubjectId
            && (q.ScopeType == "SYSTEM" || (q.ScopeType == "SCHOOL" && q.SchoolId == me.SchoolId)));
        return okCount == ids.Count ? null : "Chỉ được đưa câu hỏi đã duyệt vào đề.";
    }

    private static List<ExamQuestion> BuildExamQuestions(string examId, IEnumerable<string> questionIds) =>
        questionIds.Distinct().Select((qid, i) => new ExamQuestion
        {
            ExamId = examId,
            QuestionId = qid,
            QuestionOrder = i + 1
        }).ToList();

    [HttpPost("exams")]
    [Authorize(Roles = "R02")]
    public async Task<IActionResult> CreateExam([FromBody] ExamBody body)
    {
        var me = User.GetStaff();
        if (RequireScope(me) is { } scopeError) return scopeError;
        var error = await CheckExamQuestionsAsync(body, me);
        if (error != null) return Fail(400, error);

        var id = NewId("EXM");
        var exam = new Exam
        {
            ExamId = id,
            ExamName = body.Name.Trim(),
            Description = body.Description?.Trim(),
            Duration = body.Duration,
            TotalQuestions = body.QuestionIds.Distinct().Count(),
            ScopeType = "SCHOOL",
            SchoolId = me.SchoolId,
            AccountId = me.AccountId,
            ExamType = string.IsNullOrWhiteSpace(body.ExamType) ? "Luyện tập" : body.ExamType.Trim(),
            CreatedDate = DateTime.UtcNow,
            Status = 1,
            SubjectId = me.SubjectId,
            ApprovalStatus = body.Submit ? Approval.Pending : Approval.Draft,
            ExamQuestions = BuildExamQuestions(id, body.QuestionIds)
        };
        _db.Exams.Add(exam);

        if (body.Submit)
            Notify(await HeadIdsAsync(me), $"{me.FullName} gửi đề {exam.ExamName}", "Đề thi đang chờ duyệt.", "OTHER", me);

        await _db.SaveChangesAsync();
        return Ok(new { id });
    }

    [HttpPut("exams/{id}")]
    [Authorize(Roles = "R02")]
    public async Task<IActionResult> UpdateExam(string id, [FromBody] ExamBody body)
    {
        var me = User.GetStaff();
        if (RequireScope(me) is { } scopeError) return scopeError;
        var exam = await SchoolExamAsync(id, me);
        if (exam == null || exam.AccountId != me.AccountId) return Fail(404, "Không tìm thấy đề của bạn.");
        if (exam.ApprovalStatus != Approval.Draft && exam.ApprovalStatus != Approval.Rejected)
            return Fail(409, "Chỉ sửa được đề ở trạng thái Nháp hoặc Từ chối.");
        var error = await CheckExamQuestionsAsync(body, me);
        if (error != null) return Fail(400, error);

        exam.ExamName = body.Name.Trim();
        exam.Description = body.Description?.Trim();
        exam.Duration = body.Duration;
        exam.TotalQuestions = body.QuestionIds.Distinct().Count();
        exam.ExamType = string.IsNullOrWhiteSpace(body.ExamType) ? "Luyện tập" : body.ExamType.Trim();
        exam.ApprovalStatus = body.Submit ? Approval.Pending : Approval.Draft;
        exam.RejectReason = null;

        await _db.ExamQuestions.Where(x => x.ExamId == id).ExecuteDeleteAsync();
        foreach (var entry in _db.ChangeTracker.Entries<ExamQuestion>().ToList())
            entry.State = EntityState.Detached;
        _db.ExamQuestions.AddRange(BuildExamQuestions(id, body.QuestionIds));

        if (body.Submit)
            Notify(await HeadIdsAsync(me), $"{me.FullName} gửi đề {exam.ExamName}", "Đề thi đang chờ duyệt.", "OTHER", me);

        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("exams/{id}/submit")]
    [Authorize(Roles = "R02")]
    public async Task<IActionResult> SubmitExam(string id)
    {
        var me = User.GetStaff();
        if (RequireScope(me) is { } scopeError) return scopeError;
        var exam = await SchoolExamAsync(id, me);
        if (exam == null || exam.AccountId != me.AccountId) return Fail(404, "Không tìm thấy đề của bạn.");
        if (exam.ApprovalStatus != Approval.Draft && exam.ApprovalStatus != Approval.Rejected)
            return Fail(409, "Đề không ở trạng thái có thể gửi duyệt.");

        exam.ApprovalStatus = Approval.Pending;
        exam.RejectReason = null;
        Notify(await HeadIdsAsync(me), $"{me.FullName} gửi đề {exam.ExamName}", "Đề thi đang chờ duyệt.", "OTHER", me);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("exams/{id}")]
    [Authorize(Roles = "R02")]
    public async Task<IActionResult> DeleteExam(string id)
    {
        var me = User.GetStaff();
        if (RequireScope(me) is { } scopeError) return scopeError;
        var exam = await SchoolExamAsync(id, me);
        if (exam == null || exam.AccountId != me.AccountId) return Fail(404, "Không tìm thấy đề của bạn.");
        exam.IsDeleted = true;
        await _db.SaveChangesAsync();
        return NoContent();
    }


    [HttpPost("questions/{id}/approve")]
    [Authorize(Roles = "R03")]
    public async Task<IActionResult> ApproveQuestion(string id)
    {
        var me = User.GetStaff();
        if (RequireScope(me) is { } scopeError) return scopeError;
        var question = await SchoolQuestionAsync(id, me);
        if (question == null) return Fail(404, "Không tìm thấy câu hỏi.");
        if (question.ApprovalStatus != Approval.Pending) return Fail(409, "Câu hỏi không ở trạng thái chờ duyệt.");

        question.ApprovalStatus = Approval.Approved;
        question.RejectReason = null;
        Notify(new[] { question.AccountId }, "Câu hỏi được duyệt",
            $"\"{Short(question.QuestionContent)}\" đã được duyệt.", "UPDATE", me);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("questions/{id}/reject")]
    [Authorize(Roles = "R03")]
    public async Task<IActionResult> RejectQuestion(string id, [FromBody] ReasonBody body)
    {
        var me = User.GetStaff();
        if (RequireScope(me) is { } scopeError) return scopeError;
        if (string.IsNullOrWhiteSpace(body.Reason)) return Fail(400, "Cần nhập lý do từ chối.");
        var question = await SchoolQuestionAsync(id, me);
        if (question == null) return Fail(404, "Không tìm thấy câu hỏi.");
        if (question.ApprovalStatus != Approval.Pending) return Fail(409, "Câu hỏi không ở trạng thái chờ duyệt.");

        question.ApprovalStatus = Approval.Rejected;
        question.RejectReason = body.Reason.Trim();
        Notify(new[] { question.AccountId }, "Câu hỏi bị từ chối",
            $"\"{Short(question.QuestionContent)}\" - {question.RejectReason}", "CORRECTION", me);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("questions/{id}/hide")]
    [Authorize(Roles = "R03")]
    public async Task<IActionResult> HideQuestion(string id)
    {
        var me = User.GetStaff();
        if (RequireScope(me) is { } scopeError) return scopeError;
        var question = await SchoolQuestionAsync(id, me);
        if (question == null) return Fail(404, "Câu hỏi hệ thống do Admin quản lý, không gỡ được.");
        if (await _db.ExamQuestions.AnyAsync(x => x.QuestionId == id && !x.Exam.IsDeleted
                                                   && x.Exam.ApprovalStatus == Approval.Approved))
            return Fail(409, "Câu hỏi đang nằm trong đề đã duyệt, không thể gỡ.");

        question.ApprovalStatus = Approval.Hidden;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("exams/{id}/approve")]
    [Authorize(Roles = "R03")]
    public async Task<IActionResult> ApproveExam(string id)
    {
        var me = User.GetStaff();
        if (RequireScope(me) is { } scopeError) return scopeError;
        var exam = await SchoolExamAsync(id, me);
        if (exam == null) return Fail(404, "Không tìm thấy đề.");
        if (exam.ApprovalStatus != Approval.Pending) return Fail(409, "Đề không ở trạng thái chờ duyệt.");

        var qIds = exam.ExamQuestions.Select(x => x.QuestionId).ToList();
        var notApproved = await _db.Questions.CountAsync(q => qIds.Contains(q.QuestionId)
                                                              && q.ApprovalStatus != Approval.Approved);
        if (notApproved > 0) return Fail(409, $"Đề còn {notApproved} câu hỏi chưa được duyệt.");

        exam.ApprovalStatus = Approval.Approved;
        exam.RejectReason = null;
        Notify(exam.AccountId == null ? Array.Empty<string>() : new[] { exam.AccountId },
            "Đề được duyệt", $"{exam.ExamName} đã được duyệt.", "UPDATE", me);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("exams/{id}/reject")]
    [Authorize(Roles = "R03")]
    public async Task<IActionResult> RejectExam(string id, [FromBody] ReasonBody body)
    {
        var me = User.GetStaff();
        if (RequireScope(me) is { } scopeError) return scopeError;
        if (string.IsNullOrWhiteSpace(body.Reason)) return Fail(400, "Cần nhập lý do từ chối.");
        var exam = await SchoolExamAsync(id, me);
        if (exam == null) return Fail(404, "Không tìm thấy đề.");
        if (exam.ApprovalStatus != Approval.Pending) return Fail(409, "Đề không ở trạng thái chờ duyệt.");

        exam.ApprovalStatus = Approval.Rejected;
        exam.RejectReason = body.Reason.Trim();
        Notify(exam.AccountId == null ? Array.Empty<string>() : new[] { exam.AccountId },
            "Đề bị từ chối", $"{exam.ExamName} - {exam.RejectReason}", "CORRECTION", me);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
