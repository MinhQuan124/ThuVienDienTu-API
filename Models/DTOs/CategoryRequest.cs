namespace ThuVienDienTuApi.Models.DTOs
{
    public class CategoryRequest
    {
        public string? Id { get; set; }
        public string Name { get; set; }
        public string? Description { get; set; }
        public int Order { get; set; }
        public string? ParentId { get; set; }
    }
}
