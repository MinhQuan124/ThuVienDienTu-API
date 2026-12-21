using System.Text;
using System.Text.RegularExpressions;

namespace ThuVienDienTuApi.Extensions
{
    public static class SlugExtensions
    {
        public static string ToSlug(this string str)
        {
            if (string.IsNullOrWhiteSpace(str))
                return "";

            string normalized = str.Normalize(NormalizationForm.FormD);

            var regex = new Regex(@"\p{IsCombiningDiacriticalMarks}+");
            string slug = regex.Replace(normalized, "")
                .Replace("đ", "d")
                .Replace("Đ", "D")
                .ToLower();

            slug = Regex.Replace(slug, @"[^a-z0-9]+", "-");
            slug = Regex.Replace(slug, @"(^-|-$)+", "");

            return slug;
        }
    }
}
