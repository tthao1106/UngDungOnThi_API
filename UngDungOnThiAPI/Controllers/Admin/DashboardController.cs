using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UngDungOnThiAPI.DataAccess;

namespace UngDungOnThiAPI.Controllers.Admin
{
    [Route("api/admin/[controller]")]
    [ApiController]
    public class DashboardController: ControllerBase
    {
        private readonly StudyAppContext _context;
        public DashboardController(StudyAppContext context)
        {
            _context = context;
        }

        [HttpGet("summary")]
        public async Task<IActionResult> GetSummary()
        {
            var totalAccounts = await _context.Accounts.CountAsync();
            var totalSchools = await _context.Schools.CountAsync();
            var totalQuestions = await _context.Questions.CountAsync();
            var totalExams = await _context.Exams.CountAsync();
            var totalMaterials = await _context.StudyMaterials.CountAsync();
            return Ok(new
            {
                totalAccounts = totalAccounts,
                totalSchools = totalSchools,
                totalQuestions = totalQuestions,
                totalExams = totalExams,
                totalMaterials = totalMaterials
            });
        }
    }
}