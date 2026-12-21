using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.DTOs;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;
using System.Security.Claims;
using System.Text.Json;

namespace ThuVienDienTuApi.Controllers
{
    [ApiController]
    [Route("api/book-notes")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class BookNotesApiController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IActivityLogService _activityLogService;
        private readonly ILogger<BookNotesApiController> _logger;

        public BookNotesApiController(
            AppDbContext context,
            IActivityLogService activityLogService,
            ILogger<BookNotesApiController> logger)
        {
            _context = context;
            _activityLogService = activityLogService;
            _logger = logger;
        }

        [HttpGet("{bookId}")]
        public IActionResult GetNotes(string bookId, [FromQuery] int[] pages)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();
            if (pages == null || pages.Length == 0) return Ok(Array.Empty<BookNote>());

            var notes = _context.BookNotes.AsNoTracking()
                .Where(n => n.BookId == bookId && n.UserId == userId &&
                            pages.Contains(n.PageNumber) && !n.IsDeleted)
                .OrderBy(n => n.PageNumber).ThenBy(n => n.StartOffset).ToList();
            return Ok(notes);
        }

        [HttpPost("{bookId}")]
        public async Task<IActionResult> AddNote(string bookId, [FromBody] SaveNoteDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var note = new BookNote
            {
                Id = Guid.NewGuid(),
                BookId = bookId,
                UserId = userId,
                PageNumber = dto.PageNumber,
                StartOffset = dto.StartOffset,
                EndOffset = dto.EndOffset,
                SelectedText = dto.SelectedText,
                Prefix = dto.Prefix,
                Suffix = dto.Suffix,
                HighlightKey = string.IsNullOrWhiteSpace(dto.HighlightKey)
                    ? Guid.NewGuid().ToString("N") : dto.HighlightKey,
                Color = string.IsNullOrEmpty(dto.Color) ? "#fde047" : dto.Color,
                Content = dto.Content,
                CreatedAt = DateTime.UtcNow
            };

            _context.BookNotes.Add(note);
            await _context.SaveChangesAsync();

            await TryLogActivityAsync("Create",
                $"Người dùng tạo ghi chú cho sách (trang {note.PageNumber}).",
                note.Id.ToString(), $"Ghi chú trang {note.PageNumber}",
                newValues: new
                {
                    note.Id,
                    note.BookId,
                    note.PageNumber,
                    note.StartOffset,
                    note.EndOffset,
                    note.Color,
                    HasContent = !string.IsNullOrWhiteSpace(note.Content),
                    HasSelectedText = !string.IsNullOrWhiteSpace(note.SelectedText)
                });

            return Ok(note);
        }

        [HttpPut("{id:guid}")]
        public async Task<IActionResult> UpdateNote(Guid id, [FromBody] UpdateNoteDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var note = _context.BookNotes.FirstOrDefault(n =>
                n.Id == id && n.UserId == userId && !n.IsDeleted);
            if (note == null) return NotFound();

            var oldValues = new
            {
                note.PageNumber,
                note.StartOffset,
                note.EndOffset,
                note.Color,
                HasContent = !string.IsNullOrWhiteSpace(note.Content)
            };

            if (dto.Content != null) note.Content = dto.Content;
            if (!string.IsNullOrEmpty(dto.Color)) note.Color = dto.Color;
            note.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            await TryLogActivityAsync("Update",
                $"Người dùng cập nhật ghi chú sách (trang {note.PageNumber}).",
                note.Id.ToString(), $"Ghi chú trang {note.PageNumber}",
                oldValues, new
                {
                    note.PageNumber,
                    note.StartOffset,
                    note.EndOffset,
                    note.Color,
                    HasContent = !string.IsNullOrWhiteSpace(note.Content)
                });

            return Ok(note);
        }

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> DeleteNote(Guid id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var note = _context.BookNotes.FirstOrDefault(n =>
                n.Id == id && n.UserId == userId);
            if (note == null) return NotFound();

            var oldValues = new { note.BookId, note.PageNumber, note.Color, note.IsDeleted };
            note.IsDeleted = true;
            note.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            await TryLogActivityAsync("Delete",
                $"Người dùng xóa mềm ghi chú sách (trang {note.PageNumber}).",
                note.Id.ToString(), $"Ghi chú trang {note.PageNumber}",
                oldValues, new { note.BookId, note.PageNumber, note.IsDeleted });

            return Ok(new { message = "Đã xóa ghi chú", noteId = note.Id });
        }

        [HttpPost("{id:guid}/restore")]
        public async Task<IActionResult> RestoreNote(Guid id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var note = _context.BookNotes.IgnoreQueryFilters().FirstOrDefault(n =>
                n.Id == id && n.UserId == userId && n.IsDeleted);
            if (note == null) return NotFound();

            var oldValues = new { note.BookId, note.PageNumber, note.IsDeleted };
            note.IsDeleted = false;
            note.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            await TryLogActivityAsync("Restore",
                $"Người dùng khôi phục ghi chú sách (trang {note.PageNumber}).",
                note.Id.ToString(), $"Ghi chú trang {note.PageNumber}",
                oldValues, new { note.BookId, note.PageNumber, note.IsDeleted });

            return Ok(note);
        }

        [HttpGet("{bookId}/all")]
        public IActionResult GetAllNotes(string bookId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var notes = _context.BookNotes.AsNoTracking()
                .Where(n => n.BookId == bookId && n.UserId == userId && !n.IsDeleted)
                .OrderBy(n => n.PageNumber).ThenBy(n => n.StartOffset).ToList();
            return Ok(notes);
        }

        private async Task TryLogActivityAsync(
            string action, string description, string? entityId = null,
            string? entityName = null, object? oldValues = null, object? newValues = null)
        {
            try
            {
                await _activityLogService.LogAsync(new ActivityLogRequest
                {
                    UserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                    UserName = User.Identity?.Name,
                    FullName = User.FindFirstValue("FullName"),
                    UserRole = User.FindFirstValue(ClaimTypes.Role),
                    Action = action,
                    Module = "BookNotes",
                    Description = description,
                    EntityType = "BookNote",
                    EntityId = entityId,
                    EntityName = entityName,
                    OldValues = oldValues == null ? null : JsonSerializer.Serialize(oldValues),
                    NewValues = newValues == null ? null : JsonSerializer.Serialize(newValues),
                    IsSuccess = true
                }, CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Không thể ghi ActivityLog cho BookNote. Action: {Action}, EntityId: {EntityId}",
                    action, entityId);
            }
        }
    }
}
