
using FirebaseAdmin.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

using UngDungOnThiAPI.DataAccess;
using UngDungOnThiAPI.DTOs;
using UngDungOnThiAPI.Models.Entities;

namespace UngDungOnThiAPI.Controllers.Admin;

[Route("api/admin/[controller]")]
[ApiController]
public class AuthController : ControllerBase
{
    private readonly StudyAppContext _context;
    private readonly IConfiguration _configuration;

    public AuthController(
        StudyAppContext context,
        IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    // Đăng nhập Email/Password hoặc Google qua Firebase
    [HttpPost("login")]
    public Task<IActionResult> Login(FirebaseLoginRequest request)
        => AuthenticateFirebaseUser(request);

    // Giữ endpoint cũ để Flutter không phải đổi URL ngay
    [HttpPost("google-login")]
    public Task<IActionResult> GoogleLogin(FirebaseLoginRequest request)
        => AuthenticateFirebaseUser(request);

    private async Task<IActionResult> AuthenticateFirebaseUser(
        FirebaseLoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.IdToken))
        {
            return BadRequest(new
            {
                message = "Firebase ID Token không được để trống"
            });
        }

        UserRecord firebaseUser;

        try
        {
            var decodedToken = await FirebaseAuth.DefaultInstance
                .VerifyIdTokenAsync(request.IdToken);

            firebaseUser = await FirebaseAuth.DefaultInstance
                .GetUserAsync(decodedToken.Uid);
        }
        catch (FirebaseAuthException)
        {
            return Unauthorized(new
            {
                message = "Firebase ID Token không hợp lệ hoặc đã hết hạn"
            });
        }

        

        string email = firebaseUser.Email.Trim().ToLowerInvariant();
        string uid = firebaseUser.Uid;

        var account = await _context.Accounts
            .Include(a => a.Role).Include(a => a.School).Include(a => a.Subject)
            .FirstOrDefaultAsync(a => a.FirebaseUid == uid);

        // Liên kết tài khoản cũ bằng email nếu chưa có FirebaseUid
        if (account == null)
        {
            account = await _context.Accounts
                .Include(a => a.Role)
                .FirstOrDefaultAsync(a => a.Email.ToLower() == email);

            if (account == null)
            {
                return Unauthorized(new
                {
                    message = "Tài khoản chưa được đăng ký trong ứng dụng"
                });
            }

            if (!string.IsNullOrEmpty(account.FirebaseUid) &&
                account.FirebaseUid != uid)
            {
                return Conflict(new
                {
                    message = "Tài khoản đã được liên kết với Firebase UID khác"
                });
            }

            account.FirebaseUid = uid;
            await _context.SaveChangesAsync();
        }

        if (account.Status != 1)
        {
            return StatusCode(403, new
            {
                message = "Tài khoản đã bị khóa"
            });
        }

        return Ok(CreateLoginResponse(account));
    }

    // Đăng ký học sinh tự do
    // Flutter phải tạo tài khoản Firebase trước khi gọi API này
    [HttpPost("register-free-student")]
    public async Task<IActionResult> RegisterFreeStudent(
        FirebaseRegisterRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.IdToken) ||
            string.IsNullOrWhiteSpace(request.FullName))
        {
            return BadRequest(new
            {
                message = "Vui lòng cung cấp ID Token và họ tên"
            });
        }

        UserRecord firebaseUser;

        try
        {
            var decodedToken = await FirebaseAuth.DefaultInstance
                .VerifyIdTokenAsync(request.IdToken);

            firebaseUser = await FirebaseAuth.DefaultInstance
                .GetUserAsync(decodedToken.Uid);
        }
        catch (FirebaseAuthException)
        {
            return Unauthorized(new
            {
                message = "Firebase ID Token không hợp lệ hoặc đã hết hạn"
            });
        }

        

        string email = firebaseUser.Email.Trim().ToLowerInvariant();
        string uid = firebaseUser.Uid;
        string fullName = request.FullName.Trim();

        if (await _context.Accounts.AnyAsync(a =>
            a.Email.ToLower() == email || a.FirebaseUid == uid))
        {
            return Conflict(new
            {
                message = "Email đã được sử dụng"
            });
        }

        var studentRole = await _context.Roles
            .FirstOrDefaultAsync(r => r.RoleId == "R01");

        if (studentRole == null)
        {
            return StatusCode(500, new
            {
                message = "Không tìm thấy vai trò Student"
            });
        }

        var existingIds = await _context.Accounts
            .Select(a => a.AccountId)
            .ToListAsync();

        int maxNumber = existingIds
            .Where(id => id.StartsWith("AC") &&
                         id.Length == 5 &&
                         int.TryParse(id.Substring(2), out _))
            .Select(id => int.Parse(id.Substring(2)))
            .DefaultIfEmpty(0)
            .Max();

        string newAccountId = $"AC{maxNumber + 1:D3}";

        var newAccount = new Account
        {
            AccountId = newAccountId,
            FirebaseUid = uid,
            Email = email,
            Password = null,
            FullName = fullName,
            Avatar = firebaseUser.PhotoUrl,
            RoleId = "R01",
            SchoolId = null,
            SubjectId = null,
            AppointmentDate = null,
            Status = 1,
            CreatedDate = DateTime.UtcNow
        };

        _context.Accounts.Add(newAccount);
        await _context.SaveChangesAsync();

        return StatusCode(201, new
        {
            message = "Đăng ký tài khoản thành công",
            accountId = newAccount.AccountId,
            email = newAccount.Email,
            fullName = newAccount.FullName,
            roleId = newAccount.RoleId,
            roleName = studentRole.RoleName,
            schoolId = newAccount.SchoolId
        });
    }

    // Tạo JWT riêng cho ứng dụng
    private LoginResponse CreateLoginResponse(Account account)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, account.AccountId),
            new(JwtRegisteredClaimNames.Email, account.Email),
            new(ClaimTypes.Name, account.FullName),
            new(ClaimTypes.Role, account.RoleId),
            new("Avatar", account.Avatar ?? string.Empty),
            new("RoleId", account.RoleId),
            new("SchoolId", account.SchoolId ?? string.Empty),
            new("SubjectId", account.SubjectId ?? string.Empty)
        };

        var jwtKey = _configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("Missing JWT Key");

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(jwtKey));

        var credentials = new SigningCredentials(
            key,
            SecurityAlgorithms.HmacSha256);

        int expiration = int.TryParse(
            _configuration["Jwt:ExpireMinutes"],
            out var minutes) ? minutes : 120;

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(expiration),
            signingCredentials: credentials
        );

        return new LoginResponse
        {
            Token = new JwtSecurityTokenHandler().WriteToken(token),
            AccountId = account.AccountId,
            Email = account.Email,
            FullName = account.FullName,
            Avatar = account.Avatar,
            RoleId = account.RoleId,
            RoleName = account.Role.RoleName,
            SchoolId = account.SchoolId,
SchoolName = account.School?.SchoolName,
SubjectId = account.SubjectId,
SubjectName = account.Subject?.SubjectName
        };
    }
}
