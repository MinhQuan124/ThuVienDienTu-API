using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;

namespace ThuVienDienTuApi.Controllers.Forum
{
    [ApiController]
    [Route("api/forum/categories")]
    public class ForumCategoryController : ControllerBase
    {
        private readonly AppDbContext _context;

        public ForumCategoryController(AppDbContext context)
        {
            _context = context;
        }

        // =============================
        // PUBLIC CATEGORY LIST
        // =============================
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var categories = await _context.ForumCategories
                .AsNoTracking()
                .Where(c => !c.IsDeleted && !c.IsHidden && c.ParentId == null)
                .OrderBy(c => c.Order)
                .Select(c => new
                {
                    c.Id,
                    c.Name,
                    c.Description,
                    c.Order,
                    c.IsLocked,
                    TopicCount = c.Topics.Count(t => !t.IsDeleted)
                })
                .ToListAsync();

            return Ok(categories);
        }

        // =============================
        // CATEGORY TREE
        // =============================
        [HttpGet("tree")]
        public async Task<IActionResult> GetTree()
        {
            var categories = await _context.ForumCategories
                .AsNoTracking()
                .Where(c => !c.IsDeleted && !c.IsHidden)
                .OrderBy(c => c.ParentId)
                .ThenBy(c => c.Order)
                .ToListAsync();

            var tree = categories
                .Where(c => c.ParentId == null)
                .Select(parent => new
                {
                    parent.Id,
                    parent.Name,
                    parent.Description,
                    parent.IsLocked,

                    Children = categories
                        .Where(c => c.ParentId == parent.Id)
                        .Select(child => new
                        {
                            child.Id,
                            child.Name,
                            child.Description,
                            child.IsLocked
                        })
                        .ToList()
                })
                .ToList();

            return Ok(tree);
        }

        // =============================
        // CATEGORY FOR CREATE TOPIC
        // =============================
        [HttpGet("selectable")]
        public async Task<IActionResult> GetSelectable()
        {
            var categories = await _context.ForumCategories
                .AsNoTracking()
                .Where(c =>
                    !c.IsDeleted &&
                    !c.IsHidden &&
                    !c.IsLocked &&
                    c.ParentId != null)
                .OrderBy(c => c.Order)
                .Select(c => new
                {
                    c.Id,
                    c.Name
                })
                .ToListAsync();

            return Ok(categories);
        }
    }
}