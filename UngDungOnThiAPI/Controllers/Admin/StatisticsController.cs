
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UngDungOnThiAPI.DataAccess;

namespace UngDungOnThiAPI.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/[controller]")]
    [Authorize(Roles = "R04")]
    public class StatisticsController : ControllerBase
    {
        private readonly StudyAppContext _context;

        public StatisticsController(StudyAppContext context)
        {
            _context = context;
        }

        // GET: api/admin/statistics/overview
        [HttpGet("overview")]
        public async Task<IActionResult> GetOverview()
        {
            // Thống kê trường học
            var totalSchools = await _context.Schools.CountAsync();

            // Thống kê tài khoản
            var totalAccounts = await _context.Accounts.CountAsync();

            var totalStudents = await _context.Accounts
                .CountAsync(a => a.RoleId == "R01");

            var totalTeachers = await _context.Accounts
                .CountAsync(a => a.RoleId == "R02");

            var totalHeadOfSubjects = await _context.Accounts
                .CountAsync(a => a.RoleId == "R03");

            var totalAdmins = await _context.Accounts
                .CountAsync(a => a.RoleId == "R04");

            // Trạng thái tài khoản
            var activeAccounts = await _context.Accounts
                .CountAsync(a => a.Status == 1);

            var lockedAccounts = await _context.Accounts
                .CountAsync(a => a.Status == 0);

            // Thống kê học tập
            var totalAttempts = await _context.Attempts.CountAsync();

            // Chỉ tính đề thi chưa bị xóa
            var totalExams = await _context.Exams
                .CountAsync(e => !e.IsDeleted);

            return Ok(new
            {
                totalSchools,
                totalAccounts,
                totalStudents,
                totalTeachers,
                totalHeadOfSubjects,
                totalAdmins,
                activeAccounts,
                lockedAccounts,
                totalAttempts,
                totalExams
            });
        }
    }
}
