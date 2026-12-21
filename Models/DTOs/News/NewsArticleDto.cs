
using System;
using ThuVienDienTuApi.Models.News;

namespace ThuVienDienTuApi.Models.DTOs.News
{
    public class NewsArticleDto
    {
        public string Id { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        public string Slug { get; set; } = string.Empty;

        public string? Summary { get; set; }

        public string Content { get; set; } = string.Empty;

        public string? ThumbnailUrl { get; set; }

        public string CategoryId { get; set; } = string.Empty;

        public string CategoryName { get; set; } = string.Empty;

        public string CategorySlug { get; set; } = string.Empty;

        public NewsArticleStatus Status { get; set; }

        public bool IsFeatured { get; set; }

        public string? AuthorName { get; set; }

        public string? PublishedByName { get; set; }

        public DateTime? PublishedAt { get; set; }

        public long ViewCount { get; set; }

        public string? MetaTitle { get; set; }

        public string? MetaDescription { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime? UpdatedAt { get; set; }
    }
}
