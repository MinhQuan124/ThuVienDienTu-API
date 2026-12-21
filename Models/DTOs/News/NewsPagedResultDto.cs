
using System.Collections.Generic;

namespace ThuVienDienTuApi.Models.DTOs.News
{
    public class NewsPagedResultDto<T>
    {
        public IReadOnlyList<T> Items { get; set; } = new List<T>();

        public int Page { get; set; }

        public int PageSize { get; set; }

        public int TotalItems { get; set; }

        public int TotalPages =>
            PageSize <= 0
                ? 0
                : (int)System.Math.Ceiling(
                    TotalItems / (double)PageSize);
    }
}
