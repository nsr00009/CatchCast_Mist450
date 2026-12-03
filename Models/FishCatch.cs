using System.ComponentModel.DataAnnotations;

namespace CatchCast_Mist450.Models;

// One fish you caught. The last group of fields is filled in automatically from NOAA.
public class FishCatch
{
    public int Id { get; set; }

    [Required, StringLength(60)]
    public string Species { get; set; } = "";

    [Display(Name = "Caught at")]
    [DataType(DataType.DateTime)]
    public DateTime CaughtAt { get; set; } = DateTime.Now;

    [Display(Name = "Weight (lb)")]
    [Range(0, 1000)]
    public double? WeightLb { get; set; }

    [Display(Name = "Length (in)")]
    [Range(0, 200)]
    public double? LengthIn { get; set; }

    [Display(Name = "Bait / lure")]
    [StringLength(80)]
    public string? Bait { get; set; }

    [Display(Name = "Spot name")]
    [StringLength(80)]
    public string? SpotName { get; set; }

    [Range(-90, 90)]
    public double Latitude { get; set; }

    [Range(-180, 180)]
    public double Longitude { get; set; }

    [Display(Name = "Freshwater (no tides)")]
    public bool Freshwater { get; set; }

    public bool Released { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }

    // ----- NOAA conditions (filled in automatically when you log a catch) -----

    [Display(Name = "Air temp (°F)")]
    public double? AirTempF { get; set; }

    [Display(Name = "Wind (mph)")]
    public double? WindMph { get; set; }

    [Display(Name = "Pressure (inHg)")]
    public double? PressureInHg { get; set; }

    [Display(Name = "Barometer trend")]
    public string? PressureTrend { get; set; }

    [Display(Name = "Sky")]
    public string? Sky { get; set; }

    [Display(Name = "Water temp (°F)")]
    public double? WaterTempF { get; set; }

    [Display(Name = "Tide stage")]
    public string? TideStage { get; set; }

    [Display(Name = "NOAA source")]
    public string? NoaaSource { get; set; }
}
