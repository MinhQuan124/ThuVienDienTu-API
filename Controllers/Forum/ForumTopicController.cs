using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using ThuVienDienTuApi.Services.Interfaces;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.DTOs.Forum;
using ThuVienDienTuApi.Models.Forum;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;


namespace ThuVienDienTuApi.Controllers.Forum
{
    [ApiController]
    [Route("api/forum/topics")]
    public class ForumTopicController : ControllerBase
    {
        private readonly AppDbContext _context;

        private readonly IMembershipService _membershipService;
        private readonly IActivityLogService _activityLogService;
        private readonly ILogger<ForumTopicController> _logger;

        public ForumTopicController(
            AppDbContext context,
            IMembershipService membershipService,
            IActivityLogService activityLogService,
            ILogger<ForumTopicController> logger)
        {
            _context = context;
            _membershipService = membershipService;
            _activityLogService = activityLogService;
            _logger = logger;
        }

        // ================= GET TOPICS (ALL / BY CATEGORY) =================

        [HttpGet]
        public async Task<IActionResult> GetTopics(
            [FromQuery] string? categoryId,
            int page = 1,
            int pageSize = 20)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 50);

            // Chỉ lấy các danh mục được phép hiển thị công khai.
            var publicCategoryIds = await _context.ForumCategories
                .AsNoTracking()
                .Where(c => !c.IsDeleted && !c.IsHidden)
                .Select(c => c.Id)
                .ToListAsync();

            var query = _context.ForumTopics
                .AsNoTracking()
                .Where(t =>
                    !t.IsDeleted &&
                    publicCategoryIds.Contains(t.CategoryId));

            if (!string.IsNullOrWhiteSpace(categoryId))
            {
                query = query.Where(t => t.CategoryId == categoryId);
            }

            var total = await query.CountAsync();

