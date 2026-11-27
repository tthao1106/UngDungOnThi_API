
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UngDungOnThiAPI.DataAccess;
using UngDungOnThiAPI.Models.Entities;

namespace UngDungOnThiAPI.Controllers;

[Route("api/exams")]
[ApiController]
[Authorize]
public class ExamsController : ControllerBase
{
    private readonly StudyAppContext _context;

    public ExamsController(StudyAppContext context)
    {
        _context = context;
    }

    private string? GetAccountId()
    {
        return User.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
    }

    private IActionResult? ValidateAccount(string? accountId)
    {
        if (string.IsNullOrEmpty(accountId))
        {
            return Unauthorized(new
            {
                message = "Token không hợp lệ hoặc không có mã tài khoản."
            });
        }

        return null;
    }

    // =========================================================
    // GET: api/exams
    // Lấy danh sách đề thi
    // =========================================================
    [HttpGet]
    public async Task<IActionResult> GetExams(
        [FromQuery] string? subjectId)
    {
        var accountId = GetAccountId();

        var validation = ValidateAccount(accountId);
        if (validation != null)
            return validation;

        var schoolId = User.FindFirstValue("SchoolId");

        var query = _context.Exams
            .AsNoTracking()
            .Where(e =>
                e.Status == 1 &&
                (
                    e.ScopeType == "SYSTEM" ||
                    (e.ScopeType == "SCHOOL" &&
                     e.SchoolId == schoolId)
                )
            );

        if (!string.IsNullOrEmpty(subjectId))
        {
            query = query.Where(e => e.SubjectId == subjectId);
        }

        var exams = await query
            .OrderByDescending(e => e.CreatedDate)
            .Select(e => new
            {
                e.ExamId,
                e.ExamName,
                e.Description,
                e.Duration,
                e.TotalQuestions,
                e.ExamType,
                e.ScopeType,
                e.CreatedDate,
                e.SubjectId,

                SubjectName = e.Subject != null
                    ? e.Subject.SubjectName
                    : null
            })
            .ToListAsync();

        return Ok(exams);
    }

