using System.Globalization;

namespace JeInnovation.Web.Site.Theme;

/// <summary>
///     The five colours the editor picks on the Forside node's "Udseende" tab. Every other shade the
///     stylesheet uses - body text, lines, the dark hero gradient, the glow, shadows - is mixed from
///     these five by <see cref="Tokens" />, so a new colour never leaves a stray shade of the old one behind.
/// </summary>
/// <param name="Background">The cards and the white parts of the page.</param>
/// <param name="Text">Headings, body copy and the dark buttons. The dark hero is mixed from it.</param>
/// <param name="Accent">The light accent: the "Book et møde" pill, highlighted words on the dark hero, badges.</param>
/// <param name="Surface">The light surface every section sits on.</param>
/// <param name="Link">Links, dots, bullets and highlighted words on the light surface.</param>
public record ColorPalette(string Background, string Text, string Accent, string Surface, string Link)
{
    /// <summary>
    ///     "Skovgrøn", the approved JE Innovation scheme. What the pickers are filled with, and what a
    ///     blank or unreadable field falls back to - so a typo produces the approved design, not an
    ///     unstyled page.
    /// </summary>
    public static readonly ColorPalette Forest = new("#FFFFFF", "#0F1F1A", "#8BE6BC", "#F3F7F5", "#1E7A55");

    /// <summary>Every token <see cref="Tokens" /> defines. Names match the design's theme keys.</summary>
    public static readonly IReadOnlyList<string> TokenNames =
    [
        "bg", "white", "ink", "body", "muted", "line", "tint", "tint-2", "track", "cta",
        "acc", "acc2", "hero", "deep", "glow", "shadow", "shadow-strong",
        // White alphas for text, lines and washes on the dark hero and footer.
        "on-dark-muted", "on-dark-faint", "on-dark-line", "on-dark-border", "on-dark-wash",
    ];

    /// <summary>
    ///     The palette the editor's stored values describe. Each field on its own: a blank or
    ///     unparseable one takes the Skovgrøn colour, and the rest are kept.
    /// </summary>
    public static ColorPalette From(string? background, string? text, string? accent, string? surface, string? link) => new(
        Rgb.TryParse(background, out var bg) ? bg.Hex : Forest.Background,
        Rgb.TryParse(text, out var ink) ? ink.Hex : Forest.Text,
        Rgb.TryParse(accent, out var acc2) ? acc2.Hex : Forest.Accent,
        Rgb.TryParse(surface, out var tint) ? tint.Hex : Forest.Surface,
        Rgb.TryParse(link, out var acc) ? acc.Hex : Forest.Link);

    /// <summary>
    ///     Token name (without the leading <c>--</c>) to CSS value.
    ///     <para>
    ///         Text tokens are pushed darker (or lighter) until they clear WCAG AA on every surface they
    ///         are drawn on, so a picked colour that is too pale to read is corrected rather than shipped.
    ///         The mix ratios were fitted to the Skovgrøn scheme of the approved design.
    ///     </para>
    /// </summary>
    public IReadOnlyDictionary<string, string> Tokens
    {
        get
        {
            var bg = Rgb.Parse(Background);
            var tint = Rgb.Parse(Surface);

            var firstInk = Rgb.Parse(Text).ReadableOn(bg, Rgb.White, tint);
            var acc = Rgb.Parse(Link).ReadableOn(bg, tint);

            // The dark hero: the text colour with a fifth of the link green in it, kept dark enough
            // for white text; the deep end of the gradient and the footer are darker still.
            var hero = firstInk.Mix(acc, .2).ReadableOn(Rgb.White);
            var deep = hero.Mix(Rgb.Black, .62);

            // The light accent sits on the dark hero (highlighted words) and carries dark text (the pill).
            var acc2 = Rgb.Parse(Accent).ReadableOn(hero, deep);
            var ink = firstInk.ReadableOn(bg, Rgb.White, tint, acc2);

            var glow = acc2.Mix(acc, .35);

            return new Dictionary<string, string>
            {
                ["bg"] = bg.Hex,
                ["white"] = Rgb.White.Hex,
                ["ink"] = ink.Hex,
                ["body"] = ink.Mix(bg, .18).ReadableOn(bg, tint).Hex,
                ["muted"] = ink.Mix(bg, .355).ReadableOn(bg, tint).Hex,
                ["line"] = tint.Mix(ink, .075).Hex,
                ["tint"] = tint.Hex,
                ["tint-2"] = tint.Mix(ink, .022).Hex,
                ["track"] = tint.Mix(ink, .18).Hex,
                ["cta"] = tint.Mix(acc2, .08).Hex,
                ["acc"] = acc.Hex,
                ["acc2"] = acc2.Hex,
                ["hero"] = hero.Hex,
                ["deep"] = deep.Hex,
                ["glow"] = Rgba(glow, ".30"),
                ["shadow"] = Rgba(deep, ".45"),
                ["shadow-strong"] = Rgba(Rgb.Black, ".55"),
                // The same in every palette, but declared here so the stylesheet has no colour of its own.
                ["on-dark-muted"] = "rgba(255, 255, 255, .72)",
                ["on-dark-faint"] = "rgba(255, 255, 255, .55)",
                ["on-dark-line"] = "rgba(255, 255, 255, .14)",
                ["on-dark-border"] = "rgba(255, 255, 255, .3)",
                ["on-dark-wash"] = "rgba(255, 255, 255, .07)",
            };
        }
    }

    /// <summary>The tokens as the body of a <c>style</c> attribute: <c>--ink: #0F1F1A; --bg: …</c>.</summary>
    public string CssVariables => string.Join(" ", Tokens.Select(t => $"--{t.Key}: {t.Value};"));

    private static string Rgba(Rgb colour, string alpha) => $"rgba({colour.R}, {colour.G}, {colour.B}, {alpha})";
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
