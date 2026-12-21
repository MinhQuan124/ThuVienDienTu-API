using System;
using System.ComponentModel.DataAnnotations.Schema;
using ThuVienDienTuApi.Models;

public class UserBookRead
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string UserId { get; set; }

    public string BookId { get; set; }

    public int LastPage { get; set; } = 1;

    public bool IsReading { get; set; } = true;

    public bool IsFinished { get; set; } = false;

    public int ScrollOffset { get; set; } = 0;

    public DateTime StartedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? EndedAt { get; set; }

    // Định dạng nội dung đang đọc: "text" hoặc "pdf"
    public string ReadingFormat { get; set; } = "text";

    [ForeignKey("BookId")]
    public Book Book { get; set; }
}