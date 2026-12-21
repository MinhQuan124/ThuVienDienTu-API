using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ThuVienDienTuApi.Models.Transactions
{
    [Table("WalletTransactions")]
    public class WalletTransaction
    {
        /*
        =========================================
        PRIMARY KEY
        =========================================
        */
        [Key]
        public string Id { get; set; } =
            Guid.NewGuid().ToString();

        /*
        =========================================
        USER
        =========================================
        */
        [Required]
        [MaxLength(100)]
        public string UserId { get; set; } =
            string.Empty;

        /*
        =========================================
        AMOUNT
        + nhận xu
        - trừ xu
        =========================================
        */
        [Required]
        public int Amount { get; set; }

        /*
        =========================================
        BALANCE AFTER TRANSACTION
        =========================================
        */
        [Required]
        public int BalanceAfter { get; set; }

        /*
        =========================================
        TRANSACTION TYPE
        =========================================
        */
        [Required]
        [MaxLength(50)]
        public string Type { get; set; } =
            string.Empty;

        /*
        =========================================
        DESCRIPTION
        =========================================
        */
        [MaxLength(500)]
        public string Description { get; set; } =
            string.Empty;

        /*
        =========================================
        REFERENCE
        Ví dụ:
        - membership id
        - rental id
        - borrow id
        =========================================
        */
        [MaxLength(100)]
        public string? ReferenceId { get; set; }

        /*
        =========================================
        REFERENCE TYPE
        Ví dụ:
        - membership
        - rental
        - borrow
        =========================================
        */
        [MaxLength(50)]
        public string? ReferenceType { get; set; }

        /*
        =========================================
        CREATED
        =========================================
        */
        [Required]
        public DateTime CreatedAt { get; set; } =
            DateTime.UtcNow;

        /*
        =========================================
        NAVIGATION
        =========================================
        */
        [ForeignKey(nameof(UserId))]
        public virtual User? User { get; set; }
    }
}

