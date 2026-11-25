
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UngDungOnThiAPI.DataAccess;
using UngDungOnThiAPI.Models.Entities;


namespace UngDungOnThiAPI.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/[controller]")]
    [Authorize(Roles = "R04")]
    public class QuestionController : ControllerBase
    {
        private readonly StudyAppContext _context;
        public QuestionController(StudyAppContext context)
        {
            _context = context;
        }
        [HttpGet]
        public async Task<IActionResult> GetQuestions(
            [FromQuery] string? subjectId, //Query String trên URL
            [FromQuery] string? topicId,
            [FromQuery] string? difficulty,
            [FromQuery] int? partNumber,
            [FromQuery] string? search,
            [FromQuery] string? questionType,
            [FromQuery] bool onlyUnused = false
        )
        {
            var query = _context.Questions.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(subjectId))
            {
                query = query.Where(q => q.Topic != null && q.Topic.SubjectId == subjectId);
            }
            if (!string.IsNullOrWhiteSpace(topicId))
            {
                query = query.Where(q => q.TopicId == topicId);
            }

            if (!string.IsNullOrWhiteSpace(difficulty))
            {
                query = query.Where(q => q.Difficulty == difficulty);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                string keyword = search.Trim();

                query = query.Where(q =>
                    q.QuestionContent.Contains(keyword));
            }
            // Lọc theo loại câu hỏi
            if (!string.IsNullOrWhiteSpace(questionType))
            {
                var allowedTypes = new[]
                {
                    "MULTIPLE_CHOICE",
                    "TRUE_FALSE",
                    "SHORT_ANSWER",
                    "LITERATURE_READING",
                    "LITERATURE_WRITING"
                };

                if (!allowedTypes.Contains(questionType))
                {
                    return BadRequest(new
                    {
                        message = "QuestionType không hợp lệ"
                    });
                }

                query = query.Where(q => q.QuestionType == questionType);
            }
            else if (partNumber.HasValue)
            {
                // Giữ nguyên cách lọc của đề Toán
                string? mathQuestionType = partNumber.Value switch
                {
                    1 => "MULTIPLE_CHOICE",
                    2 => "TRUE_FALSE",
                    3 => "SHORT_ANSWER",
                    _ => null
                };

                if (mathQuestionType == null)
                {
                    return BadRequest(new
                    {
                        message = "PartNumber phải là 1, 2 hoặc 3"
                    });
                }

                query = query.Where(q =>
                    q.QuestionType == mathQuestionType);
            }
            if (onlyUnused)
            {
                query = query.Where(q => !q.ExamQuestions.Any());
            }
            var questions = await query.OrderBy(q => q.QuestionId).Select(q => new
            {
                questionId = q.QuestionId,
                questionContent = q.QuestionContent,
                questionType = q.QuestionType,
                difficulty = q.Difficulty,
                topicId = q.TopicId,
                topicName = q.Topic != null
                        ? q.Topic.TopicName
                        : null,
                subjectId = q.Topic != null
                        ? q.Topic.SubjectId
                        : null,
                imageSource = q.ImageSource,

                // Câu hỏi đã được đưa vào ít nhất một đề thi
                isUsed = q.ExamQuestions.Any()
            }).ToListAsync();
            return Ok(new
            {
                total = questions.Count(),
                data = questions
            });
        }

    }
}