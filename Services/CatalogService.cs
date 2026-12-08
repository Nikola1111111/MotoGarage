using Microsoft.EntityFrameworkCore;
using MotoGarage.Data;
using MotoGarage.Domain;

namespace MotoGarage.Services;

public interface ICatalogService
{
    Task<CatalogPage> BrowseAsync(GuideFilter filter);
    Task<GuideDetails?> DetailsAsync(int id);
    Task<List<Category>> CategoriesAsync();
    Task<List<Guide>> FeaturedAsync();
    Task<List<Workshop>> WorkshopsAsync();
    Task<SaveResult> SaveAsync(int? id, GuideInput input);
    Task<bool> DeleteAsync(int id);
}

public class CatalogService(AppDb db) : ICatalogService
{
    private const int PageSize = 6;

    public async Task<CatalogPage> BrowseAsync(GuideFilter filter)
    {
        var term = filter.Query?.Trim() ?? "";
        if (term.Length > 120)
            term = term[..120];
        var query = db.Guides.AsNoTracking().Include(c => c.Category).Include(c => c.Workshop)
            .Where(c => term == "" || c.Title.Contains(term) || c.Description.Contains(term));
        if (filter.CategoryId is > 0)
            query = query.Where(c => c.CategoryId == filter.CategoryId);
        if (filter.Level is GuideLevel level && Enum.IsDefined(level))
            query = query.Where(c => c.Level == level);
        var total = await query.CountAsync();
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        var page = Math.Clamp(filter.Page, 1, pages);
        var items = await query.OrderBy(c => c.Title).ThenBy(c => c.Id)
            .Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();
        return new CatalogPage(items, filter with { Query = term, Page = page }, total, pages);
    }

    public async Task<GuideDetails?> DetailsAsync(int id)
    {
        var guide = await db.Guides.AsNoTracking().Include(c => c.Category).Include(c => c.Workshop)
            .SingleOrDefaultAsync(c => c.Id == id);
        if (guide is null)
            return null;
        var reviews = await db.Reviews.AsNoTracking().Where(r => r.GuideId == id)
            .OrderByDescending(r => r.Rating).ThenBy(r => r.UserId).ToListAsync();
        return new GuideDetails(guide, reviews);
    }

    public Task<List<Guide>> FeaturedAsync() =>
        db.Guides.AsNoTracking().Include(guide => guide.Category).Include(guide => guide.Workshop)
            .OrderByDescending(guide => db.Reviews.Count(review => review.GuideId == guide.Id))
            .ThenBy(guide => guide.Id).Take(3).ToListAsync();

    public Task<List<Category>> CategoriesAsync() =>
        db.Categories.AsNoTracking().OrderBy(c => c.Name).ToListAsync();

    public Task<List<Workshop>> WorkshopsAsync() =>
        db.Workshops.AsNoTracking().OrderBy(p => p.Name).ToListAsync();

    public async Task<SaveResult> SaveAsync(int? id, GuideInput input)
    {
        if (!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(input,
                new System.ComponentModel.DataAnnotations.ValidationContext(input), null, true)
            || decimal.Round(input.Cost, 2) != input.Cost
            || !await db.Categories.AnyAsync(c => c.Id == input.CategoryId)
            || !await db.Workshops.AnyAsync(p => p.Id == input.WorkshopId))
            return SaveResult.Invalid;

        var guide = id is int key ? await db.Guides.SingleOrDefaultAsync(c => c.Id == key) : new Guide();
        if (guide is null)
            return SaveResult.NotFound;
        guide.Title = input.Title.Trim();
        guide.Description = input.Description.Trim();
        guide.Minutes = input.Minutes;
        guide.Cost = input.Cost;
        guide.Level = input.Level;
        guide.CategoryId = input.CategoryId;
        guide.WorkshopId = input.WorkshopId;
        if (id is null)
            db.Guides.Add(guide);
        try
        {
            await db.SaveChangesAsync();
            return SaveResult.Saved;
        }
        catch (DbUpdateConcurrencyException)
        {
            return SaveResult.NotFound;
        }
    }

    public async Task<bool> DeleteAsync(int id) =>
        await db.Guides.Where(c => c.Id == id).ExecuteDeleteAsync() == 1;
}
