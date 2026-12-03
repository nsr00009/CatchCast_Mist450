using CatchCast_Mist450.Data;
using CatchCast_Mist450.Models;
using CatchCast_Mist450.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CatchCast_Mist450.Controllers;

// Live NOAA conditions, a 7-day fishing score, gear tips and matching partner deals.
public class ConditionsController : Controller
{
    private readonly NoaaService _noaa;
    private readonly CatchCastContext _db;
    private readonly ILogger<ConditionsController> _log;

    public ConditionsController(NoaaService noaa, CatchCastContext db, ILogger<ConditionsController> log)
    {
        _noaa = noaa;
        _db = db;
        _log = log;
    }

    // GET: /Conditions?lat=27.6&lon=-97.2
    public async Task<IActionResult> Index(double? lat, double? lon)
    {
        var vm = new ConditionsViewModel();

        // Default to where you last caught a fish, or Packery Channel, TX.
        if (lat is null || lon is null)
        {
            var last = (await _db.FishCatches.ToListAsync()).OrderByDescending(c => c.CaughtAt).FirstOrDefault();
            lat = last?.Latitude ?? 27.6036;
            lon = last?.Longitude ?? -97.2006;
        }
        vm.Lat = lat.Value;
        vm.Lon = lon.Value;
        var now = DateTimeOffset.Now;

        // Personalization: the wind band you have caught the most fish in.
        var winds = await _db.FishCatches.Where(c => c.WindMph != null).Select(c => c.WindMph!.Value).ToListAsync();
        if (winds.Count >= 3)
            vm.BestWind = winds.GroupBy(FishingAdvisor.WindBand).OrderByDescending(g => g.Count()).First().Key;

        // Start all NOAA requests at once, then collect the results.
        var forecastTask = _noaa.GetForecastAsync(vm.Lat, vm.Lon);
        var alertsTask = _noaa.GetAlertsAsync(vm.Lat, vm.Lon);
        var obsTask = _noaa.GetObservationAsync(vm.Lat, vm.Lon, now);
        var waterTask = _noaa.GetWaterTempAsync(vm.Lat, vm.Lon, now);
        var stageTask = _noaa.GetTideStageAsync(vm.Lat, vm.Lon, now);

        try { vm.Now = await obsTask; }
        catch (Exception ex) { Fail(vm, "current weather", ex); }

        try
        {
            var forecast = await forecastTask;
            vm.Place = forecast.Place;
            vm.Outlook = forecast.Periods
                .Select((p, i) => FishingAdvisor.Score(p, i, vm.Now?.PressureTrend, vm.BestWind))
                .ToList();
        }
        catch (Exception ex) { Fail(vm, "the 7-day forecast (NWS only covers U.S. land and coastal points)", ex); }

        try { vm.Alerts = await alertsTask; }
        catch (Exception ex) { Fail(vm, "weather alerts", ex); }

        try { (vm.WaterTemp, vm.WaterStation) = await waterTask; }
        catch (Exception ex) { Fail(vm, "water temperature", ex); }

        try
        {
            (vm.TideStage, vm.TideStation) = await stageTask;
            if (vm.TideStation != null)
                vm.Tides = await _noaa.GetTidesAsync(vm.TideStation.Id, DateTime.UtcNow, DateTime.UtcNow.AddHours(48));
        }
        catch (Exception ex) { Fail(vm, "tides", ex); }

        // Weather -> tips and partner offers (the business side of the app).
        vm.Triggers = FishingAdvisor.Triggers(vm.Outlook, vm.Now, vm.Alerts.Count > 0);
        vm.Tips = FishingAdvisor.Tips(vm.Triggers);
        var active = await _db.Offers.Where(o => o.Active).ToListAsync();
        vm.Offers = active.Where(o => o.Trigger == OfferTrigger.Always || vm.Triggers.Contains(o.Trigger)).ToList();

        return View(vm);
    }

    private void Fail(ConditionsViewModel vm, string what, Exception ex)
    {
        _log.LogWarning(ex, "Could not load {What}", what);
        vm.Errors.Add($"Could not load {what}.");
    }
}
