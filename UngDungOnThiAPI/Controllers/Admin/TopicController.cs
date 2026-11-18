
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UngDungOnThiAPI.DataAccess;

namespace UngDungOnThiAPI.Controllers.Admin;

[ApiController]
[Route("api/admin/[controller]")]
public class TopicController : ControllerBase
{
    private readonly StudyAppContext _context;

    public TopicController(StudyAppContext context)
    {
        _context = context;
    }

    // GET: api/admin/Topic?subjectId=...
    [HttpGet]
    public async Task<IActionResult> GetTopics(
        [FromQuery] string? subjectId)
    {
        var query = _context.Topics
            .AsNoTracking()
            .Where(t => t.Status == 1);

        if (!string.IsNullOrWhiteSpace(subjectId))
        {
            query = query.Where(t => t.SubjectId == subjectId);
        }

        var topics = await query
            .OrderBy(t => t.TopicName)
            .Select(t => new
            {
                topicId = t.TopicId,
                topicName = t.TopicName,
                subjectId = t.SubjectId,
                description = t.Description,
                questionCount = t.Questions.Count()
            })
            .ToListAsync();

        return Ok(topics);
    }
}
