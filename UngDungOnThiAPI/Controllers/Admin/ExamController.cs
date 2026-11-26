
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Reflection.Metadata.Ecma335;
using System.Security.Claims;
using UngDungOnThiAPI.DataAccess;
using UngDungOnThiAPI.DTOs;
using UngDungOnThiAPI.Models.Entities;

namespace UngDungOnThiAPI.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/[controller]")]
    [Authorize(Roles = "R04")]
    public class ExamController : ControllerBase
    {
        private readonly StudyAppContext _context;

        public ExamController(StudyAppContext context)
        {
            _context = context;
        }

        // GET: api/admin/exam
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var exams = await _context.Exams.Where(e => !e.IsDeleted)
                .OrderByDescending(e => e.CreatedDate)
                .Select(e => new
                {
                    examId = e.ExamId,
                    examName = e.ExamName,
                    description = e.Description,
                    duration = e.Duration,
                    totalQuestion = e.TotalQuestions,
                    scopeType = e.ScopeType,
                    schoolId = e.SchoolId ?? "",
                    accountId = e.AccountId ?? "",
                    examType = e.ExamType,
                    createdDate = e.CreatedDate,
                    status = e.Status,
                    subjectId = e.SubjectId
                })
                .ToListAsync();

            return Ok(exams);
        }

        // POST: api/admin/exam
        [HttpPost]
        public async Task<IActionResult> CreateExam(
            [FromBody] CreateExamRequest request)
        {
            // 1. Kiểm tra dữ liệu cơ bản
            if (string.IsNullOrWhiteSpace(request.ExamName))
            {
                return BadRequest(new
                {
                    message = "Tên đề thi không được để trống"
                });
            }

            if (request.Duration <= 0)
            {
                return BadRequest(new
                {
                    message = "Thời gian làm bài không hợp lệ"
                });
            }

            if (string.IsNullOrWhiteSpace(request.SubjectId))
            {
                return BadRequest(new
                {
                    message = "Vui lòng chọn môn học"
                });
            }

            if (request.Questions == null || request.Questions.Count == 0)
            {
                return BadRequest(new
                {
                    message = "Đề thi phải có ít nhất một câu hỏi"
                });
            }

            // 2. Lấy AccountId từ JWT
            string? accountId =
                User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User.FindFirstValue("sub");

            if (string.IsNullOrEmpty(accountId))
            {
                return Unauthorized(new
                {
                    message = "Không xác định được tài khoản đăng nhập"
                });
            }

            // 3. Kiểm tra môn học
            bool subjectExists = await _context.Subjects
                .AnyAsync(s => s.SubjectId == request.SubjectId);

            if (!subjectExists)
            {
                return BadRequest(new
                {
                    message = "Môn học không tồn tại"
                });
            }

            // 4. Kiểm tra câu hỏi trùng lặp
            var questionIds = request.Questions
                .Select(q => q.QuestionId)
                .ToList();

            if (questionIds.Any(string.IsNullOrWhiteSpace))
            {
                return BadRequest(new
                {
                    message = "ID câu hỏi không hợp lệ"
                });
            }

            if (questionIds.Distinct().Count() != questionIds.Count)
            {
                return BadRequest(new
                {
                    message = "Danh sách câu hỏi bị trùng"
                });
            }

            if (request.Questions.Any(q => q.QuestionOrder <= 0))
            {
                return BadRequest(new
                {
                    message = "Thứ tự câu hỏi phải lớn hơn 0"
                });
            }

            if (request.Questions
                .Select(q => q.QuestionOrder)
                .Distinct().Count() != request.Questions.Count)
            {
                return BadRequest(new
                {
                    message = "Thứ tự câu hỏi không được trùng nhau"
                });
            }

            // 5. Kiểm tra các câu hỏi có tồn tại không
            var existingQuestionIds = await _context.Questions
                .Where(q => questionIds.Contains(q.QuestionId))
                .Select(q => q.QuestionId)
                .ToListAsync();

            var missingQuestionIds = questionIds
                .Except(existingQuestionIds)
                .ToList();

            if (missingQuestionIds.Count > 0)
            {
                return BadRequest(new
                {
                    message = "Một số câu hỏi không tồn tại",
                    questionIds = missingQuestionIds
                });
            }

            // 6. Tạo ExamId dạng EX001, EX002...
            var existingExamIds = await _context.Exams
                .Select(e => e.ExamId)
                .ToListAsync();

            int maxNumber = existingExamIds
                .Where(id =>
                    id.StartsWith("EX") &&
                    id.Length == 5 &&
                    int.TryParse(id.Substring(2), out _))
                .Select(id => int.Parse(id.Substring(2)))
                .DefaultIfEmpty(0)
                .Max();

            string newExamId = $"EX{(maxNumber + 1):D3}";

            // 7. Tạo thông tin đề thi
            var exam = new Exam
            {
                ExamId = newExamId,
                ExamName = request.ExamName.Trim(),
                Description = request.Description,
                Duration = request.Duration,
                TotalQuestions = request.Questions.Count,
                ScopeType = "SYSTEM",
                SchoolId = null,
                AccountId = accountId,
                ExamType = request.ExamType,
                CreatedDate = DateTime.UtcNow,
                Status = 1,
                SubjectId = request.SubjectId
            };

            // 8. Gắn câu hỏi vào đề thi
            var examQuestions = request.Questions
                .Select(q => new ExamQuestion
                {
                    ExamId = newExamId,
                    QuestionId = q.QuestionId,
                    QuestionOrder = q.QuestionOrder,
                    PartNumber = q.PartNumber
                })
                .ToList();

            // 9. Lưu cả đề thi và danh sách câu hỏi
            _context.Exams.Add(exam);
            _context.ExamQuestions.AddRange(examQuestions);

            await _context.SaveChangesAsync();

            // 10. Trả kết quả
            return StatusCode(201, new
            {
                message = "Tạo đề thi thành công",
                examId = newExamId,
                examName = exam.ExamName,
                totalQuestions = exam.TotalQuestions
            });
        }

        // DELETE: api/admin/exam/EX001

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteExam(string id)
        {
            try
            {
                var exam = await _context.Exams
                    .FirstOrDefaultAsync(e => e.ExamId == id);

                if (exam == null || exam.IsDeleted == true)
                {
                    return NotFound(new
                    {
                        message = "Không tìm thấy đề thi",
                        examId = id
                    });
                }

                exam.IsDeleted = true;

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    message = "Xóa đề thi thành công",
                    examId = exam.ExamId
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    message = "Lỗi khi xóa đề thi",
                    error = ex.Message,
                    innerError = ex.InnerException?.Message
                });
            }
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(string id)
        {
            var exam = await _context.Exams.Where(e=>e.ExamId == id && !e.IsDeleted).Select(e=>new
            {
                examId = e.ExamId,
                 examName = e.ExamName,
                description = e.Description,
                duration = e.Duration,
                totalQuestion = e.TotalQuestions,
                scopeType = e.ScopeType,
                schoolId = e.SchoolId,
                accountId = e.AccountId,
                examType = e.ExamType,
                createdDate = e.CreatedDate,
                status = e.Status,
                subjectId = e.SubjectId,
                questions = e.ExamQuestions.OrderBy(eq => eq.QuestionOrder).Select(eq=> new
                {
                    questionId = eq.Question.QuestionId,
                    questionOrder = eq.QuestionOrder,
                    partNumber = eq.PartNumber,

                    questionContent = eq.Question.QuestionContent,
                    questionType = eq.Question.QuestionType,
                    difficulty = eq.Question.Difficulty,
                    explanation = eq.Question.Explanation,
                    imageSource = eq.Question.ImageSource,
                    imageAnswer = eq.Question.ImageAnswer,

                    answers = eq.Question.Answers
                        .OrderBy(a => a.AnswerLetter)
                        .Select(a => new
                        {
                            answerId = a.AnswerId,
                            answerContent = a.AnswerContent,
                            answerLetter = a.AnswerLetter,
                            isCorrect = a.IsCorrect
                        })
                        .ToList()
                }).ToList()
            }).FirstOrDefaultAsync();
            if(exam == null)
            {
                return NotFound(new
                {
                    message = "Không tìm thấy đề thi",
                    examId = id
                }
                );
            }
            return Ok(exam);
        }
        
    }
}

