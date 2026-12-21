using System;
using System.ComponentModel.DataAnnotations;

public class Statistic
{
    [Key]
    public DateTime StatDate { get; set; }

    // ===== TRUY CẬP & NGƯỜI DÙNG =====
    public int TotalPageViews { get; set; }     // tổng lượt truy cập
    public int TotalUsers { get; set; }         // tổng người dùng

    // ===== SÁCH =====
    public int BorrowCount { get; set; }        // lượt mượn sách
    public int RentCount { get; set; }          // lượt thuê sách (0)

    public int NewDigitalBooks { get; set; }    // sách số mới (0)
    public int DamagedBooks { get; set; }       // sách hỏng (0)
    public int OverdueBooks { get; set; }       // sách quá hạn (0)

    public int TotalBooks { get; set; }         // tổng sách thư viện (306)

    // ===== THẺ & HOẠT ĐỘNG =====
    public int CardCount { get; set; }          // số thẻ = tổng user
    public int ActiveMembers { get; set; }      // thành viên hoạt động
    public int AvgSessionMinutes { get; set; }  // thời lượng phiên (phút)

    // ===== DOANH THU =====
    public decimal RevenueFromRent { get; set; } // doanh thu thuê sách (0)
    public decimal RevenueFromCard { get; set; } // doanh thu mở thẻ (0)
    public decimal TotalRevenue { get; set; }    // tổng doanh thu (0)
}