            var topics = await query
                .OrderByDescending(t => t.IsPinned)
                .ThenByDescending(t => t.CreatedAt)
                .Select(t => new
                {
                    t.Id,
                    t.Title,
                    t.CategoryId,
                    t.BookId,
                    t.Views,

                    ReplyCount = _context.ForumPosts.Count(p =>
                        p.TopicId == t.Id &&
                        !p.IsDeleted &&
                        !p.IsTopicStarter),

                    t.IsPinned,
                    t.CreatedAt,

                    LikeCount = _context.ForumPosts
                        .Where(p =>
                            p.TopicId == t.Id &&
                            p.IsTopicStarter &&
                            !p.IsDeleted)
                        .Select(p => p.LikeCount)
                        .FirstOrDefault(),

                    User = new
                    {
                        t.User.Id,
                        t.User.FullName,
                        t.User.Avatar
                    },

                    Book = t.Book == null ? null : new
                    {
                        t.Book.Id,
                        t.Book.Title,
                        t.Book.Slug,
                        t.Book.Type
                    }
                })
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            return Ok(new
            {
                total,
                page,
                pageSize,

                data = topics.Select(t => new
                {
                    t.Id,
                    t.Title,
                    t.CategoryId,
                    t.BookId,
                    t.Views,
                    t.ReplyCount,
                    t.LikeCount,
                    t.IsPinned,
                    t.CreatedAt,

                    User = new
                    {
                        t.User.Id,
                        t.User.FullName,
                        Avatar = t.User.Avatar != null
                            ? baseUrl + t.User.Avatar
                            : null
                    },

                    t.Book
                })
            });
        }


        // ================= GET TOPIC DETAIL =================
        [HttpGet("{id}")]
        public async Task<IActionResult> GetTopic(string id)
        {
            var topic = await _context.ForumTopics
                .AsNoTracking()
                .Include(t => t.User)
                .Include(t => t.Book)
                .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);

            if (topic == null)
                return NotFound();

            var firstLike = await _context.ForumPosts
                .Where(p =>
                    p.TopicId == topic.Id &&
                    p.IsTopicStarter &&
                    !p.IsDeleted)
                .Select(p => p.LikeCount)
                .FirstOrDefaultAsync();

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            return Ok(new
            {
                topic.Id,
                topic.Title,
                topic.CategoryId,
                topic.BookId,
                topic.Views,
                ReplyCount = await _context.ForumPosts
    .CountAsync(p =>
        p.TopicId == topic.Id &&
        !p.IsDeleted &&
        !p.IsTopicStarter),
                LikeCount = firstLike,
                topic.IsPinned,
                topic.IsLocked,
                topic.CreatedAt,

                User = new
                {
                    topic.User.Id,
                    topic.User.FullName,
                    Avatar = topic.User.Avatar != null
                        ? baseUrl + topic.User.Avatar
                        : null
                },

                Book = topic.Book == null ? null : new
                {
                    topic.Book.Id,
                    topic.Book.Title,
                    topic.Book.Slug,
                    topic.Book.Type
                }
            });
        }

        // ================= CREATE TOPIC =================
        [Authorize]
        [HttpPost]
        public async Task<IActionResult> CreateTopic(CreateTopicDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Title))
                return BadRequest("Title is required");

            if (dto.Title.Length > 150)
                return BadRequest("Title too long");

            if (string.IsNullOrWhiteSpace(dto.CategoryId))
                return BadRequest("CategoryId is required");

            if (string.IsNullOrWhiteSpace(dto.Content))
                return BadRequest("Content is required");

            var userId =
                User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            /*
            ============================
            CHECK LIMIT THEO MEMBERSHIP
            ============================
            */

            var canCreate =
                await _membershipService
                .CanCreateTopic(userId);

            if (!canCreate)
            {
                return BadRequest(
                    "Bạn đã đạt giới hạn số topic trong 7 ngày theo gói hiện tại");
            }

            /*
            ============================
            VALIDATE CATEGORY
            ============================
            */

            var categoryExists =
                await _context.ForumCategories
                .AnyAsync(x =>
                    x.Id == dto.CategoryId);

            if (!categoryExists)
                return BadRequest("Category not found");

            using var tx =
                await _context.Database
                .BeginTransactionAsync();

            /*
            ============================
            CREATE TOPIC
            ============================
            */

            var topic =
                new ForumTopic
                {
                    Id = Guid.NewGuid().ToString(),

                    Title = dto.Title.Trim(),

                    CategoryId = dto.CategoryId,

                    UserId = userId,

                    BookId = dto.BookId,

                    CreatedAt = DateTime.UtcNow,

                    Views = 0,

                    ReplyCount = 0,

                    LikeCount = 0,

                    IsLocked = false,

                    IsDeleted = false
                };

            _context.ForumTopics.Add(topic);

            await _context.SaveChangesAsync();

            /*
            ============================
            CREATE FIRST POST
            ============================
            */

            var post =
                new ForumPost
                {
                    Id = Guid.NewGuid().ToString(),

                    TopicId = topic.Id,

                    UserId = userId,

                    Content = dto.Content.Trim(),

                    CreatedAt = DateTime.UtcNow,

                    IsTopicStarter = true,

                    IsDeleted = false
                };

            _context.ForumPosts.Add(post);

            await _context.SaveChangesAsync();

            await tx.CommitAsync();

            await TryLogActivityAsync(
                action: "Create",
                description: $"Người dùng tạo chủ đề diễn đàn: {topic.Title}",
                entityId: topic.Id,
                entityName: topic.Title,
                newValues: new
                {
                    topic.Id,
                    topic.Title,
                    topic.CategoryId,
                    topic.BookId,
                    topic.UserId,
                    ContentLength = post.Content?.Length ?? 0,
                    topic.CreatedAt
                });

            return Ok(new
            {
                topic.Id,
                topic.Title,
                topic.CategoryId,
                topic.BookId,
                topic.CreatedAt
            });
        }

        // ================= UPDATE TOPIC =================
        [Authorize]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateTopic(string id, UpdateTopicDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var topic = await _context.ForumTopics
                .Include(t => t.Posts)
                .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);

            if (topic == null)
                return NotFound();

            // ⭐ topic bị khóa
            if (topic.IsLocked)
                return BadRequest("Topic is locked");

            if (topic.UserId != userId)
                return Forbid();

            if (string.IsNullOrWhiteSpace(dto.Title))
                return BadRequest("Title is required");

            var oldTitle = topic.Title;
            var firstPost = topic.Posts
                .Where(p => !p.IsDeleted)
                .OrderBy(p => p.CreatedAt)
                .FirstOrDefault();
            var oldValues = new
            {
                topic.Id,
                Title = oldTitle,
                ContentLength = firstPost?.Content?.Length ?? 0,
                topic.CategoryId,
                topic.BookId
            };

            topic.Title = dto.Title.Trim();

            // sửa bài viết đầu tiên
            if (!string.IsNullOrWhiteSpace(dto.Content))
            {
                if (firstPost != null)
                {
                    firstPost.Content = dto.Content.Trim();
                    firstPost.UpdatedAt = DateTime.UtcNow;
                }
            }

            await _context.SaveChangesAsync();

            await TryLogActivityAsync(
                action: "Update",
                description: $"Người dùng cập nhật chủ đề diễn đàn: {topic.Title}",
                entityId: topic.Id,
                entityName: topic.Title,
                oldValues: oldValues,
                newValues: new
                {
                    topic.Id,
                    topic.Title,
                    ContentLength = firstPost?.Content?.Length ?? 0,
                    topic.CategoryId,
                    topic.BookId
                });

            return Ok();
        }

        // ================= DELETE TOPIC =================
        [Authorize]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteTopic(string id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var topic = await _context.ForumTopics
                .Include(t => t.Posts)
                .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);

            if (topic == null)
                return NotFound();

            // ⭐ topic bị khóa
            if (topic.IsLocked)
                return BadRequest("Topic is locked");

            if (topic.UserId != userId)
                return Forbid();

            var oldValues = new
            {
                topic.Id,
                topic.Title,
                topic.CategoryId,
                topic.BookId,
                topic.IsDeleted,
                PostCount = topic.Posts.Count(p => !p.IsDeleted)
            };

            topic.IsDeleted = true;

            foreach (var post in topic.Posts)
                post.IsDeleted = true;

            await _context.SaveChangesAsync();

            await TryLogActivityAsync(
                action: "Delete",
                description: $"Người dùng xóa chủ đề diễn đàn: {topic.Title}",
                entityId: topic.Id,
                entityName: topic.Title,
                oldValues: oldValues,
                newValues: new
                {
                    topic.Id,
                    topic.Title,
                    topic.IsDeleted,
                    DeletedPostCount = topic.Posts.Count
                });

            return Ok();
        }


        // ================= GET TOPICS BY BOOK =================
        [HttpGet("by-book/{bookId}")]
        public async Task<IActionResult> GetByBook(string bookId)
        {
            var topics = await _context.ForumTopics
                .AsNoTracking()
                .Where(t => t.BookId == bookId && !t.IsDeleted)
                .Include(t => t.User)
                .OrderByDescending(t => t.CreatedAt)
                .Take(20)
                .ToListAsync();

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            return Ok(topics.Select(t => new
            {
                t.Id,
                t.Title,
                t.BookId,
                t.Views,
                ReplyCount = _context.ForumPosts
    .Count(p =>
        p.TopicId == t.Id &&
        !p.IsDeleted &&
        !p.IsTopicStarter),
                t.CreatedAt,

                User = new
                {
                    t.User.Id,
                    t.User.FullName,
                    Avatar = t.User.Avatar != null
        ? baseUrl + t.User.Avatar
        : null
                }
            }));
        }

        // ================= SUGGEST (REALTIME SEARCH) =================
        [HttpGet("suggest")]
        public async Task<IActionResult> Suggest(string q, int limit = 5)
        {
            if (string.IsNullOrWhiteSpace(q))
                return Ok(new List<object>());

            q = q.Trim();
            limit = Math.Clamp(limit, 1, 10);

            var topics = await _context.ForumTopics
                .AsNoTracking()
                .Where(t => !t.IsDeleted &&
                            EF.Functions.Like(t.Title, $"%{q}%"))
                .OrderByDescending(t =>
                    (t.IsPinned ? 100 : 0) +
                    t.ReplyCount * 3 +
                    t.Views * 0.1)
                .Take(limit)
                .Select(t => new
                {
                    TopicId = t.Id,
                    t.Title,
                    UserId = t.User.Id,
                    t.User.FullName,
                    t.User.Avatar
                })
                .ToListAsync();

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            return Ok(topics.Select(t => new
            {
                Id = t.TopicId,
                t.Title,
                User = new
                {
                    Id = t.UserId,
                    t.FullName,
                    Avatar = t.Avatar != null
                        ? baseUrl + t.Avatar
                        : null
                }
            }));
        }

        // ================= SEARCH =================
        [HttpGet("search")]
        public async Task<IActionResult> Search(
 string q,
 int page = 1,
 int pageSize = 20)
        {
            if (string.IsNullOrWhiteSpace(q))
                return BadRequest("Query is required");

            pageSize = Math.Clamp(pageSize, 1, 50);

            q = q.Trim();

            var query = _context.ForumTopics
                .AsNoTracking()
                .Where(t => !t.IsDeleted &&
                    (
                        EF.Functions.Like(t.Title, $"%{q}%") ||
                        EF.Functions.Like(t.User.FullName, $"%{q}%") ||
                        (t.Book != null && EF.Functions.Like(t.Book.Title, $"%{q}%"))
                    ))
                .Include(t => t.User)
                .Include(t => t.Book)
                .OrderByDescending(t =>
                    (t.IsPinned ? 100 : 0) +
                    t.ReplyCount * 3 +
                    t.LikeCount * 2 +
                    t.Views * 0.1);

            var total = await query.CountAsync();

            var results = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            return Ok(new
            {
                total,
                page,
                pageSize,
                data = results.Select(t => new
                {
                    t.Id,
                    t.Title,
                    t.CategoryId,
                    t.BookId,
                    t.Views,
                    t.ReplyCount,
                    t.CreatedAt,

                    User = new
                    {
                        t.User.Id,
                        t.User.FullName,
                        Avatar = t.User.Avatar != null
                            ? baseUrl + t.User.Avatar
                            : null
                    },

                    Book = t.Book == null ? null : new
                    {
                        t.Book.Id,
                        t.Book.Title,
                        t.Book.Slug,
                        t.Book.Type
                    }
                })
            });
        }


        // ================= HOT TOPICS =================
        [HttpGet("hot")]
        public async Task<IActionResult> GetHotTopics(int limit = 10)
        {
            limit = Math.Clamp(limit, 1, 50);

            var topics = await _context.ForumTopics
                .AsNoTracking()
                .Where(t => !t.IsDeleted)
                .OrderByDescending(t =>
                    t.Views +
                    _context.ForumPosts.Count(p =>
                        p.TopicId == t.Id &&
                        !p.IsDeleted &&
                        !p.IsTopicStarter) * 3)
                .Take(limit)
                .Select(t => new
                {
                    t.Id,
                    t.Title,
                    t.CategoryId,
                    t.BookId,
                    t.Views,
                    t.CreatedAt,

                    ReplyCount = _context.ForumPosts.Count(p =>
                        p.TopicId == t.Id &&
                        !p.IsDeleted &&
                        !p.IsTopicStarter),

                    LikeCount = _context.ForumPosts
                        .Where(p =>
                            p.TopicId == t.Id &&
                            p.IsTopicStarter &&
                            !p.IsDeleted)
                        .Select(p => p.LikeCount)
                        .FirstOrDefault(),

                    User = new
                    {
                        t.User.Id,
                        t.User.FullName,
                        t.User.Avatar
                    }
                })
                .ToListAsync();

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            return Ok(topics.Select(t => new
            {
                t.Id,
                t.Title,
                t.CategoryId,
                t.BookId,
                t.Views,
                t.ReplyCount,
                t.LikeCount,
                t.CreatedAt,

                User = new
                {
                    t.User.Id,
                    t.User.FullName,
                    Avatar = t.User.Avatar != null
                        ? baseUrl + t.User.Avatar
                        : null
                }
            }));
        }

        // ================= ADD VIEW =================
        [HttpPost("{id}/view")]
        public async Task<IActionResult> AddView(string id)
        {
            var affected = await _context.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE ForumTopics
                SET Views = Views + 1
                WHERE Id = {id}");

            if (affected == 0)
                return NotFound();

            return Ok();
        }

        private async Task TryLogActivityAsync(
            string action,
            string description,
            string? entityId = null,
            string? entityName = null,
            object? oldValues = null,
            object? newValues = null)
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
                    Module = "Forum",
                    Description = description,
                    EntityType = "ForumTopic",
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
                    "Không thể ghi ActivityLog cho ForumTopic. Action: {Action}, EntityId: {EntityId}",
                    action, entityId);
            }
        }
    }
}