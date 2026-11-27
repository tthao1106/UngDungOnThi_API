
using FirebaseAdmin.Auth;
using FirebaseAdmin.Messaging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Net.Mail;
using UngDungOnThiAPI.DataAccess;
using UngDungOnThiAPI.DTOs;
using UngDungOnThiAPI.Models.Entities;

namespace UngDungOnThiAPI.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/accounts")]
    [Authorize(Roles = "R04")]
    public class AccountController : ControllerBase
    {
        private readonly StudyAppContext _context;

        public AccountController(StudyAppContext context)
        {
            _context = context;
        }

        // LẤY DANH SÁCH TÀI KHOẢN
        // GET: api/admin/accounts
        [HttpGet]
        public async Task<IActionResult> GetAccounts(
            [FromQuery] string? roleId,
            [FromQuery] string? keyword,
            [FromQuery] bool? hasSchool,
            [FromQuery] int? status)
        {
            var query = _context.Accounts
                .AsNoTracking()
                .Include(a => a.Role)
                .Include(a => a.School)
                .Include(a => a.Subject)
                .AsQueryable();

            if (!string.IsNullOrEmpty(roleId))
                query = query.Where(a => a.RoleId == roleId);

            if (hasSchool.HasValue)
            {
                query = hasSchool.Value
                    ? query.Where(a => a.SchoolId != null)
                    : query.Where(a => a.SchoolId == null);
            }

            if (status.HasValue)
                query = query.Where(a => a.Status == status.Value);

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                string search = keyword.Trim();

                query = query.Where(a =>
                    a.FullName.Contains(search) ||
                    a.Email.Contains(search) ||
                    (a.SchoolId != null &&
                     a.School.SchoolName.Contains(search)));
            }

            var accounts = await query
                .OrderBy(a => a.FullName)
                .Select(a => new
                {
                    accountId = a.AccountId,
                    email = a.Email,
                    fullName = a.FullName,
                    avatar = a.Avatar,
                    roleId = a.RoleId,
                    roleName = a.Role.RoleName,
                    schoolId = a.SchoolId,
                    schoolName = a.SchoolId != null
                        ? a.School.SchoolName
                        : null,
                    subjectId = a.SubjectId,
                    subjectName = a.SubjectId != null
                        ? a.Subject.SubjectName
                        : null,
                    appointmentDate = a.AppointmentDate,
                    status = a.Status,
                    createdDate = a.CreatedDate
                })
                .ToListAsync();

            return Ok(accounts);
        }

        // LẤY DANH SÁCH TRƯỜNG
        // GET: api/admin/accounts/schools
      
        [HttpGet("schools")]
        public async Task<IActionResult> GetSchools()
        {
            var schools = await _context.Schools
                .AsNoTracking().Where(s=>s.Status==1)
                .OrderBy(s => s.SchoolName)
                .Select(s => new
                {
                    schoolId = s.SchoolId,
                    schoolName = s.SchoolName
                })
                .ToListAsync();

            return Ok(schools);
        }

        // LẤY DANH SÁCH MÔN HỌC
        // GET: api/admin/accounts/subjects

        [HttpGet("subjects")]
        public async Task<IActionResult> GetSubjects()
        {
            var subjects = await _context.Subjects
                .AsNoTracking()
                .OrderBy(s => s.SubjectName)
                .Select(s => new
                {
                    subjectId = s.SubjectId,
                    subjectName = s.SubjectName
                })
                .ToListAsync();

            return Ok(subjects);
        }

        // TẠO TÀI KHOẢN
        // POST: api/admin/accounts
        
        [HttpPost]
        public async Task<IActionResult> CreateAccount(
            [FromBody] CreateAccountRequest request)
        {
            if (request == null)
                return BadRequest(new
                {
                    message = "Dữ liệu không hợp lệ."
                });

            string fullName = request.FullName?.Trim() ?? "";
            string email = request.Email?.Trim().ToLowerInvariant() ?? "";
            string password = request.Password ?? "";
            string roleId = request.RoleId?.Trim() ?? "";

            string? schoolId = string.IsNullOrWhiteSpace(request.SchoolId)
                ? null
                : request.SchoolId.Trim();

            string? subjectId = string.IsNullOrWhiteSpace(request.SubjectId)
                ? null
                : request.SubjectId.Trim();

            if (string.IsNullOrWhiteSpace(fullName))
                return BadRequest(new
                {
                    message = "Vui lòng nhập họ và tên."
                });

            if (string.IsNullOrWhiteSpace(email))
                return BadRequest(new
                {
                    message = "Vui lòng nhập email."
                });

            try
            {
                _ = new MailAddress(email);
            }
            catch
            {
                return BadRequest(new
                {
                    message = "Email không hợp lệ."
                });
            }

            if (password.Length < 8)
                return BadRequest(new
                {
                    message = "Mật khẩu phải có ít nhất 8 ký tự."
                });

            if (roleId != "R01" &&
                roleId != "R02" &&
                roleId != "R03" &&
                roleId != "R04")
            {
                return BadRequest(new
                {
                    message = "Vai trò tài khoản không hợp lệ."
                });
            }

            // Kiểm tra thông tin trường
            if (roleId == "R01" ||
                roleId == "R02" ||
                roleId == "R03")
            {

                if (schoolId == null)
                    return BadRequest(new
                    {
                        message = "Vui lòng chọn trường."
                    });

                var school = await _context.Schools.FirstOrDefaultAsync(s=>s.SchoolId == schoolId);
                
                
                if (school == null)
                    return BadRequest(new
                    {
                        message = "Trường được chọn không tồn tại."
                    });

                if(school.Status !=1)
                {
                   return BadRequest(new
                    {
                        message = "Trường đang bị tạm khoá, không thể tạo tài khoản."
                    });
                    
                }
            }

            // Kiểm tra môn học
            if (roleId == "R02" || roleId == "R03")
            {
                if (subjectId == null)
                    return BadRequest(new
                    {
                        message = "Vui lòng chọn môn giảng dạy."
                    });

                bool subjectExists = await _context.Subjects
                    .AnyAsync(s => s.SubjectId == subjectId);

                if (!subjectExists)
                    return BadRequest(new
                    {
                        message = "Môn học được chọn không tồn tại."
                    });
            }
            else
            {
                subjectId = null;
            }

            // Admin không thuộc trường nào
            if (roleId == "R04")
                schoolId = null;

            // Kiểm tra email trùng
            bool emailExists = await _context.Accounts
                .AnyAsync(a => a.Email.ToLower() == email);

            if (emailExists)
                return Conflict(new
                {
                    message = "Email đã được sử dụng."
                });

            // Kiểm tra vai trò tồn tại
            var role = await _context.Roles
                .FirstOrDefaultAsync(r => r.RoleId == roleId);

            if (role == null)
                return BadRequest(new
                {
                    message = "Không tìm thấy vai trò trong hệ thống."
                });

            // Sinh AccountId theo định dạng AC001, AC002...
            var existingIds = await _context.Accounts
                .Select(a => a.AccountId)
                .ToListAsync();

            int maxNumber = existingIds
                .Where(id =>
                    id.StartsWith("AC") &&
                    id.Length == 5 &&
                    int.TryParse(id.Substring(2), out _))
                .Select(id => int.Parse(id.Substring(2)))
                .DefaultIfEmpty(0)
                .Max();
            
            var newUser = new UserRecordArgs
            {
                Email = request.Email,
                Password = request.Password,
                DisplayName = request.FullName
            };
            var firebaseUser = await FirebaseAuth.DefaultInstance.CreateUserAsync(newUser);
            string newAccountId = $"AC{(maxNumber + 1):D3}";

            try 
            {
                var newAccount = new Account
                {
                    AccountId = newAccountId,
                    FirebaseUid = firebaseUser.Uid,
                    FullName = fullName,
                    Email = email,
                    Password = null,
                    Avatar = null,
                    RoleId = roleId,
                    SchoolId = schoolId,
                    SubjectId = subjectId,
                    AppointmentDate = null,
                    Status = 1,
                    CreatedDate = DateTime.UtcNow
                    
                };
                _context.Accounts.Add(newAccount);
                await _context.SaveChangesAsync();

                return StatusCode(201, new
                {
                    message = "Tạo tài khoản thành công!",
                    accountId = newAccount.AccountId,
                    fullName = newAccount.FullName,
                    email = newAccount.Email,
                    roleId = newAccount.RoleId,
                    roleName = role.RoleName,
                    schoolId = newAccount.SchoolId,
                    subjectId = newAccount.SubjectId
                });
            }
            catch
            {
                 await FirebaseAuth.DefaultInstance.DeleteUserAsync(firebaseUser.Uid);
                 return StatusCode(500, new
                 {
                     message = "Lưu tài khoản không thành công"
                 });
            }
            
        }

       
        // KHÓA / MỞ KHÓA TÀI KHOẢN
        // PUT: api/admin/accounts/{accountId}/status
        [HttpPut("{accountId}/status")]
        public async Task<IActionResult> UpdateAccountStatus(
            string accountId,
            [FromBody] UpdateAccountStatusRequest request)
        {
            if (request == null ||
                (request.Status != 0 && request.Status != 1))
            {
                return BadRequest(new
                {
                    message = "Trạng thái tài khoản không hợp lệ."
                });
            }

            var account = await _context.Accounts
                .FirstOrDefaultAsync(a => a.AccountId == accountId);

            if (account == null)
            {
                return NotFound(new
                {
                    message = "Không tìm thấy tài khoản."
                });
            }

            account.Status = request.Status;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = request.Status == 1
                    ? "Mở khóa tài khoản thành công."
                    : "Khóa tài khoản thành công.",
                accountId = account.AccountId,
                status = account.Status
            });
        }
    }

    // REQUEST KHÓA / MỞ KHÓA
    public class UpdateAccountStatusRequest
    {
        public int Status { get; set; }
    }
}
