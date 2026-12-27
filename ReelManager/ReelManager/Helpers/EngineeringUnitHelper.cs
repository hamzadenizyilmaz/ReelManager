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

    // 4k7, 2R2, 1M0 and 4n7: the multiplier letter marks the decimal point.
    [GeneratedRegex(@"^\s*(\d+)([RrKkMpnuµμ])(\d+)\s*$")]
    private static partial Regex InlineRegex();

    private static readonly Dictionary<string, (decimal Multiplier, string BaseUnit)> UnitMap = new(StringComparer.Ordinal)
    {
        // Resistance (Base: Ohm)
        ["mΩ"] = (1e-3m, "Ohm"), ["mohm"] = (1e-3m, "Ohm"),
        ["Ω"] = (1m, "Ohm"), ["ohm"] = (1m, "Ohm"), ["r"] = (1m, "Ohm"),
        ["kΩ"] = (1e3m, "Ohm"), ["kohm"] = (1e3m, "Ohm"), ["k"] = (1e3m, "Ohm"),
        ["MΩ"] = (1e6m, "Ohm"), ["Mohm"] = (1e6m, "Ohm"), ["meg"] = (1e6m, "Ohm"), ["megaohm"] = (1e6m, "Ohm"),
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
        ["Hz"] = (1m, "Hz"), ["kHz"] = (1e3m, "Hz"), ["mHz"] = (1e-3m, "Hz"), ["MHz"] = (1e6m, "Hz"), ["GHz"] = (1e9m, "Hz")
    };

    public static (decimal? NormalizedValue, string? BaseUnit) TryNormalize(string? rawValue, string? explicitUnit = null)
    {
        if (string.IsNullOrWhiteSpace(rawValue)) return (null, explicitUnit);

        var inline = InlineRegex().Match(rawValue);
        if (inline.Success)
        {
            var letter = inline.Groups[2].Value;
            rawValue = $"{inline.Groups[1].Value}.{inline.Groups[3].Value} " +
                (letter switch { "R" or "r" => "ohm", "K" or "k" => "kohm", "M" => "Mohm", _ => letter + (explicitUnit?.Trim().EndsWith('H') == true ? "H" : "F") });
        }
        var match = ValueUnitRegex().Match(rawValue);
        if (!match.Success) return (null, explicitUnit);

        var numText = match.Groups[1].Value.Replace(',', '.');
        if (!decimal.TryParse(numText, NumberStyles.Float, CultureInfo.InvariantCulture, out var numeric))
            return (null, explicitUnit);

        // A unit written next to the number wins. "100 nF" with a separate "uF" field means 100 nF, not 100 uF.
        var embedded = match.Groups[2].Value.Trim();
        var unit = embedded.Length > 0 && Resolve(embedded) is not null || string.IsNullOrWhiteSpace(explicitUnit) ? embedded : explicitUnit.Trim();

        if (string.IsNullOrEmpty(unit))
            return (numeric, null);

        if (Resolve(unit) is string known)
        {
            var entry = UnitMap[known];
            try { return (numeric * entry.Multiplier, entry.BaseUnit); }
            catch (OverflowException) { return (null, entry.BaseUnit); }
        }

        return (numeric, unit);
    }

    // Case matters for mΩ (milli) and MΩ (mega), mF and MF, mHz and MHz.
    private static string? Resolve(string unit)
    {
        unit = unit.Replace('μ', 'µ');
        if (unit.EndsWith("ohms", StringComparison.OrdinalIgnoreCase)) unit = unit[..^1];
        if (unit.EndsWith("ohm", StringComparison.OrdinalIgnoreCase)) unit = unit[..^3] + "ohm";
        if (UnitMap.ContainsKey(unit)) return unit;
        return UnitMap.Keys.FirstOrDefault(k => (unit[0] is not ('m' or 'M') || k[0] == unit[0]) && k.Equals(unit, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>All unit spellings that share a base unit, for matching stored values.</summary>
    public static IReadOnlyList<string> SpellingsOf(string baseUnit) => UnitMap.Where(u => u.Value.BaseUnit == baseUnit).Select(u => u.Key).Append(baseUnit).Distinct().ToList();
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
