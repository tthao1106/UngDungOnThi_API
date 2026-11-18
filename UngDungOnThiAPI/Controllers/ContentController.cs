using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UngDungOnThiAPI.DataAccess;

namespace UngDungOnThiAPI.Controllers;

/// API đọc dữ liệu đề thi / câu hỏi cho giao diện Giáo viên + Trưởng bộ môn (mới chỉ GET, không sửa DB).

[Route("api/[controller]")]
[ApiController]
public class ContentController : ControllerBase
{
    private readonly StudyAppContext _db;
    public ContentController(StudyAppContext db) { _db = db; }

    // Thư mục ảnh trong Dataset/Subject 
    private static string Folder(string subjectId) => subjectId switch
    {
        "SUB_MATH" => "Mathematics",
        "SUB_ENG" => "English",
        "SUB_LIT" => "Literature",
        _ => ""
    };

    private static string? Img(string subjectId, string? path) =>
        string.IsNullOrWhiteSpace(path) ? null : $"/dataset/{Folder(subjectId)}/{path.Replace('\\', '/')}";

    // GET api/content/SUB_MATH?schoolId=SC01
    // Trả về toàn bộ đề + câu hỏi + đáp án của 1 môn (đề SYSTEM, và đề của trường nếu có schoolId)
    [HttpGet("{subjectId}")]
    public async Task<IActionResult> Bundle(string subjectId, string? schoolId = null)
    {
        var subject = await _db.Subjects.FirstOrDefaultAsync(s => s.SubjectId == subjectId);
        if (subject == null) return NotFound(new { message = "Không có môn: " + subjectId });

        var exams = await _db.Exams
            .Where(e => e.SubjectId == subjectId && e.Status == 1 &&
                        (e.ScopeType == "SYSTEM" || (schoolId != null && e.SchoolId == schoolId)))
            .Include(e => e.ExamQuestions)
            .OrderBy(e => e.ExamName)
            .ToListAsync();

        var examIds = exams.Select(e => e.ExamId).ToList();
        var links = exams.SelectMany(e => e.ExamQuestions.Select(x => new { x.ExamId, x.QuestionId, x.QuestionOrder })).ToList();
        var qIds = links.Select(l => l.QuestionId).Distinct().ToList();

        var questions = await _db.Questions
            .Where(q => qIds.Contains(q.QuestionId))
            .Include(q => q.Answers)
            .Include(q => q.Topic)
            .ToListAsync();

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
                    answers = q.Answers.OrderBy(a => a.AnswerLetter).Select(a => new
                    {
                        letter = a.AnswerLetter,
                        content = a.AnswerContent,
                        isCorrect = a.IsCorrect == 1
                    })
                })
        });
    }

    // GET api/content/SUB_MATH/teachers?schoolId=SC01  -> giáo viên (R02) của môn trong trường
    [HttpGet("{subjectId}/teachers")]
    public async Task<IActionResult> Teachers(string subjectId, string? schoolId = null)
    {
        var q = _db.Accounts.Where(a => a.RoleId == "R02" && a.Status == 1 && a.SubjectId == subjectId);
        if (!string.IsNullOrEmpty(schoolId)) q = q.Where(a => a.SchoolId == schoolId);
        var list = await q.OrderBy(a => a.FullName)
            .Select(a => new { id = a.AccountId, name = a.FullName, email = a.Email }).ToListAsync();
        return Ok(list);
    }
}
