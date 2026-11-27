using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using Microsoft.IdentityModel.Tokens;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;


using UngDungOnThiAPI.Models.Entities;
using UngDungOnThiAPI.DataAccess;
using UngDungOnThiAPI.DTOs;
using FirebaseAdmin.Messaging;
using FirebaseAdmin.Auth.Hash;
using Google.Apis.Auth;
using System.Net;


namespace UngDungOnThiAPI.Controllers.Admin
{
    [Route("api/admin/[controller]")]
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly StudyAppContext _context;
        private readonly IConfiguration _configuration;

        public AuthController(StudyAppContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            Console.WriteLine("========== LOGIN DEBUG ==========");
            Console.WriteLine($"Email nhận được: [{request.Email}]");
            Console.WriteLine($"Password có dữ liệu: {!string.IsNullOrEmpty(request.Password)}");

            if (string.IsNullOrEmpty(request.Email) ||
                string.IsNullOrEmpty(request.Password))
            {
                return BadRequest(new { message = "Vui lòng nhập Email và mật khẩu" });
            }


            Console.WriteLine("===== LOGIN DEBUG =====");
            Console.WriteLine($"Email: [{request.Email}]");

            var email = request.Email.Trim().ToLower();

            var account = await _context.Accounts
                .Include(a => a.Role)
                .Include(a => a.School)
                .Include(a => a.Subject)
                .FirstOrDefaultAsync(a => a.Email.ToLower() == email);

            Console.WriteLine($"Account found: {account != null}");

            if (account == null)
            {
                return Unauthorized(new { message = "Email hoặc mật khẩu không đúng" });
            }

            Console.WriteLine($"Status: {account.Status}");

            if (account.Status != 1)
            {
                return StatusCode(403, new { message = "Tài khoản đã bị khoá" });
            }

            bool valid = BCrypt.Net.BCrypt.Verify(
                request.Password,
                account.Password
            );

            Console.WriteLine($"Password valid: {valid}");

            if (!valid)
            {
                return Unauthorized(new { message = "Email hoặc mật khẩu không đúng" });
            }

            return Ok(CreateLoginResponse(account));

        }

        [HttpPost("google-login")]
        public async Task<IActionResult> GoogleLogin([FromBody] GoogleLoginRequest request)
        {
            if(request == null || string.IsNullOrWhiteSpace(request.IdToken))
            {
                return BadRequest(new
                {
                    message = "Google ID Token không được để trống"
                });
            }
            var webClientId = _configuration["GoogleAuth:WebClientId"];
            if(string.IsNullOrWhiteSpace(webClientId))
            {
                return StatusCode(500, new
                {
                    message = "Chưa cấu hình web Client"
                });
            }
            try
            {
                var settings = new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = new[]{webClientId}
                };
                var payload = await GoogleJsonWebSignature.ValidateAsync(request.IdToken, settings);
                if(string.IsNullOrWhiteSpace(payload.Email)|| !payload.EmailVerified)
                {
                    return Unauthorized(new
                    {
                        message = "Email Google chưa được xác nhận"
                    });
                }
                string email = payload.Email.Trim().ToLower();
                var account = await _context.Accounts
                .Include(a => a.Role)
                .FirstOrDefaultAsync(a => a.Email.ToLower() == email);

                if(account==null)
                {
                    return Unauthorized(new
                    {
                        message = "Email Google chưa được đăng ký trong ứng dụng"
                    });
                }

                if(account.Status != 1)
                {
                    return StatusCode(403, new
                    {
                        message = "Tài khoản đã bị khoá, vui lòng liên hệ quản trị viên"
                    });
                }
                return Ok(CreateLoginResponse(account));
            }
            catch(InvalidJwtException)
            {
                return Unauthorized(new
                {
                    message = "Google ID Token không hợp lệ hoặc đã hết hạn"
                });
            }
        }

        [HttpPost("register-free-student")]
        public async Task<IActionResult> RegisterFreeStudent([FromBody] RegisterFreeStudentRequest request)
        {
            string  email = request.Email.Trim().ToLower();
            string fullname = request.FullName.Trim();

            bool emailExists = await _context.Accounts.AnyAsync(a=>a.Email.ToLower() == email);
            if(emailExists)
            {
                return Conflict(new
                {
                    message = "Email đã được sử dụng"
                });
            }
            var studentRole = await _context.Roles.FirstOrDefaultAsync(r=>r.RoleId == "R01");
            if(studentRole == null)
            {
                return StatusCode(500, new
                {
                    message = "Không tìm thấy vai trò Student trong hệ thống"
                });
            }
            var existingIds = await _context.Accounts.Select(a=>a.AccountId).ToListAsync();
            int maxNumber = existingIds.Where(id => id.StartsWith("AC") && id.Length==5 && int.TryParse(id.Substring(2), out _)).
            Select(id=>int.Parse(id.Substring(2))).DefaultIfEmpty(0).Max();

            string newAccountId = $"AC{(maxNumber+1):D3}";

            string hashPassword = BCrypt.Net.BCrypt.HashPassword(request.Password);
            var newAccount = new Account
            {
                AccountId = newAccountId,
                Email = email,
                Password = hashPassword,
                FullName = fullname,
                Avatar = null,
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
                message = "Đăng ký tài khoản thành công!",
                accountId = newAccount.AccountId,
                email = newAccount.Email,
                fullname = newAccount.FullName,
                roleId = newAccount.RoleId,
                roleName = studentRole.RoleName,
                schoolId = newAccount.SchoolId,
            });
        }


        private LoginResponse CreateLoginResponse(Account account)
        {
            var claims = new List<Claim>
            {
                new Claim(JwtRegisteredClaimNames.Sub, account.AccountId),
                new Claim(JwtRegisteredClaimNames.Email, account.Email),
                new Claim(ClaimTypes.Name, account.FullName),
                new Claim(ClaimTypes.Role, account.Role.RoleId),
                new Claim("Avatar", account.Avatar ?? string.Empty),
                new Claim("RoleId", account.RoleId),
                new Claim("SchoolId", account.SchoolId ?? string.Empty),
                new Claim("SubjectId", account.SubjectId ?? string.Empty)
            };
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration["Jwt:Key"] ?? throw new InvalidOperationException("Missing JWT Key")));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
            var expiration = int.TryParse(_configuration["Jwt:ExpireMinutes"], out var minutes) ? minutes : 120;
            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"],
                audience: _configuration["Jwt:Audience"],
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(expiration),
                signingCredentials: creds
            );
            var tokenString = new JwtSecurityTokenHandler().WriteToken(token);
            return new LoginResponse
            {
                Token = tokenString,
                AccountId = account.AccountId,
                Email = account.Email,
                FullName = account.FullName,
                Avatar = account.Avatar,
                RoleName = account.Role.RoleId,
                RoleId = account.RoleId,
                SchoolId = account.SchoolId,
                SchoolName = account.School?.SchoolName,
                SubjectId = account.SubjectId,
                SubjectName = account.Subject?.SubjectName
            };
        }
    }
}
