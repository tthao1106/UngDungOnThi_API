using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace UngDungOnThiAPI.Controllers;


public sealed record StaffIdentity(string AccountId, string RoleId, string? SchoolId, string? SubjectId, string FullName)
{
    public bool IsTeacher => RoleId == "R02";
    public bool IsHead => RoleId == "R03";
    public bool HasScope => !string.IsNullOrWhiteSpace(SchoolId) && !string.IsNullOrWhiteSpace(SubjectId);
}

public static class StaffIdentityExtensions
{
    public static StaffIdentity GetStaff(this ClaimsPrincipal user)
    {
        string? Get(string type) => user.FindFirstValue(type);
        var accountId = Get(JwtRegisteredClaimNames.Sub) ?? Get(ClaimTypes.NameIdentifier)
            ?? throw new UnauthorizedAccessException("Token không có mã tài khoản.");
        var role = Get(ClaimTypes.Role) ?? Get("RoleId") ?? "";
        string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
        return new StaffIdentity(
            accountId,
            role,
            NullIfEmpty(Get("SchoolId")),
            NullIfEmpty(Get("SubjectId")),
            Get(ClaimTypes.Name) ?? accountId);
    }
}

public static class Approval
{
    public const string Draft = "DRAFT";
    public const string Pending = "PENDING";
    public const string Approved = "APPROVED";
    public const string Rejected = "REJECTED";
    public const string Hidden = "HIDDEN";
}
