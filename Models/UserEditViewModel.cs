using System.ComponentModel.DataAnnotations;
using ThuVienDienTuApi.Attributes;

public class UserEditViewModel
{
    public string Id { get; set; }

    [Required(ErrorMessage = "Họ tên không được để trống")]
    [StringLength(100)]
    public string FullName { get; set; }

    [Required(ErrorMessage = "Email không được để trống")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    public string Email { get; set; }

    [OptionalPassword(MinLength = 6)]
    public string Password { get; set; }


    public string Role { get; set; } = "Admin";
}
