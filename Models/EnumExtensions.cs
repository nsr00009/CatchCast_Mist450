using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace CatchCast_Mist450.Models;

public static class EnumExtensions
{
    // Shows the [Display(Name = "...")] text of an enum value, e.g. "Rain likely (40%+)".
    public static string DisplayName(this Enum value) =>
        value.GetType().GetField(value.ToString())?.GetCustomAttribute<DisplayAttribute>()?.Name
        ?? value.ToString();
}
