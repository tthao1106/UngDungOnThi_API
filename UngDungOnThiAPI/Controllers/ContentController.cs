using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UngDungOnThiAPI.DataAccess;

namespace UngDungOnThiAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize(Roles = "R02,R03")]
public class ContentController : ControllerBase
{
    private readonly StudyAppContext _db;
    public ContentController(StudyAppContext db) { _db = db; }

    private static string Folder(string subjectId) => subjectId switch
    {
        "SUB_MATH" => "Mathematics",
        "SUB_ENG" => "English",
        "SUB_LIT" => "Literature",
        _ => ""
    };

    private static string? Img(string subjectId, string? path) =>
        string.IsNullOrWhiteSpace(path) ? null : $"/dataset/{Folder(subjectId)}/{path.Replace('\\', '/')}";

    [HttpGet("mine")]
    public async Task<IActionResult> Bundle()
    {
        var me = User.GetStaff();
        if (!me.HasScope)
            return BadRequest(new { message = "Tài khoản chưa được gán trường hoặc môn học." });

        var subjectId = me.SubjectId!;
        var schoolId = me.SchoolId!;
        var accountId = me.AccountId;
        var isHead = me.IsHead;

        var subject = await _db.Subjects.FirstOrDefaultAsync(s => s.SubjectId == subjectId);
        if (subject == null) return NotFound(new { message = "Không có môn: " + subjectId });

        var exams = await _db.Exams
            .Where(e => !e.IsDeleted && e.Status == 1 && e.SubjectId == subjectId &&
                (e.ScopeType == "SYSTEM" ||
                 (e.ScopeType == "SCHOOL" && e.SchoolId == schoolId && e.ApprovalStatus != Approval.Hidden &&
                  (e.AccountId == accountId || e.ApprovalStatus == Approval.Approved ||
                   (isHead && e.ApprovalStatus != Approval.Draft)))))
            .Include(e => e.ExamQuestions)
            .Include(e => e.Account)
            .OrderBy(e => e.ExamName)
            .ToListAsync();

        var questions = await _db.Questions
            .Where(q => q.Topic != null && q.Topic.SubjectId == subjectId &&
                (q.ScopeType == "SYSTEM" ||
                 (q.ScopeType == "SCHOOL" && q.SchoolId == schoolId && q.ApprovalStatus != Approval.Hidden &&
                  (q.AccountId == accountId || q.ApprovalStatus == Approval.Approved ||
                   (isHead && q.ApprovalStatus != Approval.Draft)))))
            .Include(q => q.Answers)
            .Include(q => q.Topic)
            .Include(q => q.Account)
            .ToListAsync();

        var rateRows = await _db.StudentAnswers
            .Where(a => a.Question.Topic != null && a.Question.Topic.SubjectId == subjectId)
            .GroupBy(a => a.QuestionId)
            .Select(g => new { QuestionId = g.Key, Total = g.Count(), Correct = g.Count(a => a.IsCorrect == 1) })
            .ToListAsync();
        var rates = rateRows.ToDictionary(r => r.QuestionId, r => (int)Math.Round(100.0 * r.Correct / r.Total));

        var topics = await _db.Topics.Where(t => t.SubjectId == subjectId && t.Status == 1)
            .Select(t => t.TopicName).ToListAsync();

        return Ok(new
        {
            subject = new { id = subject.SubjectId, name = subject.SubjectName },
            topics,
            exams = exams.Select(e => new
            {
                id = e.ExamId,
                name = e.ExamName,
                description = e.Description,
                duration = e.Duration,
                totalQuestions = e.TotalQuestions,
                scope = e.ScopeType,
                examType = e.ExamType,
                createdDate = e.CreatedDate,
                authorId = e.AccountId,
                authorName = e.ScopeType == "SYSTEM" ? "Hệ thống" : e.Account?.FullName,
                status = e.ApprovalStatus,
                rejectReason = e.RejectReason,
                questionIds = e.ExamQuestions.OrderBy(x => x.QuestionOrder).Select(x => x.QuestionId).ToList()
            }),
            questions = questions
                .OrderBy(q => q.QuestionId, StringComparer.Ordinal)
                .Select(q => new
                {
                    id = q.QuestionId,
                    content = q.QuestionContent,
                    explanation = q.Explanation,
                    difficulty = q.Difficulty,
                    topicName = q.Topic?.TopicName,
                    imageUrl = Img(subjectId, q.ImageSource),
                    imageAnswerUrl = Img(subjectId, q.ImageAnswer),
                    scope = q.ScopeType,
                    authorId = q.AccountId,
                    authorName = q.ScopeType == "SYSTEM" ? "Hệ thống" : q.Account?.FullName,
                    status = q.ApprovalStatus,
                    rejectReason = q.RejectReason,
                    createdDate = q.CreatedDate,
                    questionType = q.QuestionType,
                    
                    isEssay = (q.QuestionType != null && q.QuestionType.StartsWith("LITERATURE"))
                              || (q.Answers.Count == 1 && q.Answers.First().AnswerLetter == "T"),
                    correctRate = rates.TryGetValue(q.QuestionId, out var rate) ? (int?)rate : null,
                    answers = q.Answers.OrderBy(a => a.AnswerLetter).Select(a => new
                    {
                        letter = a.AnswerLetter,
                        content = a.AnswerContent,
                        isCorrect = a.IsCorrect == 1
                    })
                })
        });
    }

    [HttpGet("stats")]
    public async Task<IActionResult> Stats([FromQuery] string? range)
    {
        var me = User.GetStaff();
        if (!me.HasScope)
            return BadRequest(new { message = "Tài khoản chưa được gán trường hoặc môn học." });

        var days = range switch { "7" => 7, "30" => 30, _ => 120 };  
        var now = DateTime.UtcNow;
        var from = now.AddDays(-days);
        var schoolId = me.SchoolId!;
        var subjectId = me.SubjectId!;
        var accountId = me.AccountId;
        var isHead = me.IsHead;

        var mine = await _db.Questions
            .Where(q => q.ScopeType == "SCHOOL" && q.SchoolId == schoolId
                        && q.Topic != null && q.Topic.SubjectId == subjectId
                        && (isHead || q.AccountId == accountId))
            .Select(q => new { q.ApprovalStatus, q.CreatedDate })
            .ToListAsync();
        var inRange = mine.Where(q => q.CreatedDate != null && q.CreatedDate >= from).ToList();
        var approved = inRange.Count(q => q.ApprovalStatus == Approval.Approved);
        var pending = inRange.Count(q => q.ApprovalStatus == Approval.Pending);
        var rejected = inRange.Count(q => q.ApprovalStatus == Approval.Rejected);
        var reviewed = approved + pending + rejected;
        int Pct(int n) => reviewed == 0 ? 0 : (int)Math.Round(100.0 * n / reviewed);

        var assignmentCount = await _db.Assignments
            .CountAsync(a => a.SchoolId == schoolId && a.SubjectId == subjectId && a.CreatedDate >= from
                             && (isHead || a.TeacherId == accountId));

        var attempts = (await _db.Attempts
            .Where(t => t.Exam.SubjectId == subjectId && t.Account.SchoolId == schoolId)
            .Select(t => new { t.AttemptId, t.Score, t.StartTime })
            .ToListAsync())
            .Where(t => DateTime.TryParse(t.StartTime, out var st) && st >= from)
            .ToList();
        var scores = attempts.Where(t => t.Score != null).Select(t => t.Score!.Value).ToList();
        var attemptIds = attempts.Select(t => t.AttemptId).ToHashSet();

        var answers = (await _db.StudentAnswers
            .Where(a => a.Attempt.Account.SchoolId == schoolId && a.Question.Topic != null
                        && a.Question.Topic.SubjectId == subjectId)
            .Select(a => new
            {
                a.AttemptId,
                a.QuestionId,
                a.IsCorrect,
                Topic = a.Question.Topic!.TopicName,
                Content = a.Question.QuestionContent
            })
            .ToListAsync())
            .Where(a => attemptIds.Contains(a.AttemptId) && a.IsCorrect != null)
            .ToList();

        var topicScores = answers
            .GroupBy(a => a.Topic)
            .Select(g => new
            {
                topic = g.Key,
                score = Math.Round(10.0 * g.Count(x => x.IsCorrect == 1) / g.Count(), 1),
                total = g.Count()
            })
            .OrderBy(x => x.topic).ToList();

        string Clip(string s)
        {
            var t = (s ?? "").Replace("\n", " ").Replace("\r", " ").Trim();
            return t.Length <= 70 ? t : t[..70] + "...";
        }
        var hardest = answers
            .GroupBy(a => a.QuestionId)
            .Where(g => g.Count() >= 2)
            .Select(g => new
            {
                content = Clip(g.First().Content),
                correctRate = (int)Math.Round(100.0 * g.Count(x => x.IsCorrect == 1) / g.Count()),
                total = g.Count()
            })
            .OrderBy(x => x.correctRate).ThenByDescending(x => x.total)
            .Take(3).ToList();

        var essayScores = await (from s in _db.AssignmentSubmissions
                                 join a in _db.Assignments on s.AssignmentId equals a.AssignmentId
                                 where a.SchoolId == schoolId && a.SubjectId == subjectId
                                       && s.Status == "RETURNED" && s.Score != null
                                       && (isHead || a.TeacherId == accountId)
                                 select s.Score!.Value).ToListAsync();
        var allScores = scores.Concat(essayScores).ToList();

        return Ok(new
        {
            range = range ?? "term",
            questionsCreated = inRange.Count,
            approvedRate = Pct(approved),
            approvedPercent = Pct(approved),
            pendingPercent = Pct(pending),
            rejectedPercent = Pct(rejected),
            assignmentCount,
            avgScore = allScores.Count == 0 ? (double?)null : Math.Round(allScores.Average(), 1),
            topicScores,
            hardestQuestions = hardest
        });
    }

    [HttpGet("mine/teachers")]
    public async Task<IActionResult> Teachers()
    {
        var me = User.GetStaff();
        if (!me.HasScope)
            return BadRequest(new { message = "Tài khoản chưa được gán trường hoặc môn học." });

        var list = await _db.Accounts
            .Where(a => a.RoleId == "R02" && a.Status == 1 && a.SubjectId == me.SubjectId && a.SchoolId == me.SchoolId)
            .OrderBy(a => a.FullName)
            .Select(a => new { id = a.AccountId, name = a.FullName, email = a.Email })
            .ToListAsync();
        return Ok(list);
    }
}
