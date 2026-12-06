using System.Globalization;

namespace JeInnovation.Web.Site.Theme;

/// <summary>
///     WCAG 2.x relative-luminance contrast ratio. <see cref="ColorPalette" /> uses it to keep the
///     editor's own colour picks readable, and the test suite to check that it does.
/// </summary>
public static class Contrast
{
    /// <summary>
    ///     Contrast ratio between two colours, 1.0 (identical) to 21.0 (black on white).
    ///     Both arguments are hex, with or without a leading '#', in 3- or 6-digit form.
    /// </summary>
    public static double Ratio(string hexA, string hexB)
    {
        var a = RelativeLuminance(hexA);
        var b = RelativeLuminance(hexB);
        var lighter = Math.Max(a, b);
        var darker = Math.Min(a, b);

        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double RelativeLuminance(string hex)
    {
        var (r, g, b) = Parse(hex);

        return (0.2126 * Linearise(r)) + (0.7152 * Linearise(g)) + (0.0722 * Linearise(b));
    }

    private static double Linearise(double channel)
        => channel <= 0.03928 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);

    private static (double R, double G, double B) Parse(string hex)
    {
        var value = hex.AsSpan().Trim().TrimStart('#');

        if (value.Length == 3)
        {
            return (
                Channel(value[0], value[0]),
                Channel(value[1], value[1]),
                Channel(value[2], value[2]));
        }

        if (value.Length is 6 or 8)
        {
            return (
                Channel(value[0], value[1]),
                Channel(value[2], value[3]),
                Channel(value[4], value[5]));
        }

        throw new ArgumentException($"'{hex}' is not a 3-, 6- or 8-digit hex colour.", nameof(hex));
    }

    private static double Channel(char high, char low)
        => byte.Parse(new string([high, low]), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
}
