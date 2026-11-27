using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UngDungOnThiAPI.DataAccess;
using UngDungOnThiAPI.Models.Entities;
using UngDungOnThiAPI.Services;

namespace UngDungOnThiAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public sealed class AdminController : ControllerBase
{
    private const long MaximumMaterialSizeBytes = 25 * 1024 * 1024;
    private const long MaximumAvatarSizeBytes = 5 * 1024 * 1024;
    private static readonly HashSet<string> AllowedMaterialExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".doc", ".docx", ".ppt", ".pptx", ".xls", ".xlsx",
            ".txt", ".png", ".jpg", ".jpeg"
        };

    private readonly StudyAppContext _context;
    private readonly IWebHostEnvironment _environment;
    private readonly NotificationPushService _notificationPushService;

    public AdminController(
        StudyAppContext context,
        IWebHostEnvironment environment,
        NotificationPushService notificationPushService)
    {
        _context = context;
        _environment = environment;
        _notificationPushService = notificationPushService;
    }

    [HttpGet("subjects")]
    public async Task<IActionResult> GetSubjects()
    {
        var subjects = await _context.Subjects
            .OrderBy(subject => subject.SubjectName)
            .Select(subject => new
            {
                subject.SubjectId,
                subject.SubjectName,
                subject.Description,
                subject.Status
            })
            .ToListAsync();
        return Ok(subjects);
    }

    [HttpGet("schools")]
    public async Task<IActionResult> GetSchools()
    {
        var schools = await _context.Schools
            .OrderBy(s => s.SchoolName)
            .Select(s => new
            {
                s.SchoolId,
                s.SchoolName,
                s.Address,
                s.Email,
                s.PhoneNumber,
                s.Status,
                AccountCount = s.Accounts.Count,
                TeacherCount = s.Accounts.Count(a =>
                    a.Role.RoleName == "TEACHER" ||
                    a.Role.RoleName == "HEAD_OF_SUBJECT"),
                StudentCount = s.Accounts.Count(a => a.Role.RoleName == "STUDENT")
            })
            .ToListAsync();

        return Ok(schools);
    }

    [HttpGet("schools/next-id")]
    public async Task<IActionResult> GetNextSchoolId()
    {
        return Ok(new { SchoolId = await NextSchoolIdAsync() });
    }

    [HttpGet("schools/{id}/accounts")]
    public async Task<IActionResult> GetSchoolAccounts(string id)
    {
        var accounts = await _context.Accounts
            .Where(account => account.SchoolId == id)
            .OrderBy(account => account.FullName)
            .Select(account => new
            {
                account.AccountId,
                account.FullName,
                account.Email,
                account.Status,
                RoleName = account.Role.RoleName,
                SubjectName = account.Subject == null
                    ? null
                    : account.Subject.SubjectName
            })
            .ToListAsync();

        return Ok(accounts);
    }

    [HttpPost("schools")]
    public async Task<IActionResult> CreateSchool(SchoolInput input)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }
        if (!System.Text.RegularExpressions.Regex.IsMatch(
                input.Email.Trim(),
                @"^[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+(?:\.[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+)*@(?:[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?\.)+[A-Za-z]{2,63}$"))
        {
            ModelState.AddModelError(nameof(input.Email), "Email chưa đúng định dạng.");
        }
        if (!System.Text.RegularExpressions.Regex.IsMatch(
                input.PhoneNumber?.Trim() ?? "",
                @"^[0-9]{10}$"))
        {
            ModelState.AddModelError(
                nameof(input.PhoneNumber),
                "Số điện thoại phải gồm đúng 10 chữ số.");
        }
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var duplicate = await ValidateSchoolDuplicate(input);
        if (duplicate is not null)
        {
            return Conflict(new { message = duplicate });
        }

        var school = new School
        {
            SchoolId = await NextSchoolIdAsync(),
            SchoolName = input.SchoolName.Trim(),
            Address = input.Address.Trim(),
            Email = input.Email.Trim(),
            PhoneNumber = input.PhoneNumber?.Trim(),
            Status = input.Status
        };
        _context.Schools.Add(school);
        AddLog("Tạo trường học", "SCHOOL");
        await _context.SaveChangesAsync();
        return CreatedAtAction(nameof(GetSchools), new { id = school.SchoolId }, school);
    }

    [HttpPut("schools/{id}")]
    public async Task<IActionResult> UpdateSchool(string id, SchoolInput input)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var school = await _context.Schools.FindAsync(id);
        if (school is null)
        {
            return NotFound();
        }
        var duplicate = await ValidateSchoolDuplicate(input, id);
        if (duplicate is not null)
        {
            return Conflict(new { message = duplicate });
        }

        school.SchoolName = input.SchoolName.Trim();
        school.Address = input.Address.Trim();
        school.Email = input.Email.Trim();
        school.PhoneNumber = input.PhoneNumber?.Trim();
        school.Status = input.Status;
        AddLog("Cập nhật trường học", "SCHOOL");
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("schools/{id}")]
    public async Task<IActionResult> DeactivateSchool(string id)
    {
        var school = await _context.Schools.FindAsync(id);
        if (school is null)
        {
            return NotFound();
        }

        school.Status = 0;
        AddLog("Khóa trường học", "SCHOOL");
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("schools/{id}/permanent")]
    public async Task<IActionResult> DeleteSchool(string id)
    {
        var school = await _context.Schools.FindAsync(id);
        if (school is null)
        {
            return NotFound();
        }
        if (await _context.Accounts.AnyAsync(account => account.SchoolId == id))
        {
            return Conflict(new { message = "Không thể xóa trường còn tài khoản." });
        }
        if (await _context.Exams.AnyAsync(exam => exam.SchoolId == id)
            || await _context.Questions.AnyAsync(question => question.SchoolId == id)
            || await _context.StudyMaterials.AnyAsync(material => material.SchoolId == id)
            || await _context.Notifications.AnyAsync(notification => notification.SchoolId == id))
        {
            return Conflict(new { message = "Không thể xóa trường còn dữ liệu liên quan." });
        }

        _context.Schools.Remove(school);
        AddLog("Xóa trường học", "SCHOOL");
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("topics")]
    public async Task<IActionResult> GetTopics([FromQuery] string? subjectId)
    {
        var topics = _context.Topics
            .Include(t => t.Subject)
            .AsQueryable();
        if (!string.IsNullOrWhiteSpace(subjectId))
        {
            topics = topics.Where(t => t.SubjectId == subjectId);
        }

        return Ok(await topics
            .OrderBy(t => t.TopicName)
            .Select(t => new
            {
                t.TopicId,
                t.TopicName,
                t.SubjectId,
                SubjectName = t.Subject.SubjectName,
                t.Description,
                t.Status,
                QuestionCount = t.Questions.Count
            })
            .ToListAsync());
    }

    [HttpPost("topics")]
    public async Task<IActionResult> CreateTopic(TopicInput input)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        if (!await _context.Subjects.AnyAsync(s => s.SubjectId == input.SubjectId))
        {
            return BadRequest(new { message = "Môn học không tồn tại." });
        }

        var topic = new Topic
        {
            TopicId = NewId("TOP"),
            TopicName = input.TopicName.Trim(),
            SubjectId = input.SubjectId,
            Description = input.Description?.Trim(),
            Status = input.Status
        };
        _context.Topics.Add(topic);
        AddLog("Tạo chuyên đề", "TOPIC");
        await _context.SaveChangesAsync();
        return Ok(new { topic.TopicId });
    }

    [HttpPut("topics/{id}")]
    public async Task<IActionResult> UpdateTopic(string id, TopicInput input)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var topic = await _context.Topics.FindAsync(id);
        if (topic is null)
        {
            return NotFound();
        }
        if (!await _context.Subjects.AnyAsync(s => s.SubjectId == input.SubjectId))
        {
            return BadRequest(new { message = "Môn học không tồn tại." });
        }

        topic.TopicName = input.TopicName.Trim();
        topic.SubjectId = input.SubjectId;
        topic.Description = input.Description?.Trim();
        topic.Status = input.Status;
        AddLog("Cập nhật chuyên đề", "TOPIC");
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("topics/{id}")]
    public async Task<IActionResult> DeactivateTopic(string id)
    {
        var topic = await _context.Topics.FindAsync(id);
        if (topic is null)
        {
            return NotFound();
        }

        topic.Status = 0;
        AddLog("Tạm ngưng chuyên đề", "TOPIC");
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("topics/{id}/permanent")]
    public async Task<IActionResult> DeleteTopic(string id)
    {
        var topic = await _context.Topics.FindAsync(id);
        if (topic is null)
        {
            return NotFound();
        }
        if (await _context.Questions.AnyAsync(question => question.TopicId == id))
        {
            return Conflict(new
            {
                message = "Không thể xóa chuyên đề còn câu hỏi. Hãy chuyển câu hỏi trước."
            });
        }
        if (await _context.StudyPlanDetails.AnyAsync(detail => detail.TopicId == id))
        {
            return Conflict(new
            {
                message = "Không thể xóa chuyên đề đang được dùng trong lộ trình học."
            });
        }

        _context.Topics.Remove(topic);
        AddLog("Xóa chuyên đề", "TOPIC");
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("questions")]
    public async Task<IActionResult> GetQuestions(
        [FromQuery] string? subjectId,
        [FromQuery] string? topicId,
        [FromQuery] string? difficulty,
        [FromQuery] string? search)
    {
        var questions = _context.Questions
            .Include(q => q.Topic)
            .ThenInclude(t => t!.Subject)
            .Include(q => q.Answers)
            .AsQueryable();
        if (!string.IsNullOrWhiteSpace(subjectId))
        {
            questions = questions.Where(q => q.Topic != null && q.Topic.SubjectId == subjectId);
        }
        if (!string.IsNullOrWhiteSpace(topicId))
        {
            questions = questions.Where(q => q.TopicId == topicId);
        }
        if (!string.IsNullOrWhiteSpace(difficulty))
        {
            questions = questions.Where(q => q.Difficulty == difficulty);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            questions = questions.Where(q => q.QuestionContent.Contains(search));
        }

        return Ok(await questions
            .OrderByDescending(q => q.QuestionId)
            .Select(q => new
            {
                q.QuestionId,
                q.QuestionContent,
                q.QuestionType,
                q.Difficulty,
                q.ScopeType,
                q.Explanation,
                q.TopicId,
                TopicName = q.Topic == null ? null : q.Topic.TopicName,
                SubjectId = q.Topic == null ? null : q.Topic.SubjectId,
                SubjectName = q.Topic == null ? null : q.Topic.Subject.SubjectName,
                q.ImageSource,
                Answers = q.Answers.Select(answer => new
                {
                    answer.AnswerId,
                    answer.AnswerContent,
                    answer.AnswerLetter,
                    answer.IsCorrect
                })
            })
            .ToListAsync());
    }

    [HttpPost("questions")]
    public async Task<IActionResult> CreateQuestion(QuestionInput input)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }
        var validation = await ValidateQuestionInput(input);
        if (validation is not null)
        {
            return BadRequest(new { message = validation });
        }

        var question = new Question
        {
            QuestionId = NewId("QUE"),
            QuestionContent = input.QuestionContent.Trim(),
            QuestionType = ResolveQuestionType(input.QuestionType, input.Answers),
            Difficulty = input.Difficulty,
            ScopeType = string.IsNullOrWhiteSpace(input.ScopeType) ? "SYSTEM" : input.ScopeType.Trim(),
            Explanation = input.Explanation?.Trim(),
            TopicId = input.TopicId,
            ImageSource = input.ImageSource?.Trim(),
            AccountId = CurrentAccountId(),
            Answers = CreateAnswers(input.Answers)
        };
        _context.Questions.Add(question);
        AddLog("Tạo câu hỏi", "QUESTION");
        await _context.SaveChangesAsync();
        return Ok(new { question.QuestionId });
    }

    [HttpPut("questions/{id}")]
    public async Task<IActionResult> UpdateQuestion(string id, QuestionInput input)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }
        var validation = await ValidateQuestionInput(input, id);
        if (validation is not null)
        {
            return BadRequest(new { message = validation });
        }

        var question = await _context.Questions
            .Include(q => q.Answers)
            .FirstOrDefaultAsync(q => q.QuestionId == id);
        if (question is null)
        {
            return NotFound();
        }
        if (await _context.StudentAnswers.AnyAsync(a => a.QuestionId == id))
        {
            return Conflict(new { message = "Câu hỏi đã có lượt trả lời; không thể thay đổi đáp án." });
        }

        question.QuestionContent = input.QuestionContent.Trim();
        question.QuestionType =
            ResolveQuestionType(input.QuestionType, input.Answers) ?? question.QuestionType;
        question.Difficulty = input.Difficulty;
        question.ScopeType = string.IsNullOrWhiteSpace(input.ScopeType) ? "SYSTEM" : input.ScopeType.Trim();
        question.Explanation = input.Explanation?.Trim();
        question.TopicId = input.TopicId;
        question.ImageSource = input.ImageSource?.Trim();
        _context.Answers.RemoveRange(question.Answers);
        question.Answers = CreateAnswers(input.Answers);
        AddLog("Cập nhật câu hỏi", "QUESTION");
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("questions/{id}")]
    public async Task<IActionResult> DeleteQuestion(string id)
    {
        var question = await _context.Questions
            .Include(q => q.Answers)
            .FirstOrDefaultAsync(q => q.QuestionId == id);
        if (question is null)
        {
            return NotFound();
        }
        if (await _context.ExamQuestions.AnyAsync(e => e.QuestionId == id)
            || await _context.StudentAnswers.AnyAsync(a => a.QuestionId == id))
        {
            return Conflict(new { message = "Câu hỏi đã được dùng trong đề thi hoặc lượt làm bài, không thể xóa." });
        }

        _context.Answers.RemoveRange(question.Answers);
        _context.Questions.Remove(question);
        AddLog("Xóa câu hỏi", "QUESTION");
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("materials")]
    public async Task<IActionResult> GetMaterials([FromQuery] string? search)
    {
        var materials = _context.StudyMaterials
            .Include(m => m.School)
            .AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            materials = materials.Where(m =>
                (m.MaterialName ?? "").Contains(search)
                || (m.Description ?? "").Contains(search));
        }

        return Ok(await materials
            .OrderByDescending(m => m.UpdatedDate)
            .Select(m => new
            {
                m.MaterialId,
                m.MaterialName,
                m.Description,
                m.FilePath,
                m.UpdatedDate,
                m.SchoolId,
                SchoolName = m.School == null ? null : m.School.SchoolName,
                m.ScopeType
            })
            .ToListAsync());
    }

    [HttpPost("materials/upload")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaximumMaterialSizeBytes + 128 * 1024)]
    public async Task<IActionResult> UploadMaterialFile(IFormFile? file)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { message = "Vui lòng chọn tệp tài liệu." });
        }
        if (file.Length > MaximumMaterialSizeBytes)
        {
            return BadRequest(new { message = "Tệp không được vượt quá 25 MB." });
        }

        var extension = Path.GetExtension(file.FileName);
        if (!AllowedMaterialExtensions.Contains(extension))
        {
            return BadRequest(new { message = "Định dạng tệp chưa được hỗ trợ." });
        }

        var baseName = string.Concat(
            Path.GetFileNameWithoutExtension(file.FileName)
                .Where(character =>
                    char.IsAsciiLetterOrDigit(character)
                    || character is '-' or '_'));
        if (baseName.Length > 60)
        {
            baseName = baseName[..60];
        }
        if (baseName.Length == 0)
        {
            baseName = "material";
        }
        var fileName = $"{Guid.NewGuid():N}_{baseName}{extension.ToLowerInvariant()}";
        var uploadDirectory = Path.Combine(
            _environment.ContentRootPath,
            "wwwroot",
            "uploads",
            "materials");
        Directory.CreateDirectory(uploadDirectory);

        var destination = Path.Combine(uploadDirectory, fileName);
        await using (var stream = new FileStream(
            destination,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: true))
        {
            await file.CopyToAsync(stream);
        }

        return Ok(new { FilePath = $"/uploads/materials/{fileName}" });
    }

    [HttpPost("profile/avatar")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaximumAvatarSizeBytes + 128 * 1024)]
    public async Task<IActionResult> UploadProfileAvatar(IFormFile? file)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { message = "Vui lòng chọn ảnh đại diện." });
        }
        if (file.Length > MaximumAvatarSizeBytes)
        {
            return BadRequest(new { message = "Ảnh đại diện không được vượt quá 5 MB." });
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        await using var memoryStream = new MemoryStream();
        await file.CopyToAsync(memoryStream, HttpContext.RequestAborted);
        var imageBytes = memoryStream.ToArray();
        if (!HasSupportedAvatarSignature(extension, imageBytes))
        {
            return BadRequest(
                new { message = "Chỉ hỗ trợ ảnh JPEG, PNG hoặc WebP hợp lệ." });
        }

        var account = await _context.Accounts
            .FirstOrDefaultAsync(
                item => item.AccountId == CurrentAccountId(),
                HttpContext.RequestAborted);
        if (account is null)
        {
            return NotFound();
        }

        var fileName = $"{Guid.NewGuid():N}{extension}";
        var uploadDirectory = Path.Combine(
            _environment.ContentRootPath,
            "wwwroot",
            "uploads",
            "avatars");
        Directory.CreateDirectory(uploadDirectory);
        var destination = Path.Combine(uploadDirectory, fileName);
        await System.IO.File.WriteAllBytesAsync(
            destination,
            imageBytes,
            HttpContext.RequestAborted);

        account.Avatar = $"/uploads/avatars/{fileName}";
        try
        {
            await _context.SaveChangesAsync(HttpContext.RequestAborted);
        }
        catch
        {
            System.IO.File.Delete(destination);
            throw;
        }

        return Ok(new { account.Avatar });
    }

    private static bool HasSupportedAvatarSignature(
        string extension,
        byte[] imageBytes)
    {
        return extension switch
        {
            ".jpg" or ".jpeg" => imageBytes.Length >= 3
                && imageBytes[0] == 0xFF
                && imageBytes[1] == 0xD8
                && imageBytes[2] == 0xFF,
            ".png" => imageBytes.Length >= 8
                && imageBytes.AsSpan(0, 8).SequenceEqual(
                    new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
            ".webp" => imageBytes.Length >= 12
                && imageBytes[0] == (byte)'R'
                && imageBytes[1] == (byte)'I'
                && imageBytes[2] == (byte)'F'
                && imageBytes[3] == (byte)'F'
                && imageBytes[8] == (byte)'W'
                && imageBytes[9] == (byte)'E'
                && imageBytes[10] == (byte)'B'
                && imageBytes[11] == (byte)'P',
            _ => false
        };
    }

    [HttpPost("materials")]
    public async Task<IActionResult> CreateMaterial(MaterialInput input)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }
        var validation = await ValidateMaterialInput(input);
        if (validation is not null)
        {
            return BadRequest(new { message = validation });
        }

        var material = new StudyMaterial
        {
            MaterialId = NewId("MAT"),
            AccountId = CurrentAccountId(),
            MaterialName = input.MaterialName.Trim(),
            Description = input.Description?.Trim(),
            FilePath = input.FilePath?.Trim(),
            UpdatedDate = DateTime.UtcNow,
            SchoolId = input.SchoolId,
            ScopeType = string.IsNullOrWhiteSpace(input.ScopeType) ? "SYSTEM" : input.ScopeType.Trim()
        };
        _context.StudyMaterials.Add(material);
        AddLog("Thêm tài liệu", "STUDY_MATERIAL");
        await _context.SaveChangesAsync();
        return Ok(new { material.MaterialId });
    }

    [HttpPut("materials/{id}")]
    public async Task<IActionResult> UpdateMaterial(string id, MaterialInput input)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }
        var validation = await ValidateMaterialInput(input);
        if (validation is not null)
        {
            return BadRequest(new { message = validation });
        }

        var material = await _context.StudyMaterials.FindAsync(id);
        if (material is null)
        {
            return NotFound();
        }
        material.MaterialName = input.MaterialName.Trim();
        material.Description = input.Description?.Trim();
        material.FilePath = input.FilePath?.Trim();
        material.UpdatedDate = DateTime.UtcNow;
        material.SchoolId = input.SchoolId;
        material.ScopeType = string.IsNullOrWhiteSpace(input.ScopeType) ? "SYSTEM" : input.ScopeType.Trim();
        AddLog("Cập nhật tài liệu", "STUDY_MATERIAL");
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("materials/{id}")]
    public async Task<IActionResult> DeleteMaterial(string id)
    {
        var material = await _context.StudyMaterials.FindAsync(id);
        if (material is null)
        {
            return NotFound();
        }
        _context.StudyMaterials.Remove(material);
        AddLog("Xóa tài liệu", "STUDY_MATERIAL");
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("notifications")]
    public async Task<IActionResult> GetNotifications()
    {
        var notifications = await _context.Notifications
            .Include(n => n.CreatedByNavigation)
            .Include(n => n.UserNotifications)
            .OrderByDescending(n => n.CreatedDate)
            .Select(n => new
            {
                n.NotificationId,
                n.Title,
                n.Content,
                n.NotificationType,
                n.CreatedDate,
                n.SentDate,
                IsScheduled = !n.IsSent && n.SentDate != null,
                IsDraft = !n.IsSent && n.SentDate == null,
                CreatedBy = n.CreatedByNavigation.FullName,
                n.SchoolId,
                n.AudienceRoleNames,
                RecipientCount = n.IsSent
                    ? n.UserNotifications.Count
                    : n.RecipientCount
            })
            .ToListAsync();
        var notificationIds = notifications
            .Select(notification => notification.NotificationId)
            .ToList();
        var roleStatistics = await _context.UserNotifications
            .Where(userNotification => notificationIds.Contains(userNotification.NotificationId))
            .GroupBy(userNotification => new
            {
                userNotification.NotificationId,
                RoleName = userNotification.Account.Role.RoleName
            })
            .Select(group => new
            {
                group.Key.NotificationId,
                group.Key.RoleName,
                RecipientCount = group.Count(),
                ReadCount = group.Count(userNotification => userNotification.IsRead == 1)
            })
            .ToListAsync();

        return Ok(notifications.Select(notification =>
        {
            var perRole = new[] { "STUDENT", "TEACHER", "HEAD_OF_SUBJECT", "ADMIN" }
                .Select(roleName =>
                {
                    var statistics = roleStatistics.FirstOrDefault(item =>
                        item.NotificationId == notification.NotificationId
                        && item.RoleName == roleName);
                    var recipientCount = statistics?.RecipientCount ?? 0;
                    var readCount = statistics?.ReadCount ?? 0;
                    return new
                    {
                        RoleName = roleName,
                        RecipientCount = recipientCount,
                        ReadCount = readCount,
                        ReadRate = recipientCount == 0
                            ? 0d
                            : (double)readCount / recipientCount
                    };
                })
                .ToList();
            return new
            {
                notification.NotificationId,
                notification.Title,
                notification.Content,
                notification.NotificationType,
                CreatedDate = DateTime.SpecifyKind(
                    notification.CreatedDate,
                    DateTimeKind.Utc),
                SentDate = notification.SentDate.HasValue
                    ? DateTime.SpecifyKind(
                        notification.SentDate.Value,
                        DateTimeKind.Utc)
                    : (DateTime?)null,
                notification.IsScheduled,
                notification.IsDraft,
                notification.CreatedBy,
                SchoolIds = notification.SchoolId?.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                RoleNames = notification.AudienceRoleNames?.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                notification.RecipientCount,
                ReadCount = perRole.Sum(role => role.ReadCount),
                RoleReadRates = perRole
            };
        }));
    }

    [HttpPost("notifications")]
    public Task<IActionResult> CreateNotification(NotificationInput input) =>
        SaveNotification(input);

    [HttpPost("notifications/drafts")]
    public Task<IActionResult> CreateNotificationDraft(NotificationInput input) =>
        SaveNotification(input, saveAsDraft: true);

    [HttpPut("notifications/{notificationId}")]
    public async Task<IActionResult> UpdateNotification(
        string notificationId,
        NotificationInput input)
    {
        var notification = await _context.Notifications
            .FirstOrDefaultAsync(item => item.NotificationId == notificationId);
        if (notification is null)
        {
            return NotFound();
        }
        var recipientIds = new List<string>();
        if (notification.IsSent)
        {
            return Conflict(new { message = "Thông báo đã gửi không thể chỉnh sửa." });
        }

        return await SaveNotification(input, notification, input.IsDraft);
    }

    [HttpDelete("notifications/{notificationId}")]
    public async Task<IActionResult> DeleteUnsentNotification(string notificationId)
    {
        var notification = await _context.Notifications
            .Include(item => item.UserNotifications)
            .FirstOrDefaultAsync(item => item.NotificationId == notificationId);
        if (notification is null)
        {
            return NotFound();
        }
        if (notification.IsSent)
        {
            return Conflict(new { message = "Thông báo đã gửi không thể xóa." });
        }

        _context.UserNotifications.RemoveRange(notification.UserNotifications);
        _context.Notifications.Remove(notification);
        AddLog("Xóa thông báo chưa gửi", "NOTIFICATION");
        await _context.SaveChangesAsync();
        return NoContent();
    }

    private async Task<IActionResult> SaveNotification(
        NotificationInput input,
        Notification? existing = null,
        bool saveAsDraft = false)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }
        var schoolIds = input.SchoolIds?
            .Where(schoolId => !string.IsNullOrWhiteSpace(schoolId))
            .Select(schoolId => schoolId.Trim())
            .Distinct()
            .ToList();
        if (schoolIds is { Count: 0 })
        {
            return BadRequest(new { message = "Vui lòng chọn ít nhất một trường hoặc chọn tất cả trường." });
        }
        if (schoolIds is { Count: > 0 })
        {
            var activeSchoolIds = await _context.Schools
                .Where(school => schoolIds.Contains(school.SchoolId) && school.Status == 1)
                .Select(school => school.SchoolId)
                .ToListAsync();
            if (activeSchoolIds.Count != schoolIds.Count)
            {
                return BadRequest(new { message = "Một hoặc nhiều trường nhận thông báo không tồn tại hoặc đã ngừng hoạt động." });
            }
        }
        else if (input.SchoolId is not null
            && !await _context.Schools.AnyAsync(
                school => school.SchoolId == input.SchoolId && school.Status == 1))
        {
            return BadRequest(new { message = "Trường nhận thông báo không tồn tại hoặc đã ngừng hoạt động." });
        }

        var roleNames = input.RoleNames?
            .Where(roleName => !string.IsNullOrWhiteSpace(roleName))
            .Select(roleName => roleName.Trim().ToUpperInvariant())
            .Distinct()
            .ToList();
        if (roleNames is { Count: 0 })
        {
            roleNames = null;
        }
        if (roleNames is not null)
        {
            var existingRoleNames = await _context.Roles
                .Where(role => roleNames.Contains(role.RoleName))
                .Select(role => role.RoleName)
                .ToListAsync();
            if (existingRoleNames.Count != roleNames.Count)
            {
                return BadRequest(new { message = "Đối tượng nhận không hợp lệ." });
            }
        }

        var isDraft = saveAsDraft || input.IsDraft;
        var now = DateTime.UtcNow;
        var scheduledAt = isDraft ? null : input.ScheduledAt?.ToUniversalTime();
        if (scheduledAt.HasValue && scheduledAt.Value <= now)
        {
            return BadRequest(new { message = "Thời gian gửi phải ở trong tương lai." });
        }

        var recipients = _context.Accounts.Where(account => account.Status == 1);
        if (schoolIds is { Count: > 0 })
        {
            recipients = recipients.Where(
                account => account.SchoolId != null && schoolIds.Contains(account.SchoolId));
        }
        else if (!string.IsNullOrWhiteSpace(input.SchoolId))
        {
            recipients = recipients.Where(account => account.SchoolId == input.SchoolId);
        }
        if (roleNames is { Count: > 0 })
        {
            recipients = recipients.Where(
                account => roleNames.Contains(account.Role.RoleName));
        }

        var recipientCount = isDraft ? 0 : await recipients.CountAsync();
        var notification = existing ?? new Notification
        {
            NotificationId = NewId("NOT"),
            CreatedDate = now,
            CreatedBy = CurrentAccountId()
        };
        notification.Title = input.Title.Trim();
        notification.Content = input.Content.Trim();
        notification.NotificationType = string.IsNullOrWhiteSpace(input.NotificationType)
            ? "OTHER"
            : input.NotificationType.Trim();
        notification.SentDate = isDraft ? null : scheduledAt ?? now;
        notification.IsSent = !isDraft && !scheduledAt.HasValue;
        notification.RecipientCount = recipientCount;
        notification.AudienceRoleNames =
            roleNames is null ? null : string.Join(",", roleNames);
        notification.SchoolId = schoolIds is { Count: > 0 }
            ? string.Join(",", schoolIds)
            : input.SchoolId;
        var recipientIds = new List<string>();

        if (existing is null)
        {
            _context.Notifications.Add(notification);
        }

        if (notification.IsSent)
        {
            if (existing is not null)
            {
                var previousRecipients = await _context.UserNotifications
                    .Where(item => item.NotificationId == notification.NotificationId)
                    .ToListAsync();
                _context.UserNotifications.RemoveRange(previousRecipients);
            }

            recipientIds = await recipients
                .Select(recipient => recipient.AccountId)
                .ToListAsync();
            foreach (var recipientId in recipientIds)
            {
                notification.UserNotifications.Add(new UserNotification
                {
                    NotificationId = notification.NotificationId,
                    AccountId = recipientId,
                    IsRead = 0,
                    ReceivedDate = now
                });
            }
        }

        AddLog(
            isDraft ? "Lưu nháp thông báo" : notification.IsSent ? "Gửi thông báo" : "Lên lịch thông báo",
            "NOTIFICATION");
        await _context.SaveChangesAsync();
        if (notification.IsSent)
        {
            await _notificationPushService.SendToAccountsAsync(
                recipientIds,
                notification.NotificationId,
                notification.Title,
                notification.Content);
        }

        return Ok(new
        {
            notification.NotificationId,
            RecipientCount = notification.RecipientCount,
            IsScheduled = !notification.IsSent && notification.SentDate != null,
            IsDraft = !notification.IsSent && notification.SentDate == null,
            notification.SentDate
        });
    }

    [HttpGet("profile")]
    public async Task<IActionResult> GetProfile()
    {
        var account = await _context.Accounts
            .Include(a => a.Role)
            .Include(a => a.School)
            .Include(a => a.Subject)
            .FirstOrDefaultAsync(a => a.AccountId == CurrentAccountId());
        if (account is null)
        {
            return NotFound();
        }

        return Ok(ProfileView(account));
    }

    [HttpPut("profile")]
    public async Task<IActionResult> UpdateProfile(ProfileInput input)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }
        var account = await _context.Accounts
            .Include(a => a.Role)
            .Include(a => a.School)
            .Include(a => a.Subject)
            .FirstOrDefaultAsync(a => a.AccountId == CurrentAccountId());
        if (account is null)
        {
            return NotFound();
        }

        account.FullName = input.FullName.Trim();
        account.Email = input.Email.Trim();
        account.Avatar = input.Avatar?.Trim();
        AddLog("Cập nhật hồ sơ cá nhân", "ACCOUNT");
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Conflict(new { message = "Email này đã được tài khoản khác sử dụng." });
        }
        return Ok(ProfileView(account));
    }

    [HttpPost("profile/password")]
    public async Task<IActionResult> ChangePassword(PasswordInput input)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }
        var account = await _context.Accounts.FirstOrDefaultAsync(a => a.AccountId == CurrentAccountId());
        if (account is null)
        {
            return NotFound();
        }
        if (string.IsNullOrWhiteSpace(account.Password)
            || !BCrypt.Net.BCrypt.Verify(input.CurrentPassword, account.Password))
        {
            return BadRequest(new { message = "Mật khẩu hiện tại không chính xác." });
        }
        if (BCrypt.Net.BCrypt.Verify(input.NewPassword, account.Password))
        {
            return BadRequest(new { message = "Mật khẩu mới phải khác mật khẩu hiện tại." });
        }
        account.Password = BCrypt.Net.BCrypt.HashPassword(input.NewPassword);
        AddLog("Đổi mật khẩu", "ACCOUNT");
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("profile/activity")]
    public async Task<IActionResult> GetActivity()
    {
        var activity = await _context.AdminLogs
            .Where(log => log.AccountId == CurrentAccountId())
            .OrderByDescending(log => log.ActionTime)
            .Take(100)
            .Select(log => new { log.LogId, log.Action, log.AffectedTable, log.ActionTime })
            .ToListAsync();
        return Ok(activity);
    }

    private static object ProfileView(Account account) => new
    {
        account.AccountId,
        account.FullName,
        account.Email,
        account.Avatar,
        account.RoleId,
        RoleName = account.Role.RoleName,
        account.SchoolId,
        SchoolName = account.School == null ? null : account.School.SchoolName,
        account.SubjectId,
        SubjectName = account.Subject == null ? null : account.Subject.SubjectName,
        account.AppointmentDate,
        account.Status,
        account.CreatedDate
    };

    private async Task<string?> ValidateSchoolDuplicate(
        SchoolInput input,
        string? excludedSchoolId = null)
    {
        var schools = _context.Schools.AsQueryable();
        if (excludedSchoolId is not null)
        {
            schools = schools.Where(school => school.SchoolId != excludedSchoolId);
        }

        var existingSchools = await schools
            .Select(school => new { school.SchoolName, school.Email })
            .ToListAsync();
        var normalizedName = NormalizeDuplicateText(input.SchoolName);
        if (existingSchools.Any(school =>
                string.Equals(
                    NormalizeDuplicateText(school.SchoolName),
                    normalizedName,
                    StringComparison.OrdinalIgnoreCase)))
        {
            return "Tên trường này đã tồn tại.";
        }

        var normalizedEmail = input.Email.Trim();
        if (existingSchools.Any(school =>
                string.Equals(
                    school.Email.Trim(),
                    normalizedEmail,
                    StringComparison.OrdinalIgnoreCase)))
        {
            return "Email trường này đã được sử dụng.";
        }

        return null;
    }

    private async Task<string?> ValidateQuestionInput(
        QuestionInput input,
        string? excludedQuestionId = null)
    {
        if (!string.IsNullOrWhiteSpace(input.TopicId)
            && !await _context.Topics.AnyAsync(topic => topic.TopicId == input.TopicId))
        {
            return "Chuyên đề không tồn tại.";
        }
        var nonEmptyAnswers = input.Answers?
            .Where(answer => !string.IsNullOrWhiteSpace(answer.AnswerContent))
            .ToList();
        var questionType = input.QuestionType?.Trim().ToUpperInvariant();
        if (questionType == "TRUE_FALSE")
        {
            if (nonEmptyAnswers is not { Count: 4 })
            {
                return "Câu hỏi đúng/sai phải có đủ bốn ý.";
            }
        }
        else if (questionType == "SHORT_ANSWER")
        {
            if (nonEmptyAnswers is not { Count: 1 } || !nonEmptyAnswers[0].IsCorrect)
            {
                return "Câu hỏi trả lời ngắn cần có một đáp án.";
            }
        }
        else if (questionType is "LITERATURE_READING" or "LITERATURE_WRITING")
        {
            if (nonEmptyAnswers is { Count: > 0 })
            {
                return "Câu hỏi Ngữ văn dạng đọc hiểu hoặc viết không nhận phương án trắc nghiệm.";
            }
        }
        else if (questionType is not (null or "MULTIPLE_CHOICE"))
        {
            return "Dạng câu hỏi không được hỗ trợ.";
        }
        else if (questionType == "MULTIPLE_CHOICE"
            && nonEmptyAnswers is not { Count: >= 2 })
        {
            return "Câu hỏi nhiều lựa chọn phải có ít nhất hai phương án.";
        }
        else if (nonEmptyAnswers is { Count: > 0 }
            && nonEmptyAnswers.Count(answer => answer.IsCorrect) != 1)
        {
            return "Câu hỏi phải có đúng một đáp án đúng.";
        }

        var questions = _context.Questions
            .Where(question => question.TopicId == input.TopicId);
        if (excludedQuestionId is not null)
        {
            questions = questions.Where(question => question.QuestionId != excludedQuestionId);
        }
        var existingContents = await questions
            .Select(question => question.QuestionContent)
            .ToListAsync();
        var normalizedContent = NormalizeDuplicateText(input.QuestionContent);
        if (existingContents.Any(content =>
                string.Equals(
                    NormalizeDuplicateText(content),
                    normalizedContent,
                    StringComparison.OrdinalIgnoreCase)))
        {
            return "Câu hỏi có nội dung trùng với câu hỏi đã có trong chuyên đề.";
        }

        return null;
    }

    private static string NormalizeDuplicateText(string value) =>
        string.Join(" ", value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string? ResolveQuestionType(
        string? requestedType,
        List<AnswerInput>? answers)
    {
        if (!string.IsNullOrWhiteSpace(requestedType))
        {
            return requestedType.Trim().ToUpperInvariant();
        }

        var nonEmptyAnswers = answers?
            .Where(answer => !string.IsNullOrWhiteSpace(answer.AnswerContent))
            .ToList() ?? [];
        var correctCount = nonEmptyAnswers.Count(answer => answer.IsCorrect);
        if (nonEmptyAnswers.Count == 1)
        {
            return "SHORT_ANSWER";
        }
        if (nonEmptyAnswers.Count == 4 && correctCount != 1)
        {
            return "TRUE_FALSE";
        }
        if (nonEmptyAnswers.Count is 2 or 3 && correctCount == 1)
        {
            return "MULTIPLE_CHOICE";
        }
        return null;
    }

    private static List<Answer> CreateAnswers(List<AnswerInput>? answers) =>
        (answers ?? [])
            .Where(answer => !string.IsNullOrWhiteSpace(answer.AnswerContent))
            .Select((answer, index) => new Answer
            {
                AnswerId = NewId("ANS"),
                AnswerContent = answer.AnswerContent.Trim(),
                AnswerLetter = ((char)('A' + index)).ToString(),
                IsCorrect = answer.IsCorrect ? 1 : 0
            })
            .ToList();

    private async Task<string?> ValidateMaterialInput(MaterialInput input)
    {
        if (!string.IsNullOrWhiteSpace(input.SchoolId)
            && !await _context.Schools.AnyAsync(school => school.SchoolId == input.SchoolId))
        {
            return "Trường học không tồn tại.";
        }
        return null;
    }

    private string CurrentAccountId() =>
        User.FindFirstValue(JwtRegisteredClaimNames.Sub)
        ?? User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new UnauthorizedAccessException("Token không có mã tài khoản.");

    private void AddLog(string action, string table)
    {
        _context.AdminLogs.Add(new AdminLog
        {
            LogId = NewId("LOG"),
            AccountId = CurrentAccountId(),
            Action = action,
            AffectedTable = table,
            ActionTime = DateTime.UtcNow
        });
    }

    private async Task<string> NextSchoolIdAsync()
    {
        var existingSchoolIds = await _context.Schools
            .Select(school => school.SchoolId)
            .ToListAsync();
        var highestNumber = existingSchoolIds
            .Where(schoolId => schoolId.StartsWith("SC", StringComparison.OrdinalIgnoreCase))
            .Select(schoolId => int.TryParse(
                schoolId.AsSpan(2),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var number)
                    ? number
                    : 0)
            .DefaultIfEmpty(0)
            .Max();
        if (highestNumber == int.MaxValue)
        {
            throw new InvalidOperationException("Không thể tạo thêm mã trường.");
        }
        var nextNumber = highestNumber + 1;
        while (true)
        {
            var schoolId = $"SC{nextNumber:D2}";
            if (!existingSchoolIds.Contains(schoolId, StringComparer.OrdinalIgnoreCase))
            {
                return schoolId;
            }
            if (nextNumber == int.MaxValue)
            {
                throw new InvalidOperationException("Không thể tạo thêm mã trường.");
            }
            nextNumber++;
        }
    }

    private static string NewId(string prefix) => $"{prefix}_{Guid.NewGuid():N}";
}

