using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models.Organization
{
    public class UserOrganization
    {
        [Key]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        public string UserId { get; set; }

        public User User { get; set; }

        public string OrganizationId { get; set; }

        public Organization Organization { get; set; }

        public string Role { get; set; } = "Member";
        // Member / Manager / Admin

        public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
    }
}