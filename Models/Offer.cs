using System.ComponentModel.DataAnnotations;

namespace CatchCast_Mist450.Models;

// A paid listing from a local business (bait shop, charter, gear store...).
// It is shown on the Conditions page only when the weather matches its trigger.
public class Offer
{
    public int Id { get; set; }

    [Required, StringLength(80)]
    public string Business { get; set; } = "";

    [Required, StringLength(120)]
    [Display(Name = "Listing")]
    public string Title { get; set; } = "";

    [StringLength(40)]
    public string? Category { get; set; }

    [Display(Name = "Show when")]
    public OfferTrigger Trigger { get; set; }

    [StringLength(30)]
    [Display(Name = "Promo code")]
    public string? PromoCode { get; set; }

    [Url]
    [Display(Name = "Link")]
    public string? Url { get; set; }

    public bool Active { get; set; } = true;
}

public enum OfferTrigger
{
    [Display(Name = "Always")] Always,
    [Display(Name = "Cold (under 55°F)")] Cold,
    [Display(Name = "Hot (over 88°F)")] Hot,
    [Display(Name = "Windy (15+ mph)")] Windy,
    [Display(Name = "Calm (8 mph or less)")] Calm,
    [Display(Name = "Rain likely (40%+)")] RainLikely,
    [Display(Name = "Falling barometer")] FallingBarometer,
    [Display(Name = "Rising barometer")] RisingBarometer,
    [Display(Name = "Good fishing score (70+)")] GoodFishing,
    [Display(Name = "Active NWS weather alert")] WeatherAlert
}
