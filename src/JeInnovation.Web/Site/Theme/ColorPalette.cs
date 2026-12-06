using System.Globalization;

namespace JeInnovation.Web.Site.Theme;

/// <summary>
///     The five colours the editor picks on the Forside node's "Udseende" tab. Every other shade the
///     stylesheet uses - lines, hover, the top bar, the dark surfaces - is mixed from these five by
///     <see cref="Tokens" />, so a new colour never leaves a stray shade of the old one behind.
/// </summary>
/// <param name="Background">The page itself.</param>
/// <param name="Text">Headings, body copy and the dark buttons.</param>
/// <param name="Accent">The top bar, the filled buttons and blocks with the "accent" background.</param>
/// <param name="Surface">The footer, the quote band and blocks with the "tint" background.</param>
/// <param name="Link">Links and small highlights.</param>
public record ColorPalette(string Background, string Text, string Accent, string Surface, string Link)
{
    /// <summary>
    ///     The summer sand scheme the site started from. What the pickers are filled with, and what a blank or
    ///     unreadable field falls back to - so a typo produces the approved design, not an unstyled page.
    /// </summary>
    public static readonly ColorPalette Sand = new("#F6EFE6", "#2A241E", "#D9AE84", "#EFDFCB", "#74451A");

    /// <summary>Every token <see cref="Tokens" /> defines. Names match the mockup's stylesheet.</summary>
    public static readonly IReadOnlyList<string> TokenNames =
    [
        "ink", "ink-2", "muted", "line", "line-2", "bg", "white",
        "mint", "mint-bar", "mint-tint", "mint-line", "mint-deep", "mint-text",
        "placeholder", "overlay",
        // The dark surfaces: behind a hero video or a full-width image, where the text turns light.
        "ink-hover", "dark", "on-dark", "on-dark-line", "on-dark-wash",
    ];

    /// <summary>
    ///     The palette the editor's stored values describe. Each field on its own: a blank or
    ///     unparseable one takes the sand colour, and the rest are kept.
    /// </summary>
    public static ColorPalette From(string? background, string? text, string? accent, string? surface, string? link) => new(
        Rgb.TryParse(background, out var bg) ? bg.Hex : Sand.Background,
        Rgb.TryParse(text, out var ink) ? ink.Hex : Sand.Text,
        Rgb.TryParse(accent, out var mint) ? mint.Hex : Sand.Accent,
        Rgb.TryParse(surface, out var tint) ? tint.Hex : Sand.Surface,
        Rgb.TryParse(link, out var deep) ? deep.Hex : Sand.Link);

    /// <summary>
    ///     Token name (without the leading <c>--</c>) to CSS value. The <c>mint-*</c> names are accent
    ///     slots, not colours: they kept their names so the stylesheet's component rules never change.
    ///     <para>
    ///         Text tokens are pushed darker (or lighter) until they clear WCAG AA on every surface they
    ///         are drawn on, so a picked colour that is too pale to read is corrected rather than shipped.
    ///         The mix ratios were fitted to the sand scheme.
    ///     </para>
    /// </summary>
    public IReadOnlyDictionary<string, string> Tokens
    {
        get
        {
            var bg = Rgb.Parse(Background);
            var accent = Rgb.Parse(Accent);
            var tint = Rgb.Parse(Surface);
            var bar = accent.Mix(bg, .28);

            var ink = Rgb.Parse(Text).ReadableOn(bg, Rgb.White, tint, accent, bar);
            var deep = Rgb.Parse(Link).ReadableOn(bg, tint);
            var line = bg.Mix(accent, .45);
            var dark = ink.Mix(bg, .035);
            var shade = ink.Mix(Rgb.Black, .25);

            return new Dictionary<string, string>
            {
                ["ink-hover"] = ink.Mix(bg, .07).Hex,
                ["dark"] = dark.Hex,
                ["on-dark"] = bg.Mix(Rgb.White, .45).ReadableOn(dark).Hex,
                // White alphas for lines and washes on a dark surface. The same in every palette, but
                // declared here so the stylesheet has no colour of its own anywhere.
                ["on-dark-line"] = "rgba(255, 255, 255, .7)",
                ["on-dark-wash"] = "rgba(255, 255, 255, .1)",
                ["ink"] = ink.Hex,
                ["ink-2"] = ink.Mix(bg, .11).ReadableOn(bg, tint).Hex,
                ["muted"] = ink.Mix(bg, .25).ReadableOn(bg, tint).Hex,
                ["line"] = line.Hex,
                ["line-2"] = line.Mix(ink, .1).Hex,
                ["bg"] = bg.Hex,
                ["white"] = Rgb.White.Hex,
                ["mint"] = accent.Hex,
                ["mint-bar"] = bar.Hex,
                ["mint-tint"] = tint.Hex,
                ["mint-line"] = tint.Mix(accent, .48).Hex,
                ["mint-deep"] = deep.Hex,
                ["mint-text"] = ink.Mix(deep, .43).ReadableOn(tint, accent).Hex,
                ["placeholder"] = bg.Mix(accent, .3).Hex,
                ["overlay"] = $"rgba({shade.R}, {shade.G}, {shade.B}, .45)",
            };
        }
    }

