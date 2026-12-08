using Microsoft.AspNetCore.Mvc;
using MotoGarage.Services;

namespace MotoGarage.Controllers;

public class HomeController(ICatalogService catalog) : Controller
{
    public async Task<IActionResult> Index()
    {
        var categories = await catalog.CategoriesAsync();
        var featured = await catalog.FeaturedAsync();
        return View(new GarageHome(categories, featured));
    }

    public IActionResult About() => View();
}