public sealed class SchoolInput
{
    [System.ComponentModel.DataAnnotations.Required]
    public string SchoolName { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Required]
    public string Address { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.EmailAddress]
    public string Email { get; set; } = "";

    public string? PhoneNumber { get; set; }
    public int Status { get; set; } = 1;
}

public sealed class TopicInput
{
    [System.ComponentModel.DataAnnotations.Required]
    public string TopicName { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Required]
    public string SubjectId { get; set; } = "";

    public string? Description { get; set; }
    public int Status { get; set; } = 1;
}

public sealed class QuestionInput
{
    [System.ComponentModel.DataAnnotations.Required]
    public string QuestionContent { get; set; } = "";

    public string? QuestionType { get; set; }
    public string? Difficulty { get; set; }
    public string? ScopeType { get; set; }
    public string? Explanation { get; set; }
    public string? TopicId { get; set; }
    public string? ImageSource { get; set; }
    public List<AnswerInput>? Answers { get; set; }
}

public sealed class AnswerInput
{
    [System.ComponentModel.DataAnnotations.Required]
    public string AnswerContent { get; set; } = "";

    public bool IsCorrect { get; set; }
}

public sealed class MaterialInput
{
    [System.ComponentModel.DataAnnotations.Required]
    public string MaterialName { get; set; } = "";

    public string? Description { get; set; }
    public string? FilePath { get; set; }
    public string? SchoolId { get; set; }
    public string? ScopeType { get; set; }
}

public sealed class NotificationInput
{
    [System.ComponentModel.DataAnnotations.Required]
    public string Title { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Required]
    public string Content { get; set; } = "";

    public string? NotificationType { get; set; }
    public string? SchoolId { get; set; }
    public List<string>? SchoolIds { get; set; }
    public List<string>? RoleNames { get; set; }
    public DateTime? ScheduledAt { get; set; }
    public bool IsDraft { get; set; }
}

public sealed class ProfileInput
{
    [System.ComponentModel.DataAnnotations.Required]
    public string FullName { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.EmailAddress]
    public string Email { get; set; } = "";

    public string? Avatar { get; set; }
}

public sealed class PasswordInput
{
    [System.ComponentModel.DataAnnotations.Required]
    public string CurrentPassword { get; set; } = "";

    [System.ComponentModel.DataAnnotations.Required]
    [System.ComponentModel.DataAnnotations.MinLength(6)]
    public string NewPassword { get; set; } = "";
}
