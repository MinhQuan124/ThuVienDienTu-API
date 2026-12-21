using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using ThuVienDienTuApi.Models.Enums;

namespace ThuVienDienTuApi.Models
{
    public class BookBorrow
    {
        [Key]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required]
        public string UserId { get; set; } = null!;

        [Required]
        public string BookId { get; set; } = null!;

        [Required]
        public BookFormat Format { get; set; }

        [Required]
        public BorrowStatus Status { get; set; } = BorrowStatus.Borrowed;

        // reservation queue
        public int? QueuePosition { get; set; }

        // future physical library support
        public string? BookCopyId { get; set; }

        // timeline
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? BorrowDate { get; set; }

        public DateTime? DueDate { get; set; }

        public DateTime? ReturnDate { get; set; }

        // late tracking
        public int LateDays { get; set; } = 0;

        [Column(TypeName = "decimal(10,2)")]
        public decimal LateFee { get; set; } = 0;

        // soft delete
        public bool IsDeleted { get; set; } = false;

        public DateTime? DeletedAt { get; set; }


        // navigation

        public Book Book { get; set; } = null!;

        public User User { get; set; } = null!;


        // concurrency
        [Timestamp]
        public byte[] RowVersion { get; set; } = default!;
    }
}