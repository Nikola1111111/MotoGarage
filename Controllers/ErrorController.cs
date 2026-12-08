using Microsoft.AspNetCore.Mvc;

namespace MotoGarage.Controllers;

[IgnoreAntiforgeryToken]
public class ErrorController : Controller
{
    [Route("Error/{statusCode:int}")]
    public IActionResult Index(int statusCode)
    {
        Response.StatusCode = statusCode is >= 400 and <= 599 ? statusCode : 404;
        return View(Response.StatusCode switch { 500 => "ServerError", 404 => "NotFound", _ => "RequestError" });
    }
}
