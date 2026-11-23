
using System.ComponentModel.DataAnnotations;

namespace UngDungOnThiAPI.DTOs;

public class FirebaseLoginRequest
{
    [Required]
    public string IdToken { get; set; } = string.Empty;
}

public class FirebaseRegisterRequest
{
    [Required]
    public string IdToken { get; set; } = string.Empty;

    [Required]
    public string FullName { get; set; } = string.Empty;
}
