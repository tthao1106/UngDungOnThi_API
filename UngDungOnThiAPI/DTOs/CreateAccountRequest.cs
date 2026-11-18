
namespace UngDungOnThiAPI.DTOs
{
    public class CreateAccountRequest
    {
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;

        public string RoleId { get; set; } = string.Empty;
        public string? SchoolId { get; set; }
        public string? SubjectId { get; set; }
    }
}
