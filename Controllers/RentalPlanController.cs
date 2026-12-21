using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore; 
using ThuVienDienTuApi.Data;

namespace ThuVienDienTuApi.Controllers
{
    [ApiController]
    [Route("api/rental-plans")]
    public class RentalPlanController : ControllerBase
    {
        private readonly AppDbContext _context;

        public RentalPlanController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetPlans()
        {
            var plans = await _context.RentalPlans
                .Where(p => p.IsActive)
                .OrderBy(p => p.SortOrder)
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    p.Coins,
                    Days = p.Days + (p.BonusDays ?? 0)
                })
                .ToListAsync();

            return Ok(plans);
        }
    }
}