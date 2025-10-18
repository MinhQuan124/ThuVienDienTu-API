using System;
using ThuVienDienTuApi.Models;

public class UserBookRead
{
    public Guid Id { get; set; } = Guid.NewGuid();

    // Người dùng đang đọc (string vì bạn lưu userId dạng chuỗi từ JWT)
    public string UserId { get; set; }

    // Sách được đọc
    public string BookId { get; set; }

    // Trang cuối cùng đã đọc
    public int LastPage { get; set; } = 1;

    // Cờ trạng thái đọc
    public bool IsReading { get; set; } = true;

    // Cờ đánh dấu hoàn thành sách
    public bool IsFinished { get; set; } = false;

    // Thời điểm bắt đầu đọc
    public DateTime StartedAt { get; set; } = DateTime.Now;

    // Thời điểm kết thúc đọc (nếu có)
    public DateTime? EndedAt { get; set; }

    // Khóa ngoại (liên kết đến bảng Book)
    public Book Book { get; set; }
}