    /// <summary>The tokens as the body of a <c>style</c> attribute: <c>--ink: #2A241E; --bg: …</c>.</summary>
    public string CssVariables => string.Join(" ", Tokens.Select(t => $"--{t.Key}: {t.Value};"));
}

/// <summary>An sRGB colour, 0-255 per channel.</summary>
public readonly record struct Rgb(int R, int G, int B)
{
    public static readonly Rgb Black = new(0, 0, 0);
    public static readonly Rgb White = new(255, 255, 255);

    /// <summary>Upper-case <c>#RRGGBB</c>, the form the stylesheet and the tests use.</summary>
    public string Hex => $"#{R:X2}{G:X2}{B:X2}";

    /// <summary>Hex, with or without a leading '#', in 3-, 6- or 8-digit form (the alpha is ignored).</summary>
    public static bool TryParse(string? hex, out Rgb colour)
    {
        colour = default;
        var value = (hex ?? string.Empty).Trim().TrimStart('#');

        if (value.Length == 3)
        {
            value = string.Concat(value.Select(c => new string(c, 2)));
        }

        if (value.Length is not (6 or 8)
            || int.TryParse(value[..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var packed) is false)
        {
            return false;
        }

        colour = new Rgb((packed >> 16) & 0xFF, (packed >> 8) & 0xFF, packed & 0xFF);

        return true;
    }

    public static Rgb Parse(string hex) => TryParse(hex, out var colour)
        ? colour
        : throw new ArgumentException($"'{hex}' is not a 3-, 6- or 8-digit hex colour.", nameof(hex));

    /// <summary>This colour moved <paramref name="amount" /> (0-1) of the way towards <paramref name="other" />.</summary>
    public Rgb Mix(Rgb other, double amount) => new(
        Channel(R, other.R, amount),
        Channel(G, other.G, amount),
        Channel(B, other.B, amount));

    /// <summary>
    ///     This colour, darkened or lightened in small steps until it reaches 4.5:1 against every
    ///     surface given. It heads for whichever of black and white stands out more on the first
    ///     surface - the one the text mostly sits on - and stops there if 4.5:1 cannot be reached.
    /// </summary>
    public Rgb ReadableOn(params Rgb[] surfaces)
    {
        var target = Contrast.Ratio(Black.Hex, surfaces[0].Hex) >= Contrast.Ratio(White.Hex, surfaces[0].Hex) ? Black : White;
        var colour = this;

        for (var step = 0; step < 20 && surfaces.Any(s => Contrast.Ratio(colour.Hex, s.Hex) < 4.5); step++)
        {
            colour = colour.Mix(target, .15);
        }

        return surfaces.Any(s => Contrast.Ratio(colour.Hex, s.Hex) < 4.5) ? target : colour;
    }

    private static int Channel(int from, int to, double amount) => (int)Math.Round(from + ((to - from) * amount));
}
