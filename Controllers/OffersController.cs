using CatchCast_Mist450.Data;
using CatchCast_Mist450.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CatchCast_Mist450.Controllers;

// Partner listings: local businesses whose ads appear when the weather matches their trigger.
public class OffersController : Controller
{
    private readonly CatchCastContext _db;

    public OffersController(CatchCastContext db)
    {
        _db = db;
    }

    // GET: /Offers?searchString=bait
    public async Task<IActionResult> Index(string? searchString)
    {
        var query = _db.Offers.AsQueryable();
        if (!string.IsNullOrWhiteSpace(searchString))
        {
            var p = $"%{searchString.Trim()}%";
            query = query.Where(o => EF.Functions.Like(o.Business, p) || EF.Functions.Like(o.Title, p) ||
                                     (o.Category != null && EF.Functions.Like(o.Category, p)));
        }
        ViewData["SearchString"] = searchString;
        var list = await query.ToListAsync();
        return View(list.OrderBy(o => o.Business).ToList());
    }

    // GET: /Offers/Create
    public IActionResult Create()
    {
        return View(new Offer());
    }

    // POST: /Offers/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Offer offer)
    {
        if (!ModelState.IsValid) return View(offer);
        _db.Offers.Add(offer);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    // GET: /Offers/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var offer = await _db.Offers.FindAsync(id);
        if (offer == null) return NotFound();
        return View(offer);
    }

    // POST: /Offers/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Offer offer)
    {
        if (id != offer.Id) return NotFound();
        if (!ModelState.IsValid) return View(offer);
        _db.Update(offer);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    // GET: /Offers/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var offer = await _db.Offers.FirstOrDefaultAsync(o => o.Id == id);
        if (offer == null) return NotFound();
        return View(offer);
    }

    // POST: /Offers/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var offer = await _db.Offers.FindAsync(id);
        if (offer != null)
        {
            _db.Offers.Remove(offer);
            await _db.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index));
    }
}
