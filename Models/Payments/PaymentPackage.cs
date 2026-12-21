
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ThuVienDienTuApi.Models.Payments;

[Table("PaymentPackages")]
public class PaymentPackage
{
    /*
    =====================================
    ID
    =====================================
    */

    [Key]
    public Guid Id { get; set; }
        = Guid.NewGuid();

    /*
    =====================================
    TÊN GÓI
    =====================================
    */

    [Required]
    [MaxLength(100)]
    public string Name { get; set; }
        = string.Empty;

    /*
    =====================================
    MÔ TẢ GÓI
    =====================================
    */

    [MaxLength(500)]
    public string? Description { get; set; }

    /*
    =====================================
    SỐ TIỀN NẠP
    =====================================
    */

    [Required]
    public int Amount { get; set; }

    /*
    =====================================
    SỐ XU NHẬN
    =====================================
    */

    [Required]
    public int CoinAmount { get; set; }

    /*
    =====================================
    XU THƯỞNG
    =====================================
    */

    public int BonusCoin { get; set; }

    /*
    =====================================
    GÓI ĐỀ XUẤT
    =====================================
    */

    public bool IsRecommended { get; set; }

    /*
    =====================================
    HIỂN THỊ
    =====================================
    */

    public bool IsActive { get; set; }
        = true;

    /*
    =====================================
    THỨ TỰ HIỂN THỊ
    =====================================
    */

    public int DisplayOrder { get; set; }

    /*
    =====================================
    THỜI GIAN
    =====================================
    */

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; }
        = DateTime.UtcNow;

    /*
    =====================================
    SOFT DELETE
    =====================================
    */

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAt { get; set; }
}
