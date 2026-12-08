using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MotoGarage.Data;
using MotoGarage.Services;

namespace MotoGarage.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = IdentitySeed.Administrator)]
public class BookingsController(IWorkshopSchedule schedule) : Controller
{
    public async Task<IActionResult> Index() => View(await schedule.ListAsync());

    public async Task<IActionResult> Edit(string userId, int id)
    {
        var booking = await schedule.FindAsync(userId, id);
        return booking is null ? NotFound() : View(booking);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(string userId, int id, ScheduleInput input)
    {
        if (ModelState.IsValid)
        {
            var result = await schedule.UpdateAsync(userId, id, input);
            if (result == SaveResult.Saved)
                return RedirectToAction(nameof(Index));
            if (result == SaveResult.NotFound)
                return NotFound();
        }
        var booking = await schedule.FindAsync(userId, id);
        if (booking is null)
            return NotFound();
        ModelState.AddModelError("", "За планиране избери бъдещ час. Проверѝ актуалния статус и опитай отново.");
        return View(booking);
    }
}
