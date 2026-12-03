using System.Text.RegularExpressions;
using CatchCast_Mist450.Models;

namespace CatchCast_Mist450.Services;

public record ScoredPeriod(ForecastPeriod Period, int Score, string Label, List<string> Reasons);

public record GearTip(string Title, string Detail);

// Turns NOAA weather into a fishing score, gear tips, and the triggers used to show partner offers.
public static class FishingAdvisor
{
    // "10 to 15 mph" -> 15
    public static int? MaxWind(string wind)
    {
        var numbers = Regex.Matches(wind ?? "", @"\d+").Select(m => int.Parse(m.Value)).ToList();
        return numbers.Count > 0 ? numbers.Max() : null;
    }

    public static string WindBand(double mph) =>
        mph < 6 ? "Calm (0-5 mph)" :
        mph <= 12 ? "Light (6-12 mph)" :
        mph <= 20 ? "Breezy (13-20 mph)" : "Windy (21+ mph)";

    public static ScoredPeriod Score(ForecastPeriod p, int index, string? pressureTrend, string? bestWindBand)
    {
        int s = 50;
        var why = new List<string>();

        if (MaxWind(p.Wind) is int w)
        {
            if (w <= 10) { s += 15; why.Add("Light wind"); }
            else if (w <= 15) { s += 5; why.Add("Moderate wind"); }
            else if (w <= 20) { s -= 10; why.Add("Breezy: fish sheltered water"); }
            else { s -= 25; why.Add($"Strong wind ({w} mph)"); }

            if (bestWindBand != null && WindBand(w) == bestWindBand)
            {
                s += 5;
                why.Add("Matches the wind you catch the most fish in");
            }
        }

        if (p.RainChance >= 70) { s -= 15; why.Add($"{p.RainChance}% chance of rain"); }
        else if (p.RainChance >= 40) { s -= 5; why.Add("Showers possible"); }

        if (p.TemperatureF < 40) { s -= 15; why.Add("Very cold"); }
        else if (p.TemperatureF > 95) { s -= 10; why.Add("Very hot"); }
        else if (p.TemperatureF is >= 60 and <= 85) { s += 5; why.Add("Comfortable temperature"); }

        // The barometer trend we measured now only says something about the next day or so.
        if (index < 2 && pressureTrend == "Falling") { s += 15; why.Add("Falling barometer: fish often feed before a front"); }
        if (index < 2 && pressureTrend == "Rising") { s -= 5; why.Add("Rising barometer after a front"); }

        if (p.ShortForecast.Contains("Thunder", StringComparison.OrdinalIgnoreCase))
        {
            s -= 20;
            why.Add("Thunderstorms: stay off the water");
        }

        if (!p.IsDaytime) { s -= 5; why.Add("Night: fish lighted docks and piers"); }

        s = Math.Clamp(s, 0, 100);
        var label = s >= 75 ? "Excellent" : s >= 60 ? "Good" : s >= 45 ? "Fair" : "Poor";
        return new ScoredPeriod(p, s, label, why);
    }

    // Which conditions are true for the next ~24 hours? Used for gear tips and partner offers.
    public static HashSet<OfferTrigger> Triggers(IList<ScoredPeriod> outlook, WeatherNow? now, bool hasAlerts)
    {
        var t = new HashSet<OfferTrigger>();
        var next = outlook.Take(2).ToList();

        if (next.Count > 0)
        {
            if (next.Min(p => p.Period.TemperatureF) < 55) t.Add(OfferTrigger.Cold);
            if (next.Max(p => p.Period.TemperatureF) > 88) t.Add(OfferTrigger.Hot);

            var wind = next.Max(p => MaxWind(p.Period.Wind) ?? 0);
            if (wind >= 15) t.Add(OfferTrigger.Windy);
            else if (wind <= 8) t.Add(OfferTrigger.Calm);

            if (next.Max(p => p.Period.RainChance) >= 40) t.Add(OfferTrigger.RainLikely);
        }

        if (outlook.Take(3).Any(p => p.Score >= 70)) t.Add(OfferTrigger.GoodFishing);
        if (now?.PressureTrend == "Falling") t.Add(OfferTrigger.FallingBarometer);
        if (now?.PressureTrend == "Rising") t.Add(OfferTrigger.RisingBarometer);
        if (hasAlerts) t.Add(OfferTrigger.WeatherAlert);
        return t;
    }

    public static List<GearTip> Tips(HashSet<OfferTrigger> t)
    {
        var tips = new List<GearTip>();
        if (t.Contains(OfferTrigger.WeatherAlert))
            tips.Add(new("Check the alert before you launch", "There is an active National Weather Service alert here. Read it, wear a life jacket, and have a plan to get off the water."));
        if (t.Contains(OfferTrigger.FallingBarometer))
            tips.Add(new("Bite window ahead of the front", "Falling pressure often gets fish feeding. Go soon, before the front arrives."));
        if (t.Contains(OfferTrigger.RisingBarometer))
            tips.Add(new("Post-front: downsize", "After a front, fish hold tight. Use smaller lures and fish slower or deeper."));
        if (t.Contains(OfferTrigger.Cold))
            tips.Add(new("Slow it down", "Cold fish are sluggish. Use slow-sinking soft plastics and light jig heads. Bring thermal gloves and layers."));
        if (t.Contains(OfferTrigger.Hot))
            tips.Add(new("Fish early and late", "Midday heat pushes fish deep or into shade. Bring a UV sun shirt, polarized sunglasses and extra ice."));
        if (t.Contains(OfferTrigger.Windy))
            tips.Add(new("Go heavier and find shelter", "Use 1/2 to 1 oz jig heads or sinkers and fish wind-protected shorelines. Kayakers: bring a drift anchor or wait."));
        if (t.Contains(OfferTrigger.Calm))
            tips.Add(new("Topwater time", "Calm water at dawn and dusk is ideal for topwater lures and lighter line."));
        if (t.Contains(OfferTrigger.RainLikely))
            tips.Add(new("Pack rain gear", "Bring a rain jacket and dry bag. Runoff at drains and creek mouths can pull in bait."));
        if (tips.Count == 0)
            tips.Add(new("Normal day on the water", "No extreme conditions. Match your bait to the season and fish the tide changes."));
        return tips;
    }
}
