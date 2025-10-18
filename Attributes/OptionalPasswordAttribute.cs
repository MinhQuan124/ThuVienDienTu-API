using System;
using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Attributes
{
    public class OptionalPasswordAttribute : ValidationAttribute
    {
        public int MinLength { get; set; } = 6;

        protected override ValidationResult IsValid(object value, ValidationContext validationContext)
        {
            var password = value as string;

            // Nếu người dùng không nhập gì thì bỏ qua validation
            if (string.IsNullOrWhiteSpace(password))
                return ValidationResult.Success;

            // Nếu có nhập thì kiểm tra độ dài
            if (password.Length < MinLength)
                return new ValidationResult($"Mật khẩu phải có ít nhất {MinLength} ký tự");

            return ValidationResult.Success;
        }
    }
}
