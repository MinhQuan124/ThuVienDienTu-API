
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/subjects")]
    [Authorize]
    public class AdminSubjectsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IActivityLogService _activityLogService;

        public AdminSubjectsController(
            AppDbContext context,
            IActivityLogService activityLogService)
        {
            _context = context;
            _activityLogService = activityLogService;
        }

        // =========================================================
        // ACTIVITY LOG
        // =========================================================

        private async Task LogSubjectActivityAsync(
            string action,
            string description,
            Subject subject,
            object? oldValues = null,
            object? newValues = null,
            CancellationToken cancellationToken = default)
        {
            await _activityLogService.LogAsync(new ActivityLogRequest
            {
                UserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                UserName = User.Identity?.Name,
                FullName = User.FindFirstValue("FullName"),
                UserRole = User.FindFirstValue(ClaimTypes.Role),

                Action = action,
                Module = "Subjects",
                Description = description,

                EntityType = "Subject",
                EntityId = subject.Id,
                EntityName = subject.Name,

                OldValues = oldValues,
                NewValues = newValues,

                IsSuccess = true
            }, cancellationToken);
        }

        // =========================================================
        // GET ALL
        // =========================================================

        // GET: api/admin/subjects?page=1&pageSize=20&keyword=phu tho
        [HttpGet]
        [Authorize(Policy = "Permission:Subjects.View")]
        public async Task<IActionResult> GetAll(
            [FromQuery] string? keyword,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            CancellationToken cancellationToken = default)
        {
            if (page < 1)
                page = 1;

            if (pageSize < 1)
                pageSize = 20;

            pageSize = Math.Min(pageSize, 100);

            var query = _context.Subjects
                .AsNoTracking()
                .Where(x => !x.IsDeleted);

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                keyword = keyword.Trim();

                query = query.Where(x =>
                    x.Name.Contains(keyword) ||
                    (x.Code != null && x.Code.Contains(keyword)));
            }

            var totalItems = await query.CountAsync(cancellationToken);

            var items = await query
                .OrderBy(x => x.Name)
                .ThenBy(x => x.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new
                {
                    x.Id,
                    x.Name,
                    x.Code,
                    x.Description,
                    x.CreatedAt,
                    x.UpdatedAt
                })
                .ToListAsync(cancellationToken);

            return Ok(new
            {
                totalItems,
                page,
                pageSize,
                totalPages = (int)Math.Ceiling(
                    totalItems / (double)pageSize),
                items
            });
        }

        // =========================================================
        // GET BY ID
        // =========================================================

        // GET: api/admin/subjects/{id}
        [HttpGet("{id}")]
        [Authorize(Policy = "Permission:Subjects.View")]
        public async Task<IActionResult> GetById(
            string id,
            CancellationToken cancellationToken = default)
        {
            var item = await _context.Subjects
                .AsNoTracking()
                .Where(x => x.Id == id && !x.IsDeleted)
                .Select(x => new
                {
                    x.Id,
                    x.Name,
                    x.Code,
                    x.Description
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (item == null)
            {
                return NotFound(new
                {
                    message = "Không tìm thấy chủ đề."
                });
            }

            return Ok(item);
        }

        // =========================================================
        // CREATE
        // =========================================================

        // POST: api/admin/subjects
        [HttpPost]
        [Authorize(Policy = "Permission:Subjects.Create")]
        public async Task<IActionResult> Create(
            [FromBody] Subject model,
            CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
                return ValidationProblem(ModelState);

            if (string.IsNullOrWhiteSpace(model.Name))
            {
                return BadRequest(new
                {
                    message = "Tên chủ đề không được để trống."
                });
            }

            model.Name = model.Name.Trim();

            model.Code = string.IsNullOrWhiteSpace(model.Code)
                ? null
                : model.Code.Trim();

            model.Description =
                string.IsNullOrWhiteSpace(model.Description)
                    ? null
                    : model.Description.Trim();

            // Kiểm tra tên trùng, không phân biệt hoa thường.
            var normalizedName = model.Name.ToLower();

            var duplicateName = await _context.Subjects
                .AnyAsync(x =>
                    !x.IsDeleted &&
                    x.Name.ToLower() == normalizedName,
                    cancellationToken);

            if (duplicateName)
            {
                return BadRequest(new
                {
                    message = "Tên chủ đề đã tồn tại."
                });
            }

            // Kiểm tra mã trùng.
            if (model.Code != null)
            {
                var normalizedCode = model.Code.ToLower();

                var duplicateCode = await _context.Subjects
                    .AnyAsync(x =>
                        !x.IsDeleted &&
                        x.Code != null &&
                        x.Code.ToLower() == normalizedCode,
                        cancellationToken);

                if (duplicateCode)
                {
                    return BadRequest(new
                    {
                        message = "Mã chủ đề đã tồn tại."
                    });
                }
            }

            // Không tin tưởng ID và thời gian do client gửi lên.
            model.Id = Guid.NewGuid().ToString();
            model.CreatedAt = DateTime.UtcNow;
            model.UpdatedAt = null;
            model.IsDeleted = false;

            _context.Subjects.Add(model);

            await _context.SaveChangesAsync(cancellationToken);

            // Ghi nhật ký sau khi tạo chủ đề thành công.
            await LogSubjectActivityAsync(
                "Create",
                $"Đã tạo chủ đề biên mục \"{model.Name}\".",
                model,
                newValues: new
                {
                    model.Name,
                    model.Code,
                    model.Description
                },
                cancellationToken: cancellationToken);

            return CreatedAtAction(
                nameof(GetById),
                new { id = model.Id },
                new
                {
                    message = "Tạo chủ đề thành công.",
                    model.Id,
                    model.Name,
                    model.Code,
                    model.Description
                });
        }

        // =========================================================
        // UPDATE
        // =========================================================

        // PUT: api/admin/subjects/{id}
        [HttpPut("{id}")]
        [Authorize(Policy = "Permission:Subjects.Edit")]
        public async Task<IActionResult> Update(
            string id,
            [FromBody] Subject model,
            CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
                return ValidationProblem(ModelState);

            if (string.IsNullOrWhiteSpace(model.Name))
            {
                return BadRequest(new
                {
                    message = "Tên chủ đề không được để trống."
                });
            }

            var item = await _context.Subjects
                .FirstOrDefaultAsync(
                    x => x.Id == id && !x.IsDeleted,
                    cancellationToken);

            if (item == null)
            {
                return NotFound(new
                {
                    message = "Không tìm thấy chủ đề."
                });
            }

            var normalizedName = model.Name.Trim();

            var duplicateName = await _context.Subjects
                .AnyAsync(x =>
                    x.Id != id &&
                    !x.IsDeleted &&
                    x.Name.ToLower() == normalizedName.ToLower(),
                    cancellationToken);

            if (duplicateName)
            {
                return BadRequest(new
                {
                    message = "Tên chủ đề đã tồn tại."
                });
            }

            var normalizedCode = string.IsNullOrWhiteSpace(model.Code)
                ? null
                : model.Code.Trim();

            if (normalizedCode != null)
            {
                var duplicateCode = await _context.Subjects
                    .AnyAsync(x =>
                        x.Id != id &&
                        !x.IsDeleted &&
                        x.Code != null &&
                        x.Code.ToLower() == normalizedCode.ToLower(),
                        cancellationToken);

                if (duplicateCode)
                {
                    return BadRequest(new
                    {
                        message = "Mã chủ đề đã tồn tại."
                    });
                }
            }

            // Lưu dữ liệu cũ để phục vụ đối chiếu nhật ký.
            var oldValues = new
            {
                item.Name,
                item.Code,
                item.Description
            };

            // Chỉ cập nhật các trường được phép.
            item.Name = normalizedName;
            item.Code = normalizedCode;
            item.Description =
                string.IsNullOrWhiteSpace(model.Description)
                    ? null
                    : model.Description.Trim();

            item.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);

            // Ghi nhật ký sau khi cập nhật thành công.
            await LogSubjectActivityAsync(
                "Update",
                $"Đã cập nhật thông tin chủ đề biên mục \"{item.Name}\".",
                item,
                oldValues: oldValues,
                newValues: new
                {
                    item.Name,
                    item.Code,
                    item.Description
                },
                cancellationToken: cancellationToken);

            return Ok(new
            {
                message = "Cập nhật chủ đề thành công."
            });
        }

        // =========================================================
        // DELETE - SOFT DELETE
        // =========================================================

        // DELETE: api/admin/subjects/{id}
        [HttpDelete("{id}")]
        [Authorize(Policy = "Permission:Subjects.Delete")]
        public async Task<IActionResult> Delete(
            string id,
            CancellationToken cancellationToken = default)
        {
            var item = await _context.Subjects
                .FirstOrDefaultAsync(
                    x => x.Id == id && !x.IsDeleted,
                    cancellationToken);

            if (item == null)
            {
                return NotFound(new
                {
                    message = "Không tìm thấy chủ đề."
                });
            }

            var oldValues = new
            {
                item.Name,
                item.Code,
                item.Description,
                item.IsDeleted
            };

            // Xóa mềm, không xóa bản ghi khỏi database.
            item.IsDeleted = true;
            item.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);

            // Ghi nhật ký sau khi xóa mềm thành công.
            await LogSubjectActivityAsync(
                "Delete",
                $"Đã chuyển chủ đề biên mục \"{item.Name}\" vào trạng thái đã xóa.",
                item,
                oldValues: oldValues,
                newValues: new
                {
                    item.IsDeleted
                },
                cancellationToken: cancellationToken);

            return Ok(new
            {
                message = "Xóa chủ đề thành công."
            });
        }
    }
}
