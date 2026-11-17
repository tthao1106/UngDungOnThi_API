using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UngDungOnThiAPI.DataAccess;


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

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var exams = await _context.Exams.OrderByDescending(e => e.CreatedDate)
            .Select(e => new
            {
                examId = e.ExamId,
                examName = e.ExamName,
                description = e.Description,
                duration = e.Duration,
                totalQuestion = e.TotalQuestions,
                scopeType = e.ScopeType,
                schoolId = e.SchoolId ?? String.Empty,
                accountId = e.AccountId ?? String.Empty,
                examType = e.ExamType,
                createdDate = e.CreatedDate,
                status = e.Status,
                subjectId = e.SubjectId
            }).ToListAsync();

            return Ok(exams);
        }

    }
}