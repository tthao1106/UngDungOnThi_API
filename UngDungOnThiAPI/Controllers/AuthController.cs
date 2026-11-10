using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using Microsoft.IdentityModel.Tokens;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;


using UngDungOnThiAPI.Models.Entities;
using UngDungOnThiAPI.DataAccess;

namespace UngDungOnThiAPI.Controllers
{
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
           if(string.IsNullOrEmpty(request.Email) || string.IsNullOrEmpty(request.Password))
            {
                return BadRequest(new { message = "Vui lòng nhập Email và mật khẩu" });
            }
            var email = request.Email.Trim().ToLower();
            var account = await _context.Accounts.Include(a => a.Role).FirstOrDefaultAsync(a=>a.Email.ToLower() == email);
            if(account == null)
            {
                return Unauthorized(new { message = "Email hoặc mật khẩu không đúng" });
            }
            if(account.Status != 1)
            {
                return StatusCode(403, new { message = "Tài khoản đã bị khoá" });
            }
            bool validPassword = !string.IsNullOrEmpty(request.Password) && BCrypt.Net.BCrypt.Verify(request.Password, account.Password);
            if(!validPassword)
            {
                return Unauthorized(new { message = "Email hoặc mật khẩu không đúng" });
            }
            return Ok(CreateLoginResponse(account));
        }
        private LoginResponse CreateLoginResponse(Account account)
        {
            var claims = new List<Claim>
            {
                new Claim(JwtRegisteredClaimNames.Sub, account.AccountId),
                new Claim(JwtRegisteredClaimNames.Email, account.Email),
                new Claim(ClaimTypes.Name, account.FullName),
                new Claim(ClaimTypes.Role, account.Role.RoleName),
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
                RoleName = account.Role.RoleName,
                RoleId = account.RoleId,
                SchoolId = account.SchoolId,
                SubjectId = account.SubjectId
            };
        }
    }
}
