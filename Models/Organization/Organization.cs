using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models.Organization
{
    public class Organization
    {
        [Key]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required]
        public string Name { get; set; }

        public string? Description { get; set; }

        public string? Logo { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<UserOrganization> Members { get; set; }
            = new List<UserOrganization>();
    }
}