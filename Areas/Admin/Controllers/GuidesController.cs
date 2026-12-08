using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using MotoGarage.Data;
using MotoGarage.Services;

namespace MotoGarage.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = IdentitySeed.Administrator)]
public class GuidesController(ICatalogService catalog) : Controller
{
    public async Task<IActionResult> Index([FromQuery] GuideFilter filter) =>
        View(await catalog.BrowseAsync(filter));

    public async Task<IActionResult> Edit(int? id)
    {
        var input = new GuideInput { Minutes = 16, Level = Domain.GuideLevel.Beginner };
        if (id is int key)
        {
            var details = await catalog.DetailsAsync(key);
            if (details is null)
                return NotFound();
            var guide = details.Guide;
            input = new GuideInput
            {
                Title = guide.Title, Description = guide.Description, Minutes = guide.Minutes,
                Cost = guide.Cost, Level = guide.Level,
                CategoryId = guide.CategoryId, WorkshopId = guide.WorkshopId
            };
        }
        return await EditorAsync(id, input);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int? id, GuideInput input)
    {
        if (ModelState.IsValid)
        {
            var result = await catalog.SaveAsync(id, input);
            if (result == SaveResult.Saved)
                return RedirectToAction(nameof(Index));
            if (result == SaveResult.NotFound)
                return NotFound();
            ModelState.AddModelError("", "Провери полетата, избраните категория и сервиз и разхода.");
        }
        return await EditorAsync(id, input);
    }

    public async Task<IActionResult> Delete(int id) =>
        await catalog.DetailsAsync(id) is { } details ? View(details.Guide) : NotFound();

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id) =>
        await catalog.DeleteAsync(id) ? RedirectToAction(nameof(Index)) : NotFound();

    private async Task<IActionResult> EditorAsync(int? id, GuideInput input)
    {
        ViewBag.GuideId = id;
        ViewBag.Categories = new SelectList(await catalog.CategoriesAsync(), "Id", "Name");
        ViewBag.Workshops = new SelectList(await catalog.WorkshopsAsync(), "Id", "Name");
        return View("Edit", input);
    }
}
