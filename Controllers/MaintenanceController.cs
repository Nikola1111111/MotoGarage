using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MotoGarage.Data;
using MotoGarage.Domain;
using MotoGarage.Services;

namespace MotoGarage.Controllers;

[Authorize(Roles = IdentitySeed.User)]
public class MaintenanceController(IMaintenanceService maintenance, ICatalogService catalog) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> Index() => View(await maintenance.PlanAsync(UserId));

    public new async Task<IActionResult> Request(int id)
    {
        if (await catalog.DetailsAsync(id) is not { } details)
            return NotFound();
        ViewBag.Guide = details.Guide;
        return View();
    }

    [HttpPost, ActionName(nameof(Request))]
    public async Task<IActionResult> SubmitRequest(int id, DateOnly? preferredDate, string? motorcycle)
    {
        if (await catalog.DetailsAsync(id) is not { } details)
            return NotFound();
        if (ModelState.IsValid)
        {
            var result = await maintenance.RequestAsync(UserId, id, preferredDate, motorcycle);
            if (result == SaveResult.Saved)
                return RedirectToAction(nameof(Index));
            if (result == SaveResult.NotFound)
                return NotFound();
        }
        ViewBag.Guide = details.Guide;
        ViewBag.PreferredDate = preferredDate;
        ViewBag.Motorcycle = motorcycle;
        ModelState.AddModelError("", "Въведи марка и модел до 100 знака и избери днешна или бъдеща дата. За една задача можеш да имаш една заявка.");
        return View("Request");
    }

    [HttpPost]
    public async Task<IActionResult> RecordOdometer(int id, int? kilometers)
    {
        if (!ModelState.IsValid)
            return BadRequest();
        return await maintenance.RecordOdometerAsync(UserId, id, kilometers) switch
        {
            SaveResult.Saved => RedirectToAction(nameof(Index)),
            SaveResult.NotFound => NotFound(),
            _ => BadRequest()
        };
    }

    [HttpPost]
    public async Task<IActionResult> Remove(int id) =>
        await maintenance.RemoveAsync(UserId, id) ? RedirectToAction(nameof(Index)) : NotFound();

    public async Task<IActionResult> Review(int id)
    {
        if (await catalog.DetailsAsync(id) is null)
            return NotFound();
        ViewBag.GuideId = id;
        return View(new ReviewInput());
    }

    [HttpPost]
    public async Task<IActionResult> Review(int id, ReviewInput input)
    {
        if (ModelState.IsValid)
        {
            var result = await maintenance.ReviewAsync(UserId, id, input);
            if (result == SaveResult.NotFound)
                return NotFound();
            if (result == SaveResult.Saved)
                return RedirectToAction("Details", "Catalog", new { id });
            ModelState.AddModelError("", "Можеш да оставиш оценка след потвърдено завършване от сервиза.");
        }
        ViewBag.GuideId = id;
        return View(input);
    }
}
