using CatchCast_Mist450.Models;
using Microsoft.EntityFrameworkCore;

namespace CatchCast_Mist450.Data;

// Adds sample catches and sample partner listings the first time the app runs,
// so the Insights and Conditions pages have something to show. Delete them any time.
public static class SeedData
{
    public static void Initialize(IServiceProvider services)
    {
        var db = services.GetRequiredService<CatchCastContext>();
        db.Database.EnsureCreated(); // creates catchcast.db and its tables if they do not exist yet

        if (!db.Offers.Any())
        {
            db.Offers.AddRange(
                new Offer { Business = "Harbor Bait & Tackle (sample)", Title = "Live shrimp in stock: 10% off before the front", Category = "Bait shop", Trigger = OfferTrigger.FallingBarometer, PromoCode = "TIDE10" },
                new Offer { Business = "Bay Runner Charters (sample)", Title = "Half-day guided trip on the best days", Category = "Charter", Trigger = OfferTrigger.GoodFishing, PromoCode = "CATCHCAST" },
                new Offer { Business = "Coastline Outfitters (sample)", Title = "Rain jackets and dry bags", Category = "Gear store", Trigger = OfferTrigger.RainLikely },
                new Offer { Business = "Coastline Outfitters (sample)", Title = "Thermal gloves and neoprene waders", Category = "Gear store", Trigger = OfferTrigger.Cold },
                new Offer { Business = "Paddle & Pole Rentals (sample)", Title = "Kayak rental: calm-water special", Category = "Rentals", Trigger = OfferTrigger.Calm },
                new Offer { Business = "Harbor Bait & Tackle (sample)", Title = "Heavy jig heads and pyramid sinkers", Category = "Bait shop", Trigger = OfferTrigger.Windy },
                new Offer { Business = "Coastline Outfitters (sample)", Title = "UV sun shirts and polarized sunglasses", Category = "Gear store", Trigger = OfferTrigger.Hot });
        }

        if (!db.FishCatches.Any())
        {
            const double pkLat = 27.6036, pkLon = -97.2006;   // Packery Channel, TX
            const double bhLat = 27.5806, bhLon = -97.2200;   // Bob Hall Pier, TX
            const double paLat = 27.8355, paLon = -97.0450;   // Port Aransas jetty, TX
            const double lkLat = 28.0600, lkLon = -97.8700;   // Lake Corpus Christi, TX

            db.FishCatches.AddRange(
                C(2, 7, "Redfish", 6.2, 26, "Gold spoon", "Packery Channel", pkLat, pkLon, true, "Falling", "Rising", 66, 9, 64, 29.98, "Cloudy"),
                C(3, 6, "Speckled Trout", 2.4, 19, "White paddle tail", "Packery Channel", pkLat, pkLon, false, "Falling", "Rising", 67, 7, 62, 30.02, "Partly Cloudy"),
                C(5, 17, "Flounder", 3.1, 20, "Live mud minnow", "Port Aransas jetty", paLat, paLon, false, "Steady", "Falling", 68, 11, 70, 30.08, "Clear"),
                C(6, 8, "Redfish", 8.0, 29, "Live shrimp", "Bob Hall Pier", bhLat, bhLon, true, "Falling", "Rising", 69, 12, 68, 29.95, "Overcast"),
                C(8, 18, "Black Drum", 4.5, 22, "Cut crab", "Port Aransas jetty", paLat, paLon, false, "Steady", "Slack (high)", 70, 6, 73, 30.10, "Clear"),
                C(9, 7, "Speckled Trout", 3.0, 21, "Topwater walker", "Packery Channel", pkLat, pkLon, true, "Falling", "Rising", 70, 5, 66, 30.00, "Fog"),
                C(11, 12, "Sheepshead", 2.8, 16, "Fiddler crab", "Port Aransas jetty", paLat, paLon, false, "Rising", "Falling", 71, 14, 74, 30.15, "Clear"),
                C(12, 6, "Redfish", 5.5, 25, "Gold spoon", "Bob Hall Pier", bhLat, bhLon, true, "Falling", "Rising", 71, 10, 69, 29.97, "Cloudy"),
                C(14, 16, "Largemouth Bass", 4.2, 20, "Texas-rig worm", "Lake Corpus Christi", lkLat, lkLon, true, "Falling", null, null, 8, 72, 29.99, "Cloudy", freshwater: true),
                C(15, 7, "Largemouth Bass", 2.9, 17, "Spinnerbait", "Lake Corpus Christi", lkLat, lkLon, true, "Steady", null, null, 6, 65, 30.05, "Clear", freshwater: true),
                C(17, 19, "Speckled Trout", 2.1, 18, "Live shrimp", "Packery Channel", pkLat, pkLon, false, "Steady", "Rising", 72, 9, 75, 30.06, "Clear"),
                C(19, 8, "Flounder", 2.6, 18, "Scented soft shrimp", "Packery Channel", pkLat, pkLon, false, "Falling", "Falling", 73, 8, 71, 29.96, "Partly Cloudy"),
                C(21, 7, "Redfish", 7.1, 27, "White paddle tail", "Packery Channel", pkLat, pkLon, true, "Rising", "Rising", 74, 18, 73, 30.12, "Clear"),
                C(24, 17, "Black Drum", 6.0, 24, "Live shrimp", "Bob Hall Pier", bhLat, bhLon, false, "Falling", "Slack (low)", 74, 11, 76, 29.98, "Cloudy"));
        }

        db.SaveChanges();
    }

    private static FishCatch C(int daysAgo, int hour, string species, double lb, double inches, string bait,
        string spot, double lat, double lon, bool released, string trend, string? tide, double? water,
        double wind, double air, double pressure, string sky, bool freshwater = false) => new()
        {
            Species = species,
            CaughtAt = DateTime.Today.AddDays(-daysAgo).AddHours(hour),
            WeightLb = lb,
            LengthIn = inches,
            Bait = bait,
            SpotName = spot,
            Latitude = lat,
            Longitude = lon,
            Released = released,
            Freshwater = freshwater,
            Notes = "Sample data",
            PressureTrend = trend,
            TideStage = tide,
            WaterTempF = water,
            WindMph = wind,
            AirTempF = air,
            PressureInHg = pressure,
            Sky = sky,
            NoaaSource = "Sample data"
        };
}
