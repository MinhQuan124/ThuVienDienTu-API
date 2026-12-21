using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;

public class BookNoteCleanupService : IHostedService, IDisposable
{
    private Timer? _timer;
    private readonly IServiceScopeFactory _scopeFactory;

    // ⚙️ cấu hình
    private const int CLEANUP_INTERVAL_HOURS = 24;
    private const int HARD_DELETE_AFTER_DAYS = 30;

    public BookNoteCleanupService(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _timer = new Timer(
            CleanupDeletedNotes,
            null,
            TimeSpan.Zero,
            TimeSpan.FromHours(CLEANUP_INTERVAL_HOURS)
        );

        return Task.CompletedTask;
    }

    private void CleanupDeletedNotes(object? state)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var cutoffDate = DateTime.UtcNow.AddDays(-HARD_DELETE_AFTER_DAYS);

        var notesToDelete = context.BookNotes
            .IgnoreQueryFilters()
            .Where(n =>
                n.IsDeleted &&
                n.UpdatedAt != null &&
                n.UpdatedAt <= cutoffDate
            )
            .ToList();

        if (notesToDelete.Count == 0) return;

        context.BookNotes.RemoveRange(notesToDelete);
        context.SaveChanges();

        Console.WriteLine($"🧹 Cleaned {notesToDelete.Count} old BookNotes");
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _timer?.Change(Timeout.Infinite, 0);
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _timer?.Dispose();
    }
}
