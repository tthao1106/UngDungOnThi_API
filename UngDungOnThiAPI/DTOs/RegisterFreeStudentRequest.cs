using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace UngDungOnThiAPI.DTOs
{
    public class RegisterFreeStudentRequest
    {
        [Required(ErrorMessage = "Vui lòng nhập họ và tên")]
        public string FullName {get;set;} = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập email")]
        [EmailAddress(ErrorMessage = "Email không đúng định dạng")]
        public string Email{get;set;} = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu")]
        [MinLength(8, ErrorMessage = "Mật khẩu phải có ít nhất 8 ký tự")]
        public string Password{get;set;} = string.Empty;

        [Required(ErrorMessage = "Vui lòng xác nhận mật khẩu")]
        [Compare(nameof(Password), ErrorMessage = "Mật khẩu xác nhận không khớp")]
        public string ConfirmPassword{get;set;} = string.Empty;
    }
}