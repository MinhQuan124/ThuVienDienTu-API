using Microsoft.AspNetCore.Mvc;
using ThuVienDienTuApi.Data;
using ClosedXML.Excel;
using ThuVienDienTuApi.Controllers.Admin;
using System.IO;
using System.Linq;

public class StatisticsController : StaffBaseController
{
    private readonly AppDbContext _context;

    public StatisticsController(AppDbContext context)
    {
        _context = context;
    }

    // ================= INDEX =================
    public IActionResult Index(
        string range = "month",
        DateTime? from = null,
        DateTime? to = null,
        string tab = "overview"
    )
    {
        var query = _context.Statistics.AsQueryable();

        if (from.HasValue)
            query = query.Where(x => x.StatDate >= from.Value.Date);

        if (to.HasValue)
            query = query.Where(x => x.StatDate <= to.Value.Date);

        // ===== OVERVIEW =====
        ViewBag.TotalViews = query.Sum(x => (int?)x.TotalPageViews) ?? 0;
        ViewBag.TotalBorrow = query.Sum(x => (int?)x.BorrowCount) ?? 0;

        var latest = query
            .OrderByDescending(x => x.StatDate)
            .FirstOrDefault();

        ViewBag.TotalUsers = latest?.TotalUsers ?? 0;
        ViewBag.CardCount = latest?.CardCount ?? 0;
        ViewBag.ActiveMembers = latest?.ActiveMembers ?? 0;
        ViewBag.AvgSessionMinutes = latest?.AvgSessionMinutes ?? 60;

        ViewBag.NewDigitalBooks = latest?.NewDigitalBooks ?? 0;
        ViewBag.DamagedBooks = latest?.DamagedBooks ?? 0;
        ViewBag.OverdueBooks = latest?.OverdueBooks ?? 0;
        ViewBag.TotalBooks = latest?.TotalBooks ?? 306;
        ViewBag.RevenueFromRent = latest?.RevenueFromRent ?? 0;
        ViewBag.RevenueFromCard = latest?.RevenueFromCard ?? 0;
        ViewBag.TotalRevenue = latest?.TotalRevenue ?? 0;


        ViewBag.TotalRevenue = 0;

        // ===== CHART =====
        if (range == "day")
        {
            var data = query.OrderBy(x => x.StatDate).ToList();
            if (data.Count > 31)
                data = data.Skip(data.Count - 31).ToList();

            ViewBag.ViewLabels = data.Select(x => x.StatDate.ToString("dd/MM")).ToList();
            ViewBag.PageViewValues = data.Select(x => x.TotalPageViews).ToList();
            ViewBag.BorrowValues = data.Select(x => x.BorrowCount).ToList();
        }
        else
        {
            var data = query
                .GroupBy(x => new { x.StatDate.Year, x.StatDate.Month })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    PageViews = g.Sum(x => x.TotalPageViews),
                    Borrow = g.Sum(x => x.BorrowCount)
                })
                .OrderBy(x => x.Year)
                .ThenBy(x => x.Month)
                .ToList();

            ViewBag.ViewLabels = data.Select(x => $"{x.Month:D2}/{x.Year}").ToList();
            ViewBag.PageViewValues = data.Select(x => x.PageViews).ToList();
            ViewBag.BorrowValues = data.Select(x => x.Borrow).ToList();
        }

        ViewBag.Range = range;
        ViewBag.From = from?.ToString("yyyy-MM-dd");
        ViewBag.To = to?.ToString("yyyy-MM-dd");
        ViewBag.Tab = tab;

        return View();
    }

    // ================= EXPORT EXCEL =================
    [HttpGet]
    public IActionResult ExportExcel(DateTime? from = null, DateTime? to = null)
    {
        var query = _context.Statistics.AsQueryable();

        // mặc định từ 01/2024
        if (!from.HasValue)
            from = new DateTime(2024, 1, 1);

        if (from.HasValue)
            query = query.Where(x => x.StatDate >= from.Value.Date);

        if (to.HasValue)
            query = query.Where(x => x.StatDate <= to.Value.Date);

        var data = query
            .GroupBy(x => new { x.StatDate.Year, x.StatDate.Month })
            .Select(g => new
            {
                g.Key.Year,
                g.Key.Month,

                PageViews = g.Sum(x => x.TotalPageViews),
                Borrow = g.Sum(x => x.BorrowCount),
                Rent = g.Sum(x => x.RentCount),

                Users = g.Max(x => x.TotalUsers),
                Cards = g.Max(x => x.CardCount),
                Active = g.Max(x => x.ActiveMembers),
                AvgSession = g.Max(x => x.AvgSessionMinutes),

                NewBooks = g.Sum(x => x.NewDigitalBooks),
                Damaged = g.Sum(x => x.DamagedBooks),
                Overdue = g.Sum(x => x.OverdueBooks),

                TotalBooks = g.Max(x => x.TotalBooks),

                RevenueRent = g.Sum(x => x.RevenueFromRent),
                RevenueCard = g.Sum(x => x.RevenueFromCard),
                RevenueTotal = g.Sum(x => x.TotalRevenue)
            })
            .OrderBy(x => x.Year)
            .ThenBy(x => x.Month)
            .ToList();

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("ThongKeThuVien");

        // ===== HEADER =====
        string[] headers = {
            "Tháng", "Lượt truy cập", "Lượt mượn", "Lượt thuê",
            "Tổng người dùng", "Thành viên hoạt động", "Số thẻ",
            "TG phiên (phút)", "Sách số mới", "Sách hỏng", "Sách quá hạn",
            "Tổng sách", "DT thuê sách", "DT mở thẻ", "Tổng doanh thu"
        };

        for (int i = 0; i < headers.Length; i++)
            ws.Cell(1, i + 1).Value = headers[i];

        ws.Range(1, 1, 1, headers.Length).Style.Font.Bold = true;
        ws.Range(1, 1, 1, headers.Length).Style.Fill.BackgroundColor = XLColor.LightGray;

        // ===== DATA =====
        int row = 2;
        foreach (var x in data)
        {
            ws.Cell(row, 1).Value = $"{x.Month:D2}/{x.Year}";
            ws.Cell(row, 2).Value = x.PageViews;
            ws.Cell(row, 3).Value = x.Borrow;
            ws.Cell(row, 4).Value = x.Rent;
            ws.Cell(row, 5).Value = x.Users;
            ws.Cell(row, 6).Value = x.Active;
            ws.Cell(row, 7).Value = x.Cards;
            ws.Cell(row, 8).Value = x.AvgSession;
            ws.Cell(row, 9).Value = x.NewBooks;
            ws.Cell(row, 10).Value = x.Damaged;
            ws.Cell(row, 11).Value = x.Overdue;
            ws.Cell(row, 12).Value = x.TotalBooks;
            ws.Cell(row, 13).Value = x.RevenueRent;
            ws.Cell(row, 14).Value = x.RevenueCard;
            ws.Cell(row, 15).Value = x.RevenueTotal;
            row++;
        }

        // ===== TOTAL ROW =====
        ws.Cell(row, 1).Value = "TỔNG";
        ws.Cell(row, 2).FormulaA1 = $"SUM(B2:B{row - 1})";
        ws.Cell(row, 3).FormulaA1 = $"SUM(C2:C{row - 1})";
        ws.Cell(row, 4).FormulaA1 = $"SUM(D2:D{row - 1})";
        ws.Cell(row, 13).FormulaA1 = $"SUM(M2:M{row - 1})";
        ws.Cell(row, 14).FormulaA1 = $"SUM(N2:N{row - 1})";
        ws.Cell(row, 15).FormulaA1 = $"SUM(O2:O{row - 1})";

        ws.Range(row, 1, row, 15).Style.Font.Bold = true;

        ws.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        wb.SaveAs(stream);
        stream.Position = 0;

        return File(
            stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"ThongKeThuVien_{DateTime.Now:yyyyMMddHHmmss}.xlsx"
        );
    }
}
