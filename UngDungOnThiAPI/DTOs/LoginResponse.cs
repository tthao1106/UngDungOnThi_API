public class LoginResponse
{
    public string Token { get; set; } = null!;
    public string AccountId { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string FullName { get; set; } = null!;
    public string? Avatar { get; set; }

    public string RoleId { get; set; } = null!;
    public string RoleName { get; set; } = null!;

    public string? SchoolId { get; set; }
    public string? SchoolName { get; set; }

    public string? SubjectId { get; set; }
    public string? SubjectName { get; set; }
}