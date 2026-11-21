using Microsoft.AspNetCore.Mvc;
using SodaL_coursework.Extensions;
using SodaL_coursework.Services;

namespace SodaL_coursework.Controllers;

public sealed class ComparisonController(ComparisonService comparison) : Controller
{
    [HttpGet, ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        await HttpContext.Session.LoadAsync(cancellationToken);
        return View(await comparison.ReadAsync(ComparisonSession.Read(HttpContext.Session), cancellationToken));
    }

    [HttpPost]
    public async Task<IActionResult> Add(int id, string? returnUrl, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || id <= 0) return BadRequest();
        await HttpContext.Session.LoadAsync(cancellationToken);
        TempData["ComparisonMessage"] = await comparison.AddAsync(HttpContext.Session, id, cancellationToken)
            ?? "Товар додано до порівняння.";
        return returnUrl != null && Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Remove(int id, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || id <= 0) return BadRequest();
        var session = HttpContext.Session;
        await session.LoadAsync(cancellationToken);
        ComparisonSession.Write(session, ComparisonSession.Read(session).Where(productId => productId != id));
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Clear(CancellationToken cancellationToken)
    {
        await HttpContext.Session.LoadAsync(cancellationToken);
        HttpContext.Session.Remove(ComparisonSession.Key);
        return RedirectToAction(nameof(Index));
    }
}