    // =========================================================
    // GET: api/exams/{id}
    // Lấy chi tiết đề thi
    // Không trả đáp án đúng trước khi nộp bài
    // =========================================================
    [HttpGet("{id}")]
    public async Task<IActionResult> GetExamDetail(string id)
    {
        var accountId = GetAccountId();

        var validation = ValidateAccount(accountId);
        if (validation != null)
            return validation;

        var schoolId = User.FindFirstValue("SchoolId");

        var exam = await _context.Exams
            .AsNoTracking()
            .Where(e =>
                e.ExamId == id &&
                e.Status == 1 &&
                (
                    e.ScopeType == "SYSTEM" ||
                    (e.ScopeType == "SCHOOL" &&
                     e.SchoolId == schoolId)
                )
            )
            .Select(e => new
            {
                e.ExamId,
                e.ExamName,
                e.Description,
                e.Duration,
                e.TotalQuestions,
                e.ExamType,
                e.ScopeType,
                e.CreatedDate,
                e.SubjectId,

                SubjectName = e.Subject != null
                    ? e.Subject.SubjectName
                    : null,

                Questions = e.ExamQuestions
                    .OrderBy(eq => eq.QuestionOrder)
                    .Select(eq => new
                    {
                        eq.Question.QuestionId,
                        eq.Question.QuestionContent,
                        eq.Question.QuestionType,
                        eq.Question.Difficulty,
                        eq.Question.ImageSource,
                        eq.QuestionOrder,
                        eq.PartNumber,

                        Answers = eq.Question.QuestionType == "SHORT_ANSWER"
                            ? new List<object>()
                            : eq.Question.Answers
                                .Select(a => new
                                {
                                    a.AnswerId,
                                    a.AnswerContent,
                                    a.AnswerLetter
                                })
                                .Select(a => (object)a)
                                .ToList()
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync();

        if (exam == null)
        {
            return NotFound(new
            {
                message = "Không tìm thấy đề thi hoặc bạn không có quyền truy cập."
            });
        }

        return Ok(exam);
    }

    // =========================================================
    // POST: api/exams/{id}/start
    // Bắt đầu làm bài
    // =========================================================
    [HttpPost("{id}/start")]
    public async Task<IActionResult> StartExam(string id)
    {
        var accountId = GetAccountId();

        var validation = ValidateAccount(accountId);
        if (validation != null)
            return validation;

        var schoolId = User.FindFirstValue("SchoolId");

        var exam = await _context.Exams
            .FirstOrDefaultAsync(e =>
                e.ExamId == id &&
                e.Status == 1 &&
                (
                    e.ScopeType == "SYSTEM" ||
                    (e.ScopeType == "SCHOOL" &&
                     e.SchoolId == schoolId)
                )
            );

        if (exam == null)
        {
            return NotFound(new
            {
                message = "Không tìm thấy đề thi hoặc bạn không có quyền truy cập."
            });
        }

        var attempt = new Attempt
        {
            AttemptId = $"ATT_{Guid.NewGuid():N}",
            AccountId = accountId!,
            ExamId = exam.ExamId,
            StartTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            EndTime = null,
            Score = null,
            AttemptStatus = "IN_PROGRESS"
        };

        _context.Attempts.Add(attempt);

        await _context.SaveChangesAsync();

        return Ok(new
        {
            message = "Bắt đầu làm bài thành công.",
            attemptId = attempt.AttemptId,
            examId = exam.ExamId,
            examName = exam.ExamName,
            duration = exam.Duration,
            totalQuestions = exam.TotalQuestions,
            startTime = attempt.StartTime,
            attemptStatus = attempt.AttemptStatus
        });
    }

    // =========================================================
    // POST: api/exams/{id}/answers
    // Lưu đáp án học sinh
    // =========================================================
    [HttpPost("{id}/answers")]
    public async Task<IActionResult> SaveAnswer(
        string id,
        [FromBody] SaveExamAnswerRequest request)
    {
        var accountId = GetAccountId();

        var validation = ValidateAccount(accountId);
        if (validation != null)
            return validation;

        if (request == null ||
            string.IsNullOrWhiteSpace(request.AttemptId) ||
            string.IsNullOrWhiteSpace(request.QuestionId))
        {
            return BadRequest(new
            {
                message = "Thiếu AttemptId hoặc QuestionId."
            });
        }

        var attempt = await _context.Attempts
            .FirstOrDefaultAsync(a =>
                a.AttemptId == request.AttemptId &&
                a.AccountId == accountId &&
                a.ExamId == id);

        if (attempt == null)
        {
            return NotFound(new
            {
                message = "Không tìm thấy lượt làm bài."
            });
        }

        if (attempt.AttemptStatus != "IN_PROGRESS")
        {
            return BadRequest(new
            {
                message = "Lượt làm bài đã kết thúc, không thể sửa đáp án."
            });
        }

        var saveError = await UpsertAnswerAsync(id, request.AttemptId, request);
        if (saveError != null)
            return saveError;

        var studentAnswerId = _context.StudentAnswers.Local
            .First(a =>
                a.AttemptId == request.AttemptId &&
                a.QuestionId == request.QuestionId)
            .StudentAnswerId;

        await _context.SaveChangesAsync();

        return Ok(new
        {
            message = "Lưu đáp án thành công.",
            attemptId = request.AttemptId,
            questionId = request.QuestionId,
            studentAnswerId
        });
    }

    [HttpPost("{id}/answers/batch")]
    public async Task<IActionResult> SaveAnswers(
        string id,
        [FromBody] SaveExamAnswersRequest request)
    {
        var accountId = GetAccountId();

        var validation = ValidateAccount(accountId);
        if (validation != null)
            return validation;

        if (request == null ||
            string.IsNullOrWhiteSpace(request.AttemptId) ||
            request.Answers == null)
        {
            return BadRequest(new
            {
                message = "Thiếu AttemptId hoặc danh sách đáp án."
            });
        }

        var attempt = await _context.Attempts
            .FirstOrDefaultAsync(a =>
                a.AttemptId == request.AttemptId &&
                a.AccountId == accountId &&
                a.ExamId == id);

        if (attempt == null)
        {
            return NotFound(new
            {
                message = "Không tìm thấy lượt làm bài."
            });
        }

        if (attempt.AttemptStatus != "IN_PROGRESS")
        {
            return BadRequest(new
            {
                message = "Lượt làm bài đã kết thúc, không thể sửa đáp án."
            });
        }

        foreach (var answer in request.Answers)
        {
            var saveError = await UpsertAnswerAsync(
                id,
                request.AttemptId,
                answer);
            if (saveError != null)
                return saveError;
        }

        await _context.SaveChangesAsync();

        return Ok(new
        {
            message = "Lưu đáp án thành công.",
            attemptId = request.AttemptId,
            savedCount = request.Answers.Count
        });
    }

    private async Task<IActionResult?> UpsertAnswerAsync(
        string examId,
        string attemptId,
        SaveExamAnswerRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.QuestionId))
        {
            return BadRequest(new
            {
                message = "Thiếu QuestionId."
            });
        }

        var examQuestion = await _context.ExamQuestions
            .AnyAsync(eq =>
                eq.ExamId == examId &&
                eq.QuestionId == request.QuestionId);

        if (!examQuestion)
        {
            return BadRequest(new
            {
                message = "Câu hỏi không thuộc đề thi này."
            });
        }

        var question = await _context.Questions
            .Include(q => q.Answers)
            .FirstOrDefaultAsync(q => q.QuestionId == request.QuestionId);

        if (question == null)
        {
            return NotFound(new
            {
                message = "Không tìm thấy câu hỏi."
            });
        }

        var questionType = question.QuestionType?.ToUpperInvariant();

        if (questionType == "MULTIPLE_CHOICE")
        {
            if (string.IsNullOrWhiteSpace(request.AnswerId))
            {
                return BadRequest(new
                {
                    message = "Bạn chưa chọn đáp án trắc nghiệm."
                });
            }

            var validAnswer = question.Answers.Any(a =>
                a.AnswerId == request.AnswerId);

            if (!validAnswer)
            {
                return BadRequest(new
                {
                    message = "Đáp án không thuộc câu hỏi này."
                });
            }
        }
        else if (questionType == "TRUE_FALSE")
        {
            if (request.TrueFalseAnswers == null)
            {
                return BadRequest(new
                {
                    message = "Bạn chưa gửi đáp án đúng/sai."
                });
            }

            var validLetters = question.Answers
                .Select(a => a.AnswerLetter.ToUpperInvariant())
                .ToHashSet();

            foreach (var key in request.TrueFalseAnswers.Keys)
            {
                if (!validLetters.Contains(key.ToUpperInvariant()))
                {
                    return BadRequest(new
                    {
                        message = $"Đáp án {key} không hợp lệ."
                    });
                }
            }
        }
        else if (questionType == "SHORT_ANSWER" ||
                 questionType == "LITERATURE_READING" ||
                 questionType == "LITERATURE_WRITING")
        {
            if (request.AnswerText == null)
            {
                return BadRequest(new
                {
                    message = "Bạn chưa nhập câu trả lời."
                });
            }
        }
        else
        {
            return BadRequest(new
            {
                message = "Loại câu hỏi này chưa được hỗ trợ lưu đáp án."
            });
        }

        var studentAnswer = _context.StudentAnswers.Local
            .FirstOrDefault(a =>
                a.AttemptId == attemptId &&
                a.QuestionId == request.QuestionId);

        studentAnswer ??= await _context.StudentAnswers
            .FirstOrDefaultAsync(a =>
                a.AttemptId == attemptId &&
                a.QuestionId == request.QuestionId);

        if (studentAnswer == null)
        {
            studentAnswer = new StudentAnswer
            {
                StudentAnswerId = $"SA_{Guid.NewGuid():N}",
                AttemptId = attemptId,
                QuestionId = request.QuestionId
            };

            _context.StudentAnswers.Add(studentAnswer);
        }

        studentAnswer.AnswerId =
            questionType == "MULTIPLE_CHOICE"
                ? request.AnswerId
                : null;

        studentAnswer.AnswerText =
            questionType == "SHORT_ANSWER" ||
            questionType == "LITERATURE_READING" ||
            questionType == "LITERATURE_WRITING"
                ? request.AnswerText
                : null;

        studentAnswer.TrueFalseAnswers =
            questionType == "TRUE_FALSE"
                ? JsonSerializer.Serialize(
                    request.TrueFalseAnswers!.ToDictionary(
                        x => x.Key.ToUpperInvariant(),
                        x => x.Value))
                : null;

        studentAnswer.IsMarked = request.IsMarked ? 1 : 0;
        studentAnswer.AnsweredAt =
            DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

        return null;
    }

    // =========================================================
    // POST: api/exams/{id}/submit
    // Nộp bài và chấm điểm
    // =========================================================
    [HttpPost("{id}/submit")]
    public async Task<IActionResult> SubmitExam(
        string id,
        [FromBody] SubmitExamRequest request)
    {
        var accountId = GetAccountId();

        var validation = ValidateAccount(accountId);
        if (validation != null)
            return validation;

        if (request == null ||
            string.IsNullOrWhiteSpace(request.AttemptId))
        {
            return BadRequest(new
            {
                message = "Thiếu AttemptId."
            });
        }

        var attempt = await _context.Attempts
            .FirstOrDefaultAsync(a =>
                a.AttemptId == request.AttemptId &&
                a.AccountId == accountId &&
                a.ExamId == id);

        if (attempt == null)
        {
            return NotFound(new
            {
                message = "Không tìm thấy lượt làm bài."
            });
        }

        if (attempt.AttemptStatus != "IN_PROGRESS")
        {
            return BadRequest(new
            {
                message = "Bài thi đã được nộp trước đó."
            });
        }

        var examQuestions = await _context.ExamQuestions
            .Where(eq => eq.ExamId == id)
            .Include(eq => eq.Question)
                .ThenInclude(q => q.Answers)
            .OrderBy(eq => eq.QuestionOrder)
            .ToListAsync();

        var studentAnswers = await _context.StudentAnswers
            .Where(a => a.AttemptId == request.AttemptId)
            .ToListAsync();

        int totalItems = 0;
        int correctItems = 0;
        int unansweredItems = 0;
        int unsupportedQuestions = 0;
        int manualGradingQuestionCount = 0;
        int pendingManualGradingCount = 0;
        int unansweredManualQuestionCount = 0;

        var details = new List<object>();

        foreach (var examQuestion in examQuestions)
        {
            var question = examQuestion.Question;

            var studentAnswer = studentAnswers.FirstOrDefault(a =>
                a.QuestionId == question.QuestionId);

            var questionType = question.QuestionType?.ToUpperInvariant();

            // -------------------------------------------------
            // TRẮC NGHIỆM
            // -------------------------------------------------
            if (questionType == "MULTIPLE_CHOICE")
            {
                totalItems++;

                var correctAnswer = question.Answers
                    .FirstOrDefault(a => a.IsCorrect == 1);

                bool isAnswered =
                    !string.IsNullOrWhiteSpace(studentAnswer?.AnswerId);

                bool isCorrect =
                    isAnswered &&
                    correctAnswer != null &&
                    studentAnswer!.AnswerId == correctAnswer.AnswerId;

                if (isCorrect)
                    correctItems++;

                if (!isAnswered)
                    unansweredItems++;

                details.Add(new
                {
                    questionId = question.QuestionId,
                    questionContent = question.QuestionContent,
                    questionType = question.QuestionType,
                    questionOrder = examQuestion.QuestionOrder,
                    studentAnswerId = studentAnswer?.AnswerId,
                    correctAnswerId = correctAnswer?.AnswerId,
                    isAnswered,
                    isCorrect,
                    explanation = question.Explanation
                });
            }

            // -------------------------------------------------
            // ĐÚNG / SAI
            // -------------------------------------------------
            else if (questionType == "TRUE_FALSE")
            {
                var submitted = ParseTrueFalseAnswers(
                    studentAnswer?.TrueFalseAnswers);

                var propositions = new List<object>();

                bool allPropositionsCorrect = true;
                bool hasProposition = false;

                foreach (var answer in question.Answers)
                {
                    totalItems++;
                    hasProposition = true;

                    var letter = answer.AnswerLetter.ToUpperInvariant();

                    bool isAnswered = submitted.ContainsKey(letter);

                    bool selectedValue =
                        isAnswered && submitted[letter];

                    bool correctValue = answer.IsCorrect == 1;

                    bool isCorrect =
                        isAnswered && selectedValue == correctValue;

                    if (isCorrect)
                    {
                        correctItems++;
                    }
                    else
                    {
                        allPropositionsCorrect = false;
                    }

                    if (!isAnswered)
                    {
                        unansweredItems++;
                    }

                    propositions.Add(new
                    {
                        answerLetter = letter,
                        studentAnswer = isAnswered
                            ? selectedValue
                            : (bool?)null,
                        correctAnswer = correctValue,
                        isAnswered,
                        isCorrect
                    });
                }

                bool questionIsCorrect =
                    hasProposition && allPropositionsCorrect;

                details.Add(new
                {
                    questionId = question.QuestionId,
                    questionContent = question.QuestionContent,
                    questionType = question.QuestionType,
                    questionOrder = examQuestion.QuestionOrder,
                    propositions,
                    isCorrect = questionIsCorrect,
                    explanation = question.Explanation
                });
            }

            // -------------------------------------------------
            // TỰ LUẬN NGẮN
            // -------------------------------------------------
            else if (questionType == "SHORT_ANSWER")
            {
                totalItems++;

                var correctAnswer = question.Answers
                    .FirstOrDefault(a => a.IsCorrect == 1)
                    ?? question.Answers.FirstOrDefault();

                bool isAnswered =
                    !string.IsNullOrWhiteSpace(studentAnswer?.AnswerText);

                bool isCorrect =
                    isAnswered &&
                    correctAnswer != null &&
                    NormalizeShortAnswer(studentAnswer!.AnswerText!)
                        == NormalizeShortAnswer(correctAnswer.AnswerContent);

                if (isCorrect)
                    correctItems++;

                if (!isAnswered)
                    unansweredItems++;

                details.Add(new
                {
                    questionId = question.QuestionId,
                    questionContent = question.QuestionContent,
                    questionType = question.QuestionType,
                    questionOrder = examQuestion.QuestionOrder,
                    studentAnswer = studentAnswer?.AnswerText,
                    correctAnswer = correctAnswer?.AnswerContent,
                    isAnswered,
                    isCorrect,
                    explanation = question.Explanation
                });
            }
            else if (questionType == "LITERATURE_READING" ||
                     questionType == "LITERATURE_WRITING")
            {
                manualGradingQuestionCount++;

                var answerText = studentAnswer?.AnswerText;
                bool isAnswered = !string.IsNullOrWhiteSpace(answerText);
                if (isAnswered)
                    pendingManualGradingCount++;
                else
                    unansweredManualQuestionCount++;

                details.Add(new
                {
                    questionId = question.QuestionId,
                    questionContent = question.QuestionContent,
                    questionType = question.QuestionType,
                    questionOrder = examQuestion.QuestionOrder,
                    studentAnswer = answerText,
                    isAnswered,
                    requiresManualGrading = true
                });
            }
            else
            {
                unsupportedQuestions++;
            }
        }

        if (totalItems == 0 && manualGradingQuestionCount == 0)
        {
            return BadRequest(new
            {
                message = "Đề thi chưa có câu hỏi thuộc loại được hỗ trợ chấm điểm."
            });
        }

        // Tính điểm theo thang 10
        double? score = totalItems == 0
            ? null
            : Math.Round(correctItems * 10.0 / totalItems, 2);

        attempt.Score = score;
        attempt.EndTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        attempt.AttemptStatus = "SUBMITTED";

        await _context.SaveChangesAsync();

        return Ok(new
        {
            message = "Nộp bài thành công.",
            attemptId = attempt.AttemptId,
            examId = attempt.ExamId,
            score,
            totalItems,
            correctItems,
            wrongItems = totalItems - correctItems - unansweredItems,
            unansweredItems,
            unsupportedQuestions,
            manualGradingQuestionCount,
            pendingManualGradingCount,
            unansweredManualQuestionCount,
            manualGradingPending = pendingManualGradingCount > 0,
            startTime = attempt.StartTime,
            endTime = attempt.EndTime,
            attemptStatus = attempt.AttemptStatus,
            details
        });
    }

    // =========================================================
    // Đọc đáp án đúng/sai từ JSON
    // =========================================================
    private static Dictionary<string, bool> ParseTrueFalseAnswers(
        string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new Dictionary<string, bool>();
        }

        try
        {
            var result =
                JsonSerializer.Deserialize<Dictionary<string, bool>>(json);

            return result?.ToDictionary(
                x => x.Key.ToUpperInvariant(),
                x => x.Value)
                ?? new Dictionary<string, bool>();
        }
        catch
        {
            return new Dictionary<string, bool>();
        }
    }

    // =========================================================
    // Chuẩn hóa câu trả lời ngắn
    // =========================================================
    private static string NormalizeShortAnswer(string value)
    {
        return Regex.Replace(
            value.Trim().Replace(',', '.').ToLowerInvariant(),
            @"\s+",
            "");
    }
}

// =============================================================
// Request lưu đáp án
// =============================================================
public class SaveExamAnswerRequest
{
    public string AttemptId { get; set; } = "";

    public string QuestionId { get; set; } = "";

    public string? AnswerId { get; set; }

    public string? AnswerText { get; set; }

    public Dictionary<string, bool>? TrueFalseAnswers { get; set; }

    public bool IsMarked { get; set; }
}

public class SaveExamAnswersRequest
{
    public string AttemptId { get; set; } = "";

    public List<SaveExamAnswerRequest>? Answers { get; set; } = new();
}

// =============================================================
// Request nộp bài
// =============================================================
public class SubmitExamRequest
{
    public string AttemptId { get; set; } = "";
}
