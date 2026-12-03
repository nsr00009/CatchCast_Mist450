using CatchCast_Mist450.Data;
using CatchCast_Mist450.Models;
using CatchCast_Mist450.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CatchCast_Mist450.Controllers;

// Finds patterns between your catches and the NOAA conditions saved with them.
public class InsightsController : Controller
{
    private readonly CatchCastContext _db;

    public InsightsController(CatchCastContext db)
    {
        _db = db;
    }

    // GET: /Insights?species=Redfish
    public async Task<IActionResult> Index(string? species)
    {
        var all = await _db.FishCatches.ToListAsync();
        var list = string.IsNullOrEmpty(species) ? all : all.Where(c => c.Species == species).ToList();

        var vm = new InsightsViewModel
        {
            Species = species,
            SpeciesList = new SelectList(all.Select(c => c.Species).Distinct().OrderBy(s => s), species),
            Total = list.Count
        };

        vm.Groups.Add(Make("Barometer trend", list, c => c.PressureTrend));
        vm.Groups.Add(Make("Tide stage", list, c => c.TideStage));
        vm.Groups.Add(Make("Time of day", list, c => TimeOfDay(c.CaughtAt)));
        vm.Groups.Add(Make("Water temperature", list, c => c.WaterTempF is double t ? WaterBand(t) : null));
        vm.Groups.Add(Make("Wind", list, c => c.WindMph is double w ? FishingAdvisor.WindBand(w) : null));
        vm.Groups.Add(Make("Bait / lure", list, c => c.Bait));
        vm.Groups.Add(Make("Spot", list, c => c.SpotName));

        foreach (var g in vm.Groups.Take(5))
        {
            if (g.Total < 3 || g.Buckets.Count == 0) continue;
            var top = g.Buckets[0];
            vm.Highlights.Add($"{g.Title}: {top.Label}. {top.Count} of {g.Total} catches ({top.Percent}%).");
        }

        return View(vm);
    }

    private static InsightGroup Make(string title, List<FishCatch> list, Func<FishCatch, string?> pick)
    {
        var values = list.Select(pick).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!).ToList();
        var n = values.Count;
        var buckets = values.GroupBy(v => v)
            .Select(g => new InsightBucket(g.Key, g.Count(), n == 0 ? 0 : (int)Math.Round(100.0 * g.Count() / n)))
            .OrderByDescending(b => b.Count)
            .ToList();
        return new InsightGroup(title, n, buckets);
    }

    private static string TimeOfDay(DateTime t) => t.Hour switch
    {
        < 5 => "Night",
        < 9 => "Early morning",
        < 12 => "Late morning",
        < 15 => "Midday",
        < 18 => "Afternoon",
        < 21 => "Evening",
        _ => "Night"
    };

    private static string WaterBand(double f) =>
        f < 60 ? "Under 60°F" : f < 70 ? "60-69°F" : f < 80 ? "70-79°F" : "80°F and up";
}
