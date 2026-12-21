using System.Text;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Books.Marc21;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.Controllers.Admin
{
    public sealed class MarcRecordRequest
    {
        public string? Id { get; set; }
        public string BookId { get; set; } = null!;
        public string Tag { get; set; } = null!;
        public string? Indicator1 { get; set; }
        public string? Indicator2 { get; set; }
        public int SortOrder { get; set; }
        public List<MarcSubfieldRequest> Subfields { get; set; } = new();
    }

    public sealed class MarcSubfieldRequest
    {
        public string? Id { get; set; }
        public string Code { get; set; } = null!;
        public string Value { get; set; } = null!;
        public int SortOrder { get; set; }
    }


    public class Marc21Controller : StaffBaseController
    {
        private readonly AppDbContext _context;
        private readonly IMarc21Service _marc21Service;
        private readonly ILogger<Marc21Controller> _logger;
        private readonly IActivityLogService _activityLogService;

        public Marc21Controller(
            AppDbContext context,
            IMarc21Service marc21Service,
            ILogger<Marc21Controller> logger,
            IActivityLogService activityLogService)
        {
            _context = context;
            _marc21Service = marc21Service;
            _logger = logger;
            _activityLogService = activityLogService;
        }

        private async Task LogMarcActivityAsync(
            string action,
            string description,
            string entityType,
            string? entityId,
            string? entityName,
            object? oldValues = null,
            object? newValues = null)
        {
            try
            {
                await _activityLogService.LogAsync(
                    new ActivityLogRequest
                    {
                        UserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                        UserName = User.Identity?.Name,
                        FullName = User.FindFirstValue("FullName"),
                        UserRole = User.FindFirstValue(ClaimTypes.Role),

                        Action = action,
                        Module = "Marc21",
                        Description = description,

                        EntityType = entityType,
                        EntityId = entityId,
                        EntityName = entityName,

                        OldValues = oldValues == null
                            ? null
                            : JsonSerializer.Serialize(oldValues),

                        NewValues = newValues == null
                            ? null
                            : JsonSerializer.Serialize(newValues),

                        IsSuccess = true
                    },
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể ghi nhật ký ActivityLogs cho thao tác MARC21 {Action}.",
                    action);
            }
        }

        #region Preview

        [Authorize(Policy = "Permission:Marc21.View")]
        [HttpGet]
        [ResponseCache(
     NoStore = true,
     Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> GetMarcHtml(
     string bookId,
     CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(bookId))
            {
                return BadRequest();
            }

            // ============================================================
            // 1. LOAD BOOK + MARC RECORDS
            //
            // KHÔNG Include Subfields vì Subfields hiện không phải
            // navigation property hợp lệ của EF Core.
            // ============================================================

            var book = await _context.Books
                .AsNoTracking()
                .Include(x => x.MarcRecords
                    .OrderBy(r => r.SortOrder))
                .FirstOrDefaultAsync(
                    x => x.Id == bookId,
                    cancellationToken);

            if (book == null)
            {
                return NotFound();
            }

            // ============================================================
            // 2. LẤY MARC RECORD IDS
            // ============================================================

            var marcRecordIds = book.MarcRecords
                .Select(x => x.Id)
                .ToList();

            // ============================================================
            // 3. LOAD MARC SUBFIELDS RIÊNG
            // ============================================================

            if (marcRecordIds.Count > 0)
            {
                var marcSubfields = await _context.MarcSubfields
                    .AsNoTracking()
                    .Where(x => marcRecordIds.Contains(x.MarcRecordId))
                    .OrderBy(x => x.MarcRecordId)
                    .ThenBy(x => x.SortOrder)
                    .ToListAsync(cancellationToken);

                // ========================================================
                // 4. GẮN SUBFIELDS VÀO RECORD TRONG MEMORY
                // ========================================================

                var subfieldsByRecordId = marcSubfields
                    .GroupBy(x => x.MarcRecordId)
                    .ToDictionary(
                        g => g.Key,
                        g => g.ToList());

                foreach (var record in book.MarcRecords)
                {
                    if (subfieldsByRecordId.TryGetValue(
                            record.Id,
                            out var subfields))
                    {
                        foreach (var subfield in subfields)
                        {
                            record.Subfields.Add(subfield);
                        }
                    }
                }
            }

            // ============================================================
            // 5. TRẢ PARTIAL VIEW
            // ============================================================

            return PartialView(
                "_Marc21Partial",
                book);
        }

        #endregion

        #region Regenerate

        [Authorize(Policy = "Permission:Marc21.Regenerate")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Regenerate(
            string bookId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(bookId))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Thiếu mã tài liệu."
                });
            }

            try
            {
                var bookExists = await _context.Books
                    .AsNoTracking()
                    .AnyAsync(x => x.Id == bookId, cancellationToken);

                if (!bookExists)
                {
                    return NotFound(new
                    {
                        success = false,
                        message = "Không tìm thấy tài liệu."
                    });
                }

                await _marc21Service.RegenerateAsync(bookId);
                await _context.SaveChangesAsync(cancellationToken);

                await LogMarcActivityAsync(
                    action: "Regenerate",
                    description: "Tái tạo biểu ghi MARC21 cho tài liệu.",
                    entityType: "Book",
                    entityId: bookId,
                    entityName: bookId,
                    newValues: new { BookId = bookId });

                _logger.LogInformation(
                    "User {User} regenerated MARC21 for Book {BookId}",
                    User.Identity?.Name,
                    bookId);

                return Ok(new
                {
                    success = true,
                    reloadMarc = true,
                    message = "Đã tái tạo biểu ghi MARC21 thành công."
                });
            }
            catch (KeyNotFoundException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Book not found while regenerating MARC21. BookId={BookId}",
                    bookId);

                return NotFound(new
                {
                    success = false,
                    message = ex.Message
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Regenerate MARC21 failed. BookId={BookId}",
                    bookId);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        success = false,
                        message = "Không thể tái tạo biểu ghi MARC21. Vui lòng thử lại."
                    });
            }
        }

        #endregion

        #region CRUD MARC21

        [Authorize(Policy = "Permission:Marc21.Edit")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveRecord(
            [FromBody] MarcRecordRequest? request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
                return BadRequest(new { success = false, message = "Dữ liệu MARC không hợp lệ." });

            if (string.IsNullOrWhiteSpace(request.BookId))
                return BadRequest(new { success = false, message = "Thiếu mã tài liệu." });

            var tag = request.Tag?.Trim();

            if (string.IsNullOrWhiteSpace(tag) || tag.Length != 3 || !tag.All(char.IsDigit))
                return BadRequest(new { success = false, message = "Tag MARC phải gồm đúng 3 chữ số." });

            var indicator1 = string.IsNullOrWhiteSpace(request.Indicator1) ? "#" : request.Indicator1.Trim();
            var indicator2 = string.IsNullOrWhiteSpace(request.Indicator2) ? "#" : request.Indicator2.Trim();

            if (indicator1.Length != 1 || indicator2.Length != 1)
                return BadRequest(new { success = false, message = "Mỗi chỉ thị MARC chỉ được có 1 ký tự." });

            var bookExists = await _context.Books
                .AsNoTracking()
                .AnyAsync(x => x.Id == request.BookId, cancellationToken);

            if (!bookExists)
                return NotFound(new { success = false, message = "Không tìm thấy tài liệu." });

            var normalizedSubfields = new List<(string Code, string Value)>();

            foreach (var item in request.Subfields ?? new List<MarcSubfieldRequest>())
            {
                var code = item.Code?.Trim();
                var value = item.Value?.Trim();

                if (string.IsNullOrWhiteSpace(code) && string.IsNullOrWhiteSpace(value))
                    continue;

                if (string.IsNullOrWhiteSpace(code) || code.Length != 1)
                    return BadRequest(new { success = false, message = "Mã Subfield phải gồm đúng 1 ký tự." });

                if (string.IsNullOrWhiteSpace(value))
                    return BadRequest(new { success = false, message = $"Subfield ${code} chưa có nội dung." });

                normalizedSubfields.Add((code, value));
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync(cancellationToken);

            try
            {
                if (string.IsNullOrWhiteSpace(request.Id))
                {
                    var record = new MarcRecord
                    {
                        Id = Guid.NewGuid().ToString(),
                        BookId = request.BookId,
                        Tag = tag,
                        Indicator1 = indicator1,
                        Indicator2 = indicator2,
                        SortOrder = Math.Max(1, request.SortOrder)
                    };

                    var subSort = 1;

                    foreach (var item in normalizedSubfields)
                    {
                        record.Subfields.Add(new MarcSubfield
                        {
                            Id = Guid.NewGuid().ToString(),
                            MarcRecordId = record.Id,
                            Code = item.Code,
                            Value = item.Value,
                            SortOrder = subSort++
                        });
                    }

                    _context.MarcRecords.Add(record);
                    await _context.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);

                    await LogMarcActivityAsync(
                        action: "CreateRecord",
                        description: "Thêm trường MARC21 cho tài liệu.",
                        entityType: "MarcRecord",
                        entityId: record.Id,
                        entityName: $"MARC {record.Tag} - {request.BookId}",
                        newValues: new
                        {
                            record.BookId,
                            record.Tag,
                            record.Indicator1,
                            record.Indicator2,
                            record.SortOrder,
                            Subfields = normalizedSubfields
                        });

                    _logger.LogInformation(
                        "User {User} created MARC record {RecordId} for Book {BookId}",
                        User.Identity?.Name, record.Id, request.BookId);

                    return Ok(new
                    {
                        success = true,
                        id = record.Id,
                        message = "Đã thêm trường MARC21."
                    });
                }

                var existing = await _context.MarcRecords
                    .FirstOrDefaultAsync(
                        x => x.Id == request.Id && x.BookId == request.BookId,
                        cancellationToken);

                if (existing == null)
                    return NotFound(new { success = false, message = "Không tìm thấy trường MARC cần sửa." });

                var oldSubfields = await _context.MarcSubfields
                    .Where(x => x.MarcRecordId == existing.Id)
                    .ToListAsync(cancellationToken);

                var oldRecordValues = new
                {
                    existing.BookId,
                    existing.Tag,
                    existing.Indicator1,
                    existing.Indicator2,
                    existing.SortOrder,
                    Subfields = oldSubfields
                        .OrderBy(x => x.SortOrder)
                        .Select(x => new { x.Code, x.Value, x.SortOrder })
                        .ToList()
                };

                existing.Tag = tag;
                existing.Indicator1 = indicator1;
                existing.Indicator2 = indicator2;
                existing.SortOrder = Math.Max(1, request.SortOrder);

                if (oldSubfields.Count > 0)
                    _context.MarcSubfields.RemoveRange(oldSubfields);

                var newSort = 1;

                foreach (var item in normalizedSubfields)
                {
                    _context.MarcSubfields.Add(new MarcSubfield
                    {
                        Id = Guid.NewGuid().ToString(),
                        MarcRecordId = existing.Id,
                        Code = item.Code,
                        Value = item.Value,
                        SortOrder = newSort++
                    });
                }

                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                await LogMarcActivityAsync(
                    action: "UpdateRecord",
                    description: "Cập nhật trường MARC21 của tài liệu.",
                    entityType: "MarcRecord",
                    entityId: existing.Id,
                    entityName: $"MARC {existing.Tag} - {request.BookId}",
                    oldValues: oldRecordValues,
                    newValues: new
                    {
                        existing.BookId,
                        existing.Tag,
                        existing.Indicator1,
                        existing.Indicator2,
                        existing.SortOrder,
                        Subfields = normalizedSubfields
                    });

                _logger.LogInformation(
                    "User {User} updated MARC record {RecordId} for Book {BookId}",
                    User.Identity?.Name, existing.Id, request.BookId);

                return Ok(new
                {
                    success = true,
                    id = existing.Id,
                    message = "Đã cập nhật trường MARC21."
                });
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        }

        [Authorize(Policy = "Permission:Marc21.Delete")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteRecord(
            string id,
            string bookId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(bookId))
                return BadRequest(new { success = false, message = "Thiếu thông tin trường MARC." });

            await using var transaction =
                await _context.Database.BeginTransactionAsync(cancellationToken);

            try
            {
                var record = await _context.MarcRecords
                    .FirstOrDefaultAsync(
                        x => x.Id == id && x.BookId == bookId,
                        cancellationToken);

                if (record == null)
                    return NotFound(new { success = false, message = "Không tìm thấy trường MARC." });

                var subfields = await _context.MarcSubfields
                    .Where(x => x.MarcRecordId == record.Id)
                    .ToListAsync(cancellationToken);

                var deletedRecordValues = new
                {
                    record.BookId,
                    record.Tag,
                    record.Indicator1,
                    record.Indicator2,
                    record.SortOrder,
                    Subfields = subfields
                        .OrderBy(x => x.SortOrder)
                        .Select(x => new { x.Code, x.Value, x.SortOrder })
                        .ToList()
                };

                if (subfields.Count > 0)
                    _context.MarcSubfields.RemoveRange(subfields);

                _context.MarcRecords.Remove(record);

                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                await LogMarcActivityAsync(
                    action: "DeleteRecord",
                    description: "Xóa trường MARC21 khỏi tài liệu.",
                    entityType: "MarcRecord",
                    entityId: id,
                    entityName: $"MARC {record.Tag} - {bookId}",
                    oldValues: deletedRecordValues);

                _logger.LogInformation(
                    "User {User} deleted MARC record {RecordId} from Book {BookId}",
                    User.Identity?.Name, id, bookId);

                return Ok(new { success = true, message = "Đã xóa trường MARC21." });
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        }

        [Authorize(Policy = "Permission:Marc21.Edit")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveSubfield(
            [FromBody] MarcSubfieldRequest? request,
            string recordId,
            string bookId,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
                return BadRequest(new { success = false, message = "Dữ liệu Subfield không hợp lệ." });

            if (string.IsNullOrWhiteSpace(recordId) || string.IsNullOrWhiteSpace(bookId))
                return BadRequest(new { success = false, message = "Thiếu thông tin MARC." });

            var recordExists = await _context.MarcRecords
                .AsNoTracking()
                .AnyAsync(
                    x => x.Id == recordId && x.BookId == bookId,
                    cancellationToken);

            if (!recordExists)
                return NotFound(new { success = false, message = "Không tìm thấy trường MARC." });

            var code = request.Code?.Trim();
            var value = request.Value?.Trim();

            if (string.IsNullOrWhiteSpace(code) || code.Length != 1)
                return BadRequest(new { success = false, message = "Mã Subfield phải gồm đúng 1 ký tự." });

            if (string.IsNullOrWhiteSpace(value))
                return BadRequest(new { success = false, message = "Nội dung Subfield không được để trống." });

            if (string.IsNullOrWhiteSpace(request.Id))
            {
                var subfield = new MarcSubfield
                {
                    Id = Guid.NewGuid().ToString(),
                    MarcRecordId = recordId,
                    Code = code,
                    Value = value,
                    SortOrder = Math.Max(1, request.SortOrder)
                };

                _context.MarcSubfields.Add(subfield);
                await _context.SaveChangesAsync(cancellationToken);

                await LogMarcActivityAsync(
                    action: "CreateSubfield",
                    description: "Thêm Subfield cho biểu ghi MARC21.",
                    entityType: "MarcSubfield",
                    entityId: subfield.Id,
                    entityName: $"Subfield ${subfield.Code}",
                    newValues: new
                    {
                        BookId = bookId,
                        RecordId = recordId,
                        subfield.Code,
                        subfield.Value,
                        subfield.SortOrder
                    });

                return Ok(new
                {
                    success = true,
                    id = subfield.Id,
                    message = "Đã thêm Subfield."
                });
            }

            var existing = await _context.MarcSubfields
                .FirstOrDefaultAsync(
                    x => x.Id == request.Id && x.MarcRecordId == recordId,
                    cancellationToken);

            if (existing == null)
                return NotFound(new { success = false, message = "Không tìm thấy Subfield." });

            var oldSubfieldValues = new
            {
                existing.Code,
                existing.Value,
                existing.SortOrder
            };

            existing.Code = code;
            existing.Value = value;
            existing.SortOrder = Math.Max(1, request.SortOrder);

            await _context.SaveChangesAsync(cancellationToken);

            await LogMarcActivityAsync(
                action: "UpdateSubfield",
                description: "Cập nhật Subfield của biểu ghi MARC21.",
                entityType: "MarcSubfield",
                entityId: existing.Id,
                entityName: $"Subfield ${existing.Code}",
                oldValues: oldSubfieldValues,
                newValues: new
                {
                    BookId = bookId,
                    RecordId = recordId,
                    existing.Code,
                    existing.Value,
                    existing.SortOrder
                });

            return Ok(new
            {
                success = true,
                id = existing.Id,
                message = "Đã cập nhật Subfield."
            });
        }

        [Authorize(Policy = "Permission:Marc21.Delete")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteSubfield(
            string id,
            string recordId,
            string bookId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id) ||
                string.IsNullOrWhiteSpace(recordId) ||
                string.IsNullOrWhiteSpace(bookId))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Thiếu thông tin Subfield."
                });
            }

            var recordExists = await _context.MarcRecords
                .AsNoTracking()
                .AnyAsync(
                    x => x.Id == recordId && x.BookId == bookId,
                    cancellationToken);

            if (!recordExists)
                return NotFound(new { success = false, message = "Không tìm thấy trường MARC." });

            var subfield = await _context.MarcSubfields
                .FirstOrDefaultAsync(
                    x => x.Id == id && x.MarcRecordId == recordId,
                    cancellationToken);

            if (subfield == null)
                return NotFound(new { success = false, message = "Không tìm thấy Subfield." });

            var deletedSubfieldValues = new
            {
                BookId = bookId,
                RecordId = recordId,
                subfield.Code,
                subfield.Value,
                subfield.SortOrder
            };

            _context.MarcSubfields.Remove(subfield);
            await _context.SaveChangesAsync(cancellationToken);

            await LogMarcActivityAsync(
                action: "DeleteSubfield",
                description: "Xóa Subfield khỏi biểu ghi MARC21.",
                entityType: "MarcSubfield",
                entityId: subfield.Id,
                entityName: $"Subfield ${subfield.Code}",
                oldValues: deletedSubfieldValues);

            return Ok(new
            {
                success = true,
                message = "Đã xóa Subfield."
            });
        }

        #endregion

        #region Export MARC Text

        [Authorize(Policy = "Permission:Marc21.Export")]
        [HttpGet]
        [ResponseCache(
      NoStore = true,
      Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> ExportText(
      string bookId,
      CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(bookId))
            {
                return BadRequest();
            }

            // ============================================================
            // 1. LOAD BOOK + MARC RECORDS
            // ============================================================

            var book = await _context.Books
                .AsNoTracking()
                .Include(x => x.MarcRecords
                    .OrderBy(r => r.SortOrder))
                .FirstOrDefaultAsync(
                    x => x.Id == bookId,
                    cancellationToken);

            if (book == null)
            {
                return NotFound();
            }

            // ============================================================
            // 2. LẤY MARC RECORD IDS
            // ============================================================

            var marcRecordIds = book.MarcRecords
                .Select(x => x.Id)
                .ToList();

            // ============================================================
            // 3. LOAD SUBFIELDS RIÊNG
            // ============================================================

            if (marcRecordIds.Count > 0)
            {
                var marcSubfields = await _context.MarcSubfields
                    .AsNoTracking()
                    .Where(x => marcRecordIds.Contains(x.MarcRecordId))
                    .OrderBy(x => x.MarcRecordId)
                    .ThenBy(x => x.SortOrder)
                    .ToListAsync(cancellationToken);

                // ========================================================
                // 4. GẮN SUBFIELDS VÀO RECORD
                // ========================================================

                var subfieldsByRecordId = marcSubfields
                    .GroupBy(x => x.MarcRecordId)
                    .ToDictionary(
                        g => g.Key,
                        g => g.ToList());

                foreach (var record in book.MarcRecords)
                {
                    if (subfieldsByRecordId.TryGetValue(
                            record.Id,
                            out var subfields))
                    {
                        foreach (var subfield in subfields)
                        {
                            record.Subfields.Add(subfield);
                        }
                    }
                }
            }

            // ============================================================
            // 5. LOG
            // ============================================================

            _logger.LogInformation(
                "User {User} exported MARC TXT of Book {BookId}",
                User.Identity?.Name,
                bookId);

            // ============================================================
            // 6. FILE NAME
            // ============================================================

            var fileName =
                string.IsNullOrWhiteSpace(book.Slug)
                    ? book.Id
                    : book.Slug;

            // ============================================================
            // 7. BUILD TXT
            // ============================================================

            var sb = new StringBuilder();

            foreach (var record in book.MarcRecords)
            {
                sb.AppendLine(
                    $"{record.Tag} {record.Indicator1}{record.Indicator2}");

                foreach (var sf in record.Subfields
                             .OrderBy(x => x.SortOrder))
                {
                    sb.AppendLine(
                        $"    ${sf.Code} {sf.Value}");
                }

                sb.AppendLine();
            }

            // ============================================================
            // 8. UTF-8 BOM
            // ============================================================

            var bytes =
                Encoding.UTF8.GetPreamble()
                .Concat(
                    Encoding.UTF8.GetBytes(
                        sb.ToString()))
                .ToArray();

            // ============================================================
            // 9. DOWNLOAD
            // ============================================================

            await LogMarcActivityAsync(
                action: "ExportText",
                description: "Xuất dữ liệu MARC21 định dạng TXT.",
                entityType: "Book",
                entityId: bookId,
                entityName: fileName,
                newValues: new { BookId = bookId, Format = "TXT" });

            return File(
                bytes,
                "text/plain",
                $"{fileName}-marc.txt");
        }

        #endregion

        #region Export MRK

        [Authorize(Policy = "Permission:Marc21.Export")]
        [HttpGet]
        [ResponseCache(
      NoStore = true,
      Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> ExportMrk(
      string bookId,
      CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(bookId))
            {
                return BadRequest();
            }

            // ============================================================
            // 1. LOAD BOOK + MARC RECORDS
            // ============================================================

            var book = await _context.Books
                .AsNoTracking()
                .Include(x => x.MarcRecords
                    .OrderBy(r => r.SortOrder))
                .FirstOrDefaultAsync(
                    x => x.Id == bookId,
                    cancellationToken);

            if (book == null)
            {
                return NotFound();
            }

            // ============================================================
            // 2. LẤY MARC RECORD IDS
            // ============================================================

            var marcRecordIds = book.MarcRecords
                .Select(x => x.Id)
                .ToList();

            // ============================================================
            // 3. LOAD SUBFIELDS RIÊNG
            // ============================================================

            if (marcRecordIds.Count > 0)
            {
                var marcSubfields = await _context.MarcSubfields
                    .AsNoTracking()
                    .Where(x => marcRecordIds.Contains(x.MarcRecordId))
                    .OrderBy(x => x.MarcRecordId)
                    .ThenBy(x => x.SortOrder)
                    .ToListAsync(cancellationToken);

                // ========================================================
                // 4. GẮN SUBFIELDS VÀO RECORD
                // ========================================================

                var subfieldsByRecordId = marcSubfields
                    .GroupBy(x => x.MarcRecordId)
                    .ToDictionary(
                        g => g.Key,
                        g => g.ToList());

                foreach (var record in book.MarcRecords)
                {
                    if (subfieldsByRecordId.TryGetValue(
                            record.Id,
                            out var subfields))
                    {
                        foreach (var subfield in subfields)
                        {
                            record.Subfields.Add(subfield);
                        }
                    }
                }
            }

            // ============================================================
            // 5. LOG
            // ============================================================

            _logger.LogInformation(
                "User {User} exported MARC MRK of Book {BookId}",
                User.Identity?.Name,
                bookId);

            // ============================================================
            // 6. FILE NAME
            // ============================================================

            var fileName =
                string.IsNullOrWhiteSpace(book.Slug)
                    ? book.Id
                    : book.Slug;

            // ============================================================
            // 7. BUILD MRK
            // ============================================================

            var sb = new StringBuilder();

            foreach (var record in book.MarcRecords)
            {
                sb.Append(
                    $"={record.Tag}  " +
                    $"{record.Indicator1}" +
                    $"{record.Indicator2}");

                foreach (var sf in record.Subfields
                             .OrderBy(x => x.SortOrder))
                {
                    sb.Append(
                        $"${sf.Code}{sf.Value}");
                }

                sb.AppendLine();
            }

            // ============================================================
            // 8. UTF-8 BOM
            // ============================================================

            var bytes =
                Encoding.UTF8.GetPreamble()
                .Concat(
                    Encoding.UTF8.GetBytes(
                        sb.ToString()))
                .ToArray();

            // ============================================================
            // 9. DOWNLOAD
            // ============================================================

            await LogMarcActivityAsync(
                action: "ExportMrk",
                description: "Xuất dữ liệu MARC21 định dạng MRK.",
                entityType: "Book",
                entityId: bookId,
                entityName: fileName,
                newValues: new { BookId = bookId, Format = "MRK" });

            return File(
                bytes,
                "text/plain",
                $"{fileName}.mrk");
        }

        #endregion

        #region MARC Text Preview

        [Authorize(Policy = "Permission:Marc21.View")]
        [HttpGet]
        [ResponseCache(
       NoStore = true,
       Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> GetMarcText(
       string bookId,
       CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(bookId))
            {
                return BadRequest();
            }

            // ============================================================
            // 1. LOAD BOOK + MARC RECORDS
            // ============================================================

            var book = await _context.Books
                .AsNoTracking()
                .Include(x => x.MarcRecords
                    .OrderBy(r => r.SortOrder))
                .FirstOrDefaultAsync(
                    x => x.Id == bookId,
                    cancellationToken);

            if (book == null)
            {
                return NotFound();
            }

            // ============================================================
            // 2. LẤY MARC RECORD IDS
            // ============================================================

            var marcRecordIds = book.MarcRecords
                .Select(x => x.Id)
                .ToList();

            // ============================================================
            // 3. LOAD SUBFIELDS RIÊNG
            // ============================================================

            if (marcRecordIds.Count > 0)
            {
                var marcSubfields = await _context.MarcSubfields
                    .AsNoTracking()
                    .Where(x => marcRecordIds.Contains(x.MarcRecordId))
                    .OrderBy(x => x.MarcRecordId)
                    .ThenBy(x => x.SortOrder)
                    .ToListAsync(cancellationToken);

                // ========================================================
                // 4. GẮN SUBFIELDS VÀO RECORD
                // ========================================================

                var subfieldsByRecordId = marcSubfields
                    .GroupBy(x => x.MarcRecordId)
                    .ToDictionary(
                        g => g.Key,
                        g => g.ToList());

                foreach (var record in book.MarcRecords)
                {
                    if (subfieldsByRecordId.TryGetValue(
                            record.Id,
                            out var subfields))
                    {
                        foreach (var subfield in subfields)
                        {
                            record.Subfields.Add(subfield);
                        }
                    }
                }
            }

            // ============================================================
            // 5. BUILD TEXT
            // ============================================================

            var sb = new StringBuilder();

            foreach (var record in book.MarcRecords)
            {
                sb.AppendLine(
                    $"{record.Tag} " +
                    $"{record.Indicator1}" +
                    $"{record.Indicator2}");

                foreach (var sf in record.Subfields
                             .OrderBy(x => x.SortOrder))
                {
                    sb.AppendLine(
                        $"    ${sf.Code} {sf.Value}");
                }

                sb.AppendLine();
            }

            // ============================================================
            // 6. RETURN TEXT
            // ============================================================

            return Content(
                sb.ToString(),
                "text/plain; charset=utf-8",
                Encoding.UTF8);
        }

        #endregion
    }
}