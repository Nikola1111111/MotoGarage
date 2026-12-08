using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MotoGarage.Data;
using MotoGarage.Domain;
using MotoGarage.Services;
using Xunit;

namespace MotoGarage.Tests;

public sealed class ServiceTests : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private AppDb db = null!;
    private CatalogService catalog = null!;
    private MaintenanceService maintenance = null!;

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        db = new AppDb(new DbContextOptionsBuilder<AppDb>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        db.Users.AddRange(new IdentityUser { Id = "first" }, new IdentityUser { Id = "second" });
        await db.SaveChangesAsync();
        catalog = new CatalogService(db);
        maintenance = new MaintenanceService(db, TimeProvider.System);
    }

    public async Task DisposeAsync()
    {
        await db.DisposeAsync();
        await connection.DisposeAsync();
    }

    [Fact]
    public async Task CatalogPagesAreBounded()
    {
        var first = await catalog.BrowseAsync(new GuideFilter(Page: -10));
        var last = await catalog.BrowseAsync(new GuideFilter(Page: int.MaxValue));
        Assert.Equal(9, first.Total);
        Assert.Equal(6, first.Items.Count);
        Assert.Equal(3, last.Items.Count);
        Assert.Equal(2, last.Filter.Page);
        Assert.Empty(first.Items.Select(c => c.Id).Intersect(last.Items.Select(c => c.Id)));
    }

    [Fact]
    public async Task SearchAndFiltersCombine()
    {
        var match = Assert.Single((await catalog.BrowseAsync(new("  Смяна на масло  ", 2, GuideLevel.Intermediate))).Items);
        Assert.Equal("Смяна на масло и филтър", match.Title);
        Assert.Empty((await catalog.BrowseAsync(new("Смяна на масло", 1))).Items);
        Assert.Empty((await catalog.BrowseAsync(new("' OR 1=1"))).Items);
        Assert.Equal(3, (await catalog.CategoriesAsync()).Count);
        Assert.Equal(2, (await catalog.WorkshopsAsync()).Count);
    }

    [Fact]
    public async Task GuideCanBeCreatedEditedAndDeleted()
    {
        var input = ValidInput();
        Assert.Equal(SaveResult.Saved, await catalog.SaveAsync(null, input));
        var guide = Assert.Single((await catalog.BrowseAsync(new("Test guide"))).Items);
        input.Title = "Updated guide";
        Assert.Equal(SaveResult.Saved, await catalog.SaveAsync(guide.Id, input));
        Assert.Equal("Updated guide", (await catalog.DetailsAsync(guide.Id))!.Guide.Title);
        Assert.True(await catalog.DeleteAsync(guide.Id));
        Assert.False(await catalog.DeleteAsync(guide.Id));
        Assert.Null(await catalog.DetailsAsync(guide.Id));
        Assert.Equal(SaveResult.NotFound, await catalog.SaveAsync(guide.Id, input));
    }

    [Fact]
    public async Task InvalidGuideDataIsRejected()
    {
        var input = ValidInput();
        input.Title = " ";
        Assert.Equal(SaveResult.Invalid, await catalog.SaveAsync(null, input));
        input = ValidInput();
        input.WorkshopId = 9999;
        Assert.Equal(SaveResult.Invalid, await catalog.SaveAsync(null, input));
        input = ValidInput();
        input.Cost = 1.001m;
        Assert.Equal(SaveResult.Invalid, await catalog.SaveAsync(null, input));
    }

    [Fact]
    public async Task RequestsValidateDateAndRemainPrivateUntilAdminSchedulesThem()
    {
        Assert.Equal(SaveResult.Invalid, await maintenance.RequestAsync("first", 1, new DateOnly(2000, 1, 1), "Suzuki"));
        Assert.Equal(SaveResult.NotFound, await maintenance.RequestAsync("first", 999, PreferredDate, "Suzuki"));
        Assert.Equal(SaveResult.Invalid, await maintenance.RequestAsync("first", 1, PreferredDate, " "));
        Assert.Equal(SaveResult.Saved, await maintenance.RequestAsync("first", 1, PreferredDate, "Suzuki"));
        Assert.Equal(SaveResult.Invalid, await maintenance.RequestAsync("first", 1, PreferredDate, "Suzuki"));
        Assert.Equal(MaintenanceStatus.Requested, Assert.Single(await maintenance.PlanAsync("first")).Status);
        Assert.Empty(await maintenance.PlanAsync("second"));
        Assert.False(await maintenance.RemoveAsync("second", 1));
        Assert.Single(await maintenance.ListAsync());
        Assert.NotNull(await maintenance.FindAsync("first", 1));
        Assert.True(await maintenance.RemoveAsync("first", 1));
        Assert.Empty(await maintenance.PlanAsync("first"));
    }

    [Fact]
    public async Task ScheduleRequiresFutureTimeAndOrderedTransitions()
    {
        Assert.Equal(SaveResult.NotFound, await maintenance.UpdateAsync("first", 1, new ScheduleInput()));
        await maintenance.RequestAsync("first", 1, PreferredDate, "Suzuki");
        Assert.Equal(SaveResult.Invalid, await maintenance.UpdateAsync("first", 1,
            new ScheduleInput { Status = MaintenanceStatus.Planned, ScheduledAt = new DateTime(2000, 1, 1) }));
        Assert.Equal(SaveResult.Invalid, await maintenance.UpdateAsync("first", 1,
            new ScheduleInput { Status = MaintenanceStatus.Completed, ScheduledAt = Slot }));
        await CompleteBookingAsync();
        var entry = Assert.Single(await maintenance.PlanAsync("first"));
        Assert.Equal(Slot, entry.ScheduledAt);
        Assert.Equal(MaintenanceStatus.Completed, entry.Status);
        Assert.False(await maintenance.RemoveAsync("first", 1));
    }

    [Fact]
    public async Task ReviewsRequireCompletionAndAreUpdatedInPlace()
    {
        var input = new ReviewInput { Rating = 5, Comment = " <script>test</script> " };
        Assert.Equal(SaveResult.NotFound, await maintenance.ReviewAsync("first", 999, input));
        Assert.Equal(SaveResult.Invalid, await maintenance.ReviewAsync("first", 1, input));
        await CompleteBookingAsync();
        Assert.Equal(SaveResult.Saved, await maintenance.ReviewAsync("first", 1, input));
        Assert.Equal("<script>test</script>", Assert.Single((await catalog.DetailsAsync(1))!.Reviews).Comment);
        input.Comment = "Updated comment";
        Assert.Equal(SaveResult.Saved, await maintenance.ReviewAsync("first", 1, input));
        Assert.Equal("Updated comment", Assert.Single((await catalog.DetailsAsync(1))!.Reviews).Comment);
        input.Rating = 0;
        Assert.Equal(SaveResult.Invalid, await maintenance.ReviewAsync("first", 1, input));
    }

    [Fact]
    public async Task DatabaseEnforcesGuideMinutes()
    {
        await Assert.ThrowsAsync<SqliteException>(() =>
            db.Guides.Where(c => c.Id == 1).ExecuteUpdateAsync(s => s.SetProperty(c => c.Minutes, 0)));
    }

    [Fact]
    public async Task OdometerRequiresCompletedMaintenanceAndIsPrivate()
    {
        Assert.Equal(SaveResult.Invalid, await maintenance.RecordOdometerAsync("first", 1, -1));
        await maintenance.RequestAsync("first", 1, PreferredDate, "Suzuki");
        Assert.Equal(SaveResult.Invalid, await maintenance.RecordOdometerAsync("first", 1, 15000));
        await CompleteBookingAsync();
        Assert.Equal(SaveResult.Saved, await maintenance.RecordOdometerAsync("first", 1, 15000));
        Assert.Equal(SaveResult.NotFound, await maintenance.RecordOdometerAsync("second", 1, 20000));
        Assert.Equal(15000, Assert.Single(await maintenance.PlanAsync("first")).OdometerKm);
        Assert.Equal(SaveResult.Saved, await maintenance.RecordOdometerAsync("first", 1, null));
        Assert.Null(Assert.Single(await maintenance.PlanAsync("first")).OdometerKm);
    }

    private static DateOnly PreferredDate => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));
    private static DateTime Slot => PreferredDate.ToDateTime(new TimeOnly(10, 0));

    private async Task CompleteBookingAsync()
    {
        if ((await maintenance.PlanAsync("first")).Count == 0)
            Assert.Equal(SaveResult.Saved, await maintenance.RequestAsync("first", 1, PreferredDate, "Suzuki"));

        foreach (var status in new[] { MaintenanceStatus.Planned, MaintenanceStatus.InProgress, MaintenanceStatus.Completed })
        {
            Assert.Equal(SaveResult.Saved, await maintenance.UpdateAsync("first", 1,
                new ScheduleInput { Status = status, ScheduledAt = Slot }));
        }
    }

    private static GuideInput ValidInput() => new()
    {
        Title = "Test guide", Description = "A description", Minutes = 10, Cost = 9.99m,
        Level = GuideLevel.Beginner, CategoryId = 1, WorkshopId = 1
    };
}
