using System.Globalization;
using System.Text.RegularExpressions;

namespace ReelManager.Helpers;

/// <summary>
/// Normalizes electronic engineering units (Ohms, Farads, Henries, Volts, Amps, Watts, Hertz)
/// into base SI numeric values for accurate range filtering and comparison.
/// </summary>
public static partial class EngineeringUnitHelper
{
    [GeneratedRegex(@"^\s*([+-]?\d+(?:[.,]\d+)?)\s*([a-zA-ZµμΩ°%\/]+)?\s*$", RegexOptions.Compiled)]
    private static partial Regex ValueUnitRegex();

    private static readonly Dictionary<string, (decimal Multiplier, string BaseUnit)> UnitMap = new(StringComparer.OrdinalIgnoreCase)
    {
        // Resistance (Base: Ohm)
        ["mΩ"] = (1e-3m, "Ohm"), ["mohm"] = (1e-3m, "Ohm"),
        ["Ω"] = (1m, "Ohm"), ["ohm"] = (1m, "Ohm"), ["r"] = (1m, "Ohm"),
        ["kΩ"] = (1e3m, "Ohm"), ["kohm"] = (1e3m, "Ohm"), ["k"] = (1e3m, "Ohm"),
        ["MΩ"] = (1e6m, "Ohm"), ["mohm_mega"] = (1e6m, "Ohm"), ["meg"] = (1e6m, "Ohm"), ["megaohm"] = (1e6m, "Ohm"),
        // Capacitance (Base: F)
        ["pF"] = (1e-12m, "F"), ["nF"] = (1e-9m, "F"), ["uF"] = (1e-6m, "F"), ["µF"] = (1e-6m, "F"), ["μF"] = (1e-6m, "F"), ["mF"] = (1e-3m, "F"), ["F"] = (1m, "F"),
        // Inductance (Base: H)
        ["nH"] = (1e-9m, "H"), ["uH"] = (1e-6m, "H"), ["µH"] = (1e-6m, "H"), ["mH"] = (1e-3m, "H"), ["H"] = (1m, "H"),
        // Voltage (Base: V)
        ["uV"] = (1e-6m, "V"), ["µV"] = (1e-6m, "V"), ["mV"] = (1e-3m, "V"), ["V"] = (1m, "V"), ["kV"] = (1e3m, "V"),
        // Current (Base: A)
        ["uA"] = (1e-6m, "A"), ["µA"] = (1e-6m, "A"), ["mA"] = (1e-3m, "A"), ["A"] = (1m, "A"),
        // Power (Base: W)
        ["mW"] = (1e-3m, "W"), ["W"] = (1m, "W"), ["kW"] = (1e3m, "W"),
        // Frequency (Base: Hz)
        ["Hz"] = (1m, "Hz"), ["kHz"] = (1e3m, "Hz"), ["MHz"] = (1e6m, "Hz"), ["GHz"] = (1e9m, "Hz")
    };

    public static (decimal? NormalizedValue, string? BaseUnit) TryNormalize(string? rawValue, string? explicitUnit = null)
    {
        if (string.IsNullOrWhiteSpace(rawValue)) return (null, explicitUnit);

        var match = ValueUnitRegex().Match(rawValue);
        if (!match.Success) return (null, explicitUnit);

        var numText = match.Groups[1].Value.Replace(',', '.');
        if (!decimal.TryParse(numText, NumberStyles.Float, CultureInfo.InvariantCulture, out var numeric))
            return (null, explicitUnit);

        var unit = !string.IsNullOrWhiteSpace(explicitUnit)
            ? explicitUnit.Trim()
            : match.Groups[2].Value.Trim();

        if (string.IsNullOrEmpty(unit))
            return (numeric, null);

        // Case-sensitive disambiguation for mΩ (milli) vs MΩ (mega), mF vs MF, mHz vs MHz
        if (unit is "MΩ" or "MOhm") return (numeric * 1e6m, "Ohm");
        if (unit is "mΩ" or "mOhm") return (numeric * 1e-3m, "Ohm");

        if (UnitMap.TryGetValue(unit, out var entry))
            return (numeric * entry.Multiplier, entry.BaseUnit);

        return (numeric, unit);
    }
}

public static class JsonDefaults
{
    public static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };
}
