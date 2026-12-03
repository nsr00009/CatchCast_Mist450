using CatchCast_Mist450.Services;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CatchCast_Mist450.Models;

// Data passed from the controllers to the views.

public class CatchListViewModel
{
    public List<FishCatch> Catches { get; set; } = new();
    public string? SearchString { get; set; }
    public string? SpeciesFilter { get; set; }
    public string? Sort { get; set; }
    public bool ReleasedOnly { get; set; }
    public SelectList? SpeciesList { get; set; }
    public int TotalCount { get; set; }
}

public record SavedSpot(string Name, double Lat, double Lon, bool Freshwater);

public class ConditionsViewModel
{
    public double Lat { get; set; }
    public double Lon { get; set; }
    public string Place { get; set; } = "";
    public List<string> Errors { get; set; } = new();
    public List<string> Alerts { get; set; } = new();
    public WeatherNow? Now { get; set; }
    public double? WaterTemp { get; set; }
    public TideStation? WaterStation { get; set; }
    public string? TideStage { get; set; }
    public TideStation? TideStation { get; set; }
    public List<TideEvent> Tides { get; set; } = new();
    public List<ScoredPeriod> Outlook { get; set; } = new();
    public HashSet<OfferTrigger> Triggers { get; set; } = new();
    public List<GearTip> Tips { get; set; } = new();
    public List<Offer> Offers { get; set; } = new();
    public string? BestWind { get; set; }
}

public record InsightBucket(string Label, int Count, int Percent);

public record InsightGroup(string Title, int Total, List<InsightBucket> Buckets);

public class InsightsViewModel
{
    public string? Species { get; set; }
    public SelectList? SpeciesList { get; set; }
    public int Total { get; set; }
    public List<InsightGroup> Groups { get; set; } = new();
    public List<string> Highlights { get; set; } = new();
}
