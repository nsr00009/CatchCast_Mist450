using System.Globalization;
using System.Text.Json;
using CatchCast_Mist450.Models;

namespace CatchCast_Mist450.Services;

public record ForecastPeriod(string Name, DateTimeOffset Start, bool IsDaytime, int TemperatureF,
    string Wind, string WindDirection, int RainChance, string ShortForecast);

public record WeatherNow(DateTimeOffset Time, double? AirTempF, double? WindMph, string? WindDir,
    double? PressureInHg, string? PressureTrend, string? Sky, string StationId);

public record TideStation(string Id, string Name, double Lat, double Lon, double Miles);

public record TideEvent(DateTime Time, double HeightFt, string Type); // Time is local time

// Talks to two free NOAA web services (no API key needed):
//   1. National Weather Service API  - https://api.weather.gov
//   2. CO-OPS Tides & Currents API    - https://api.tidesandcurrents.noaa.gov
public class NoaaService
{
    private const string Nws = "https://api.weather.gov";
    private const string Coops = "https://api.tidesandcurrents.noaa.gov";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static List<TideStation>? _stationCache; // CO-OPS station list, downloaded once

    private readonly HttpClient _http;
    private readonly ILogger<NoaaService> _log;

    public NoaaService(HttpClient http, ILogger<NoaaService> log)
    {
        _http = http;
        _log = log;
    }

    // ===================== National Weather Service =====================

    public async Task<(string Place, List<ForecastPeriod> Periods)> GetForecastAsync(double lat, double lon)
    {
        var props = (await GetPointAsync(lat, lon)).GetProperty("properties");

        var place = "";
        if (props.TryGetProperty("relativeLocation", out var rl) && rl.ValueKind == JsonValueKind.Object)
        {
            var p = rl.GetProperty("properties");
            place = $"{Str(p, "city")}, {Str(p, "state")}";
        }

        var forecast = await GetJsonAsync(Str(props, "forecast"));
        var periods = new List<ForecastPeriod>();
        foreach (var p in forecast.GetProperty("properties").GetProperty("periods").EnumerateArray())
        {
            periods.Add(new ForecastPeriod(
                Str(p, "name"),
                p.GetProperty("startTime").GetDateTimeOffset(),
                p.TryGetProperty("isDaytime", out var d) && d.ValueKind == JsonValueKind.True,
                (int)Math.Round(NumOrZero(p, "temperature")),
                Str(p, "windSpeed"),
                Str(p, "windDirection"),
                (int)Math.Round(Val(p, "probabilityOfPrecipitation") ?? 0),
                Str(p, "shortForecast")));
        }
        return (place, periods);
    }

    public async Task<List<string>> GetAlertsAsync(double lat, double lon)
    {
        var url = string.Format(Inv, "{0}/alerts/active?point={1:0.####},{2:0.####}", Nws, lat, lon);
        var json = await GetJsonAsync(url);
        var list = new List<string>();
        foreach (var f in json.GetProperty("features").EnumerateArray())
        {
            var p = f.GetProperty("properties");
            var headline = Str(p, "headline");
            list.Add(headline.Length > 0 ? headline : Str(p, "event"));
        }
        return list;
    }

    // Weather observed near a place at a given time. NWS keeps about 7 days of observations.
    public async Task<WeatherNow?> GetObservationAsync(double lat, double lon, DateTimeOffset when)
    {
        if (DateTimeOffset.UtcNow - when > TimeSpan.FromDays(6.5)) return null;

        var point = await GetPointAsync(lat, lon);
        var stations = await GetJsonAsync(Str(point.GetProperty("properties"), "observationStations"));
        var ids = stations.GetProperty("features").EnumerateArray()
            .Select(f => Str(f.GetProperty("properties"), "stationIdentifier"))
            .Where(s => s.Length > 0).Take(3).ToList();

        var endTime = when.AddHours(1) > DateTimeOffset.UtcNow ? DateTimeOffset.UtcNow : when.AddHours(1);
        var start = when.AddHours(-5).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", Inv);
        var end = endTime.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", Inv);

        foreach (var id in ids)
        {
            try
            {
                var obs = await GetJsonAsync($"{Nws}/stations/{id}/observations?start={start}&end={end}");
                var rows = obs.GetProperty("features").EnumerateArray()
                    .Select(f => f.GetProperty("properties"))
                    .Select(p => new
                    {
                        Time = p.GetProperty("timestamp").GetDateTimeOffset(),
                        Air = CtoF(Val(p, "temperature")),
                        Wind = KmhToMph(Val(p, "windSpeed")),
                        Dir = Val(p, "windDirection"),
                        Pres = PaToInHg(Val(p, "barometricPressure") ?? Val(p, "seaLevelPressure")),
                        Sky = Str(p, "textDescription")
                    })
                    .OrderBy(r => r.Time).ToList();
                if (rows.Count == 0) continue;

                var best = rows.MinBy(r => Math.Abs((r.Time - when).TotalMinutes))!;

                // Barometer trend: compare pressure now with about 3 hours earlier.
                string? trend = null;
                double? pressure = null;
                var withP = rows.Where(r => r.Pres != null).ToList();
                if (withP.Count > 0)
                {
                    var latest = withP.MinBy(r => Math.Abs((r.Time - when).TotalMinutes))!;
                    pressure = Math.Round(latest.Pres!.Value, 2);
                    var earlier = withP.MinBy(r => Math.Abs((r.Time - latest.Time.AddHours(-3)).TotalMinutes))!;
                    var gapHours = (latest.Time - earlier.Time).TotalHours;
                    if (gapHours >= 1.5 && gapHours <= 4.5)
                    {
                        var change = latest.Pres!.Value - earlier.Pres!.Value;
                        trend = change <= -0.03 ? "Falling" : change >= 0.03 ? "Rising" : "Steady";
                    }
                }

                return new WeatherNow(best.Time, R1(best.Air), R1(best.Wind), Compass(best.Dir),
                    pressure, trend, best.Sky, id);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "NWS observations failed for station {Station}", id);
            }
        }
        return null;
    }

    // ===================== CO-OPS Tides & Currents =====================

    public async Task<List<TideStation>> GetNearbyStationsAsync(double lat, double lon, int count = 4, double maxMiles = 60)
    {
        var all = await GetAllStationsAsync();
        return all.Where(s => !double.IsNaN(s.Lat) && !double.IsNaN(s.Lon))
            .Select(s => s with { Miles = Math.Round(DistanceMiles(lat, lon, s.Lat, s.Lon), 1) })
            .Where(s => s.Miles <= maxMiles)
            .OrderBy(s => s.Miles).Take(count).ToList();
    }

    public async Task<List<TideEvent>> GetTidesAsync(string stationId, DateTime fromUtc, DateTime toUtc)
    {
        var list = new List<TideEvent>();
        var json = await CoopsAsync("predictions", stationId, fromUtc, toUtc, "&datum=MLLW&interval=hilo");
        if (json is not JsonElement j || !j.TryGetProperty("predictions", out var preds)) return list;

        foreach (var p in preds.EnumerateArray())
        {
            var utc = ParseCoopsTime(Str(p, "t"));
            double.TryParse(Str(p, "v"), NumberStyles.Float, Inv, out var height);
            list.Add(new TideEvent(utc.ToLocalTime(), height, Str(p, "type") == "H" ? "High" : "Low"));
        }
        return list;
    }

    // "Rising", "Falling", or "Slack (high/low)" at a given time, from the nearest tide station.
    public async Task<(string? Stage, TideStation? Station)> GetTideStageAsync(double lat, double lon, DateTimeOffset when)
    {
        var station = (await GetNearbyStationsAsync(lat, lon, 1)).FirstOrDefault();
        if (station is null) return (null, null);

        var utc = when.UtcDateTime;
        var events = await GetTidesAsync(station.Id, utc.AddDays(-1), utc.AddDays(1));
        var local = when.LocalDateTime;
        var prev = events.LastOrDefault(e => e.Time <= local);
        var next = events.FirstOrDefault(e => e.Time > local);
        if (prev is null || next is null) return (null, station);

        var sincePrev = local - prev.Time;
        var untilNext = next.Time - local;
        string stage;
        if (Math.Min(sincePrev.TotalMinutes, untilNext.TotalMinutes) <= 45)
        {
            var nearest = sincePrev < untilNext ? prev : next;
            stage = $"Slack ({nearest.Type.ToLowerInvariant()})";
        }
        else
        {
            stage = prev.Type == "Low" ? "Rising" : "Falling";
        }
        return (stage, station);
    }

    // Water temperature from the nearest CO-OPS station that has a water temperature sensor.
    public async Task<(double? TempF, TideStation? Station)> GetWaterTempAsync(double lat, double lon, DateTimeOffset when)
    {
        var utc = when.UtcDateTime;
        var end = utc.AddHours(1) > DateTime.UtcNow ? DateTime.UtcNow : utc.AddHours(1);

        foreach (var station in await GetNearbyStationsAsync(lat, lon, 4))
        {
            try
            {
                var json = await CoopsAsync("water_temperature", station.Id, utc.AddHours(-2), end);
                if (json is not JsonElement j || !j.TryGetProperty("data", out var data)) continue;

                var best = data.EnumerateArray()
                    .Select(d => (Time: ParseCoopsTime(Str(d, "t")), Value: Str(d, "v")))
                    .Where(x => x.Value.Length > 0)
                    .OrderBy(x => Math.Abs((x.Time - utc).TotalMinutes))
                    .FirstOrDefault();

                if (best.Value is { Length: > 0 } &&
                    double.TryParse(best.Value, NumberStyles.Float, Inv, out var temp))
                {
                    return (Math.Round(temp, 1), station);
                }
            }
            catch (Exception ex)
            {
                _log.LogDebug(ex, "No water temperature at station {Station}", station.Id);
            }
        }
        return (null, null);
    }

    // ===================== Used when a catch is saved =====================

    public async Task FillConditionsAsync(FishCatch c)
    {
        var when = new DateTimeOffset(DateTime.SpecifyKind(c.CaughtAt, DateTimeKind.Local));
        var sources = new List<string>();

        try
        {
            var w = await GetObservationAsync(c.Latitude, c.Longitude, when);
            if (w != null)
            {
                c.AirTempF ??= w.AirTempF;
                c.WindMph ??= w.WindMph;
                c.PressureInHg ??= w.PressureInHg;
                c.PressureTrend ??= w.PressureTrend;
                c.Sky ??= w.Sky;
                sources.Add($"NWS station {w.StationId}");
            }
        }
        catch (Exception ex) { _log.LogWarning(ex, "NWS lookup failed"); }

        if (!c.Freshwater)
        {
            try
            {
                var (temp, station) = await GetWaterTempAsync(c.Latitude, c.Longitude, when);
                if (temp != null && station != null)
                {
                    c.WaterTempF ??= temp;
                    sources.Add($"CO-OPS {station.Id} {station.Name} (water temp)");
                }
            }
            catch (Exception ex) { _log.LogWarning(ex, "Water temperature lookup failed"); }

            try
            {
                var (stage, station) = await GetTideStageAsync(c.Latitude, c.Longitude, when);
                if (stage != null && station != null)
                {
                    c.TideStage ??= stage;
                    sources.Add($"CO-OPS {station.Id} {station.Name} (tides)");
                }
            }
            catch (Exception ex) { _log.LogWarning(ex, "Tide lookup failed"); }
        }

        c.NoaaSource = sources.Count > 0
            ? string.Join("; ", sources)
            : "No NOAA data found (observations only go back about 7 days)";
    }

    // ===================== Helpers =====================

    private Task<JsonElement> GetPointAsync(double lat, double lon) =>
        GetJsonAsync(string.Format(Inv, "{0}/points/{1:0.####},{2:0.####}", Nws, lat, lon));

    private async Task<List<TideStation>> GetAllStationsAsync()
    {
        if (_stationCache != null) return _stationCache;

        var json = await GetJsonAsync($"{Coops}/mdapi/prod/webapi/stations.json?type=waterlevels");
        var list = new List<TideStation>();
        foreach (var s in json.GetProperty("stations").EnumerateArray())
        {
            var idEl = s.GetProperty("id");
            var id = idEl.ValueKind == JsonValueKind.String ? idEl.GetString() ?? "" : idEl.GetRawText();
            list.Add(new TideStation(id, Str(s, "name"), Dbl(s, "lat"), Dbl(s, "lng"), 0));
        }
        _stationCache = list;
        return list;
    }

    private async Task<JsonElement?> CoopsAsync(string product, string station, DateTime fromUtc, DateTime toUtc, string extra = "")
    {
        static string F(DateTime d) => Uri.EscapeDataString(d.ToString("yyyyMMdd HH:mm", Inv));
        var url = $"{Coops}/api/prod/datagetter?product={product}&station={station}" +
                  $"&begin_date={F(fromUtc)}&end_date={F(toUtc)}" +
                  $"&units=english&time_zone=gmt&format=json&application=CatchCast{extra}";
        var json = await GetJsonAsync(url);
        return json.TryGetProperty("error", out _) ? null : json; // CO-OPS reports "no data" as an error object
    }

    private async Task<JsonElement> GetJsonAsync(string url)
    {
        using var response = await _http.GetAsync(url);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        return doc.RootElement.Clone();
    }

    private static DateTime ParseCoopsTime(string t) =>
        DateTime.SpecifyKind(DateTime.ParseExact(t, "yyyy-MM-dd HH:mm", Inv), DateTimeKind.Utc);

    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    // NWS values look like { "unitCode": "wmoUnit:degC", "value": 21.5 }
    private static double? Val(JsonElement e, string name)
    {
        if (e.TryGetProperty(name, out var o) && o.ValueKind == JsonValueKind.Object &&
            o.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.Number)
            return v.GetDouble();
        return null;
    }

    private static double NumOrZero(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;

    private static double Dbl(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v)) return double.NaN;
        if (v.ValueKind == JsonValueKind.Number) return v.GetDouble();
        if (v.ValueKind == JsonValueKind.String &&
            double.TryParse(v.GetString(), NumberStyles.Float, Inv, out var d)) return d;
        return double.NaN;
    }

    private static double? CtoF(double? c) => c * 9 / 5 + 32;
    private static double? KmhToMph(double? kmh) => kmh * 0.621371;
    private static double? PaToInHg(double? pa) => pa / 3386.389;
    private static double? R1(double? x) => x is null ? null : Math.Round(x.Value, 1);

    private static string? Compass(double? degrees)
    {
        if (degrees is null) return null;
        string[] dirs = { "N", "NNE", "NE", "ENE", "E", "ESE", "SE", "SSE", "S", "SSW", "SW", "WSW", "W", "WNW", "NW", "NNW" };
        return dirs[(int)Math.Round(degrees.Value / 22.5) % 16];
    }

    private static double DistanceMiles(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 3958.8;
        double r = Math.PI / 180;
        var a = Math.Pow(Math.Sin((lat2 - lat1) * r / 2), 2) +
                Math.Cos(lat1 * r) * Math.Cos(lat2 * r) * Math.Pow(Math.Sin((lon2 - lon1) * r / 2), 2);
        return 2 * R * Math.Asin(Math.Sqrt(a));
    }
}
