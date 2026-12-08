using Microsoft.AspNetCore.Mvc;
using MotoGarage.Services;

namespace MotoGarage.Controllers;

public class CatalogController(ICatalogService catalog) : Controller
{
    public async Task<IActionResult> Index([FromQuery] GuideFilter filter)
    {
        ViewBag.Categories = await catalog.CategoriesAsync();
        return View(await catalog.BrowseAsync(filter));
    }

    public async Task<IActionResult> Details(int id) =>
        await catalog.DetailsAsync(id) is { } guide ? View(guide) : NotFound();

    public async Task<IActionResult> Categories() => View(await catalog.CategoriesAsync());
    public async Task<IActionResult> Workshops() => View(await catalog.WorkshopsAsync());
}
