using CatchCast_Mist450.Data;
using CatchCast_Mist450.Models;
using CatchCast_Mist450.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CatchCast_Mist450.Controllers;

// Create, read, update, delete and search fish catches.
public class CatchesController : Controller
{
    private readonly CatchCastContext _db;
    private readonly NoaaService _noaa;
    private readonly ILogger<CatchesController> _log;

    public CatchesController(CatchCastContext db, NoaaService noaa, ILogger<CatchesController> log)
    {
        _db = db;
        _noaa = noaa;
        _log = log;
    }

    // GET: /Catches?searchString=redfish&speciesFilter=&sort=heaviest&releasedOnly=true
    public async Task<IActionResult> Index(string? searchString, string? speciesFilter, string? sort, bool releasedOnly)
    {
        var species = await _db.FishCatches.Select(c => c.Species).Distinct().OrderBy(s => s).ToListAsync();
        var query = _db.FishCatches.AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchString))
        {
            // LIKE is case-insensitive, so "redfish" finds "Redfish".
            var p = $"%{searchString.Trim()}%";
            query = query.Where(c =>
                EF.Functions.Like(c.Species, p) ||
                (c.Bait != null && EF.Functions.Like(c.Bait, p)) ||
                (c.SpotName != null && EF.Functions.Like(c.SpotName, p)) ||
                (c.Notes != null && EF.Functions.Like(c.Notes, p)) ||
                (c.Sky != null && EF.Functions.Like(c.Sky, p)) ||
                (c.TideStage != null && EF.Functions.Like(c.TideStage, p)) ||
                (c.PressureTrend != null && EF.Functions.Like(c.PressureTrend, p)));
        }

        if (!string.IsNullOrEmpty(speciesFilter))
            query = query.Where(c => c.Species == speciesFilter);

        if (releasedOnly)
            query = query.Where(c => c.Released);

        var list = await query.ToListAsync();

        // Sorted in memory (SQLite can't sort some types, and the list is small).
        list = sort switch
        {
            "oldest" => list.OrderBy(c => c.CaughtAt).ToList(),
            "heaviest" => list.OrderByDescending(c => c.WeightLb ?? -1).ToList(),
            "longest" => list.OrderByDescending(c => c.LengthIn ?? -1).ToList(),
            _ => list.OrderByDescending(c => c.CaughtAt).ToList()
        };

        var vm = new CatchListViewModel
        {
            Catches = list,
            SearchString = searchString,
            SpeciesFilter = speciesFilter,
            Sort = sort,
            ReleasedOnly = releasedOnly,
            SpeciesList = new SelectList(species, speciesFilter),
            TotalCount = await _db.FishCatches.CountAsync()
        };
        return View(vm);
    }

    // GET: /Catches/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var fishCatch = await _db.FishCatches.FirstOrDefaultAsync(c => c.Id == id);
        if (fishCatch == null) return NotFound();
        return View(fishCatch);
    }

    // GET: /Catches/Create
    public async Task<IActionResult> Create()
    {
        var now = DateTime.Now;
        await LoadSpotsAsync();
        return View(new FishCatch { CaughtAt = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0) });
    }

    // POST: /Catches/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(FishCatch fishCatch, bool fetchNoaa)
    {
        if (!ModelState.IsValid)
        {
            await LoadSpotsAsync();
            return View(fishCatch);
        }

        if (fetchNoaa) await FillNoaaAsync(fishCatch);

        _db.FishCatches.Add(fishCatch);
        await _db.SaveChangesAsync();
        TempData["Message"] = $"Saved your {fishCatch.Species}. {fishCatch.NoaaSource}";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Catches/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var fishCatch = await _db.FishCatches.FindAsync(id);
        if (fishCatch == null) return NotFound();
        await LoadSpotsAsync();
        return View(fishCatch);
    }

    // POST: /Catches/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, FishCatch fishCatch, bool fetchNoaa)
    {
        if (id != fishCatch.Id) return NotFound();
        if (!ModelState.IsValid)
        {
            await LoadSpotsAsync();
            return View(fishCatch);
        }

        if (fetchNoaa)
        {
            // Clear the old conditions so fresh NOAA values replace them.
            fishCatch.AirTempF = fishCatch.WindMph = fishCatch.PressureInHg = fishCatch.WaterTempF = null;
            fishCatch.PressureTrend = fishCatch.Sky = fishCatch.TideStage = null;
            await FillNoaaAsync(fishCatch);
        }

        try
        {
            _db.Update(fishCatch);
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            if (!await _db.FishCatches.AnyAsync(c => c.Id == id)) return NotFound();
            throw;
        }
        TempData["Message"] = $"Updated your {fishCatch.Species}.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Catches/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var fishCatch = await _db.FishCatches.FirstOrDefaultAsync(c => c.Id == id);
        if (fishCatch == null) return NotFound();
        return View(fishCatch);
    }

    // POST: /Catches/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var fishCatch = await _db.FishCatches.FindAsync(id);
        if (fishCatch != null)
        {
            _db.FishCatches.Remove(fishCatch);
            await _db.SaveChangesAsync();
            TempData["Message"] = $"Deleted the {fishCatch.Species}.";
        }
        return RedirectToAction(nameof(Index));
    }

    private async Task FillNoaaAsync(FishCatch fishCatch)
    {
        try
        {
            await _noaa.FillConditionsAsync(fishCatch);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "NOAA lookup failed");
            fishCatch.NoaaSource = "NOAA lookup failed: " + ex.Message;
        }
    }

    // Spots used before, so the form can fill in coordinates for you.
    private async Task LoadSpotsAsync()
    {
        var rows = await _db.FishCatches
            .Where(c => c.SpotName != null && c.SpotName != "")
            .Select(c => new { c.SpotName, c.Latitude, c.Longitude, c.Freshwater })
            .ToListAsync();

        ViewBag.Spots = rows.GroupBy(r => r.SpotName!)
            .Select(g => new SavedSpot(g.Key, g.First().Latitude, g.First().Longitude, g.First().Freshwater))
            .OrderBy(s => s.Name)
            .ToList();
    }
}
