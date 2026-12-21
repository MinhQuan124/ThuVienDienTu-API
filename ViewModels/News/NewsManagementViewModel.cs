
using ThuVienDienTuApi.Models.DTOs.News;

namespace ThuVienDienTuApi.Models.ViewModels.News
{
    public class NewsManagementViewModel
    {
        public IReadOnlyList<NewsArticleDto> Articles { get; set; }
            = Array.Empty<NewsArticleDto>();

        public IReadOnlyList<NewsCategoryDto> Categories { get; set; }
            = Array.Empty<NewsCategoryDto>();

        public string? Keyword { get; set; }

        public string? CategoryId { get; set; }

        public string? Status { get; set; }

        public int Page { get; set; } = 1;

        public int PageSize { get; set; } = 20;

        public int TotalItems { get; set; }

        public int TotalPages { get; set; }
    }
}
