
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UngDungOnThiAPI.DataAccess;

namespace UngDungOnThiAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
public class SubjectController : ControllerBase
{
    private readonly StudyAppContext _context;

    public SubjectController(StudyAppContext context)
    {
        _context = context;
    }

    // GET: api/Subject
    [HttpGet]
    public async Task<IActionResult> GetSubjects()
    {
        var subjects = await _context.Subjects
            .Select(s => new
            {
                s.SubjectId,
                s.SubjectName,
                s.Description,
                s.Status
            })
            .ToListAsync();

        return Ok(subjects);
    }

    // GET: api/Subject/SUB_MATH
    [HttpGet("{id}")]
    public async Task<IActionResult> GetSubject(string id)
    {
        var subject = await _context.Subjects
            .Where(s => s.SubjectId == id)
            .Select(s => new
            {
                s.SubjectId,
                s.SubjectName,
                s.Description,
                s.Status
            })
            .FirstOrDefaultAsync();

        if (subject == null)
        {
            return NotFound(new
            {
                message = "Không tìm thấy môn học."
            });
        }

        return Ok(subject);
    }
}
