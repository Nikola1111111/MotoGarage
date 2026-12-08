using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MotoGarage.Data;
using MotoGarage.Domain;

namespace MotoGarage.Services;

public interface IMaintenanceService
{
    Task<List<MaintenanceEntry>> PlanAsync(string userId);
    Task<SaveResult> RequestAsync(string userId, int guideId, DateOnly? preferredDate, string? motorcycle);
    Task<SaveResult> RecordOdometerAsync(string userId, int guideId, int? kilometers);
    Task<bool> RemoveAsync(string userId, int guideId);
    Task<SaveResult> ReviewAsync(string userId, int guideId, ReviewInput input);
}

public interface IWorkshopSchedule
{
    Task<List<WorkshopBooking>> ListAsync();
    Task<WorkshopBooking?> FindAsync(string userId, int guideId);
    Task<SaveResult> UpdateAsync(string userId, int guideId, ScheduleInput input);
}

public class MaintenanceService(AppDb db, TimeProvider clock) : IMaintenanceService, IWorkshopSchedule
{
    public Task<List<MaintenanceEntry>> PlanAsync(string userId) =>
        db.MaintenanceEntries.AsNoTracking().Where(e => e.UserId == userId)
            .Include(e => e.Guide).OrderBy(e => e.Status).ThenBy(e => e.Guide.Title).ToListAsync();

    public async Task<SaveResult> RequestAsync(string userId, int guideId, DateOnly? preferredDate, string? motorcycle)
    {
        if (preferredDate is not DateOnly date || date < DateOnly.FromDateTime(WorkshopNow)
            || string.IsNullOrWhiteSpace(motorcycle) || motorcycle.Length > 100)
            return SaveResult.Invalid;
        if (!await db.Guides.AnyAsync(g => g.Id == guideId))
            return SaveResult.NotFound;
        if (await db.MaintenanceEntries.AnyAsync(e => e.UserId == userId && e.GuideId == guideId))
            return SaveResult.Invalid;

        var entry = new MaintenanceEntry
        {
            UserId = userId, GuideId = guideId, Status = MaintenanceStatus.Requested,
            PreferredDate = date, Motorcycle = motorcycle.Trim()
        };
        db.MaintenanceEntries.Add(entry);
        return await CommitAsync(entry);
    }

    private IQueryable<WorkshopBooking> Bookings(IQueryable<MaintenanceEntry> entries) =>
        from entry in entries.AsNoTracking().Include(e => e.Guide)
        join user in db.Users on entry.UserId equals user.Id
        select new WorkshopBooking(entry, user.Email ?? user.UserName ?? "");

    public Task<List<WorkshopBooking>> ListAsync() =>
        Bookings(db.MaintenanceEntries.OrderByDescending(e => e.Status == MaintenanceStatus.Requested)
            .ThenBy(e => e.ScheduledAt).ThenBy(e => e.GuideId).ThenBy(e => e.UserId)).ToListAsync();

    public Task<WorkshopBooking?> FindAsync(string userId, int guideId) =>
        Bookings(db.MaintenanceEntries.Where(e => e.UserId == userId && e.GuideId == guideId))
            .SingleOrDefaultAsync();

    public async Task<SaveResult> UpdateAsync(string userId, int guideId, ScheduleInput input)
    {
        var entry = await db.MaintenanceEntries.SingleOrDefaultAsync(e => e.UserId == userId && e.GuideId == guideId);
        if (entry is null)
            return SaveResult.NotFound;

        var allowed = (entry.Status, input.Status) switch
        {
            (_, MaintenanceStatus.Planned) when entry.ScheduledAt is null || entry.Status == MaintenanceStatus.Planned =>
                input.ScheduledAt > WorkshopNow,
            (MaintenanceStatus.Planned, MaintenanceStatus.InProgress) =>
                entry.ScheduledAt.HasValue && input.ScheduledAt == entry.ScheduledAt,
            (MaintenanceStatus.InProgress, MaintenanceStatus.Completed) =>
                entry.ScheduledAt.HasValue && input.ScheduledAt == entry.ScheduledAt,
            _ => false
        };

        if (!allowed)
            return SaveResult.Invalid;

        var updated = await db.MaintenanceEntries
            .Where(e => e.UserId == userId && e.GuideId == guideId &&
                e.Status == entry.Status && e.ScheduledAt == entry.ScheduledAt)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(e => e.Status, input.Status)
                .SetProperty(e => e.ScheduledAt, input.ScheduledAt));
        db.Entry(entry).State = EntityState.Detached;
        return updated == 1 ? SaveResult.Saved : SaveResult.Invalid;
    }

    private DateTime WorkshopNow =>
        TimeZoneInfo.ConvertTime(clock.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Europe/Sofia")).DateTime;

    public async Task<SaveResult> RecordOdometerAsync(string userId, int guideId, int? kilometers)
    {
        if (kilometers is < 0 or > 1_000_000)
            return SaveResult.Invalid;
        var entry = await db.MaintenanceEntries.SingleOrDefaultAsync(e => e.UserId == userId && e.GuideId == guideId);
        if (entry is null)
            return SaveResult.NotFound;
        if (!entry.CanReview)
            return SaveResult.Invalid;

        entry.OdometerKm = kilometers;
        return await CommitAsync(entry);
    }

    public async Task<bool> RemoveAsync(string userId, int guideId) =>
        await db.MaintenanceEntries.Where(e => e.UserId == userId && e.GuideId == guideId && e.Status == MaintenanceStatus.Requested)
            .ExecuteDeleteAsync() == 1;

    public async Task<SaveResult> ReviewAsync(string userId, int guideId, ReviewInput input)
    {
        if (input.Rating is < 1 or > 5 || string.IsNullOrWhiteSpace(input.Comment) || input.Comment.Length > 500)
            return SaveResult.Invalid;
        if (!await db.Guides.AnyAsync(c => c.Id == guideId))
            return SaveResult.NotFound;
        var entry = await db.MaintenanceEntries.SingleOrDefaultAsync(e => e.UserId == userId && e.GuideId == guideId);
        if (entry?.CanReview != true)
            return SaveResult.Invalid;

        var review = await db.Reviews.SingleOrDefaultAsync(r => r.UserId == userId && r.GuideId == guideId);
        if (review is null)
        {
            review = new Review { UserId = userId, GuideId = guideId };
            db.Reviews.Add(review);
        }
        review.Rating = input.Rating;
        review.Comment = input.Comment.Trim();
        return await CommitAsync(review);
    }

    private async Task<SaveResult> CommitAsync(object entity)
    {
        try
        {
            await db.SaveChangesAsync();
            return SaveResult.Saved;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.Entry(entity).State = EntityState.Detached;
            return SaveResult.NotFound;
        }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 or 2627 or 547 })
        {
            db.Entry(entity).State = EntityState.Detached;
            return SaveResult.Invalid;
        }
    }
}
