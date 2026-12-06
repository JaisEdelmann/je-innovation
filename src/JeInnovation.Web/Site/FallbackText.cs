namespace JeInnovation.Web.Site;

/// <summary>
///     The "her egen tekst, ellers navnet" fallback the views need.
///     <para>
///         Umbraco returns the empty string - not null - for a textstring the editor left alone, so
///         <c>Value&lt;string&gt;("linkText") ?? link.Name</c> never reaches the name: the link
///         renders with no text, and the same pattern on an image renders <c>alt=""</c>. Everything
///         that falls back to a name goes through here instead.
///     </para>
/// </summary>
public static class FallbackText
{
    /// <summary>
    ///     The first candidate that actually says something, or null when none of them does - so a
    ///     view can leave the attribute off entirely rather than write an empty one.
    /// </summary>
    public static string? First(params string?[] candidates)
        => candidates.FirstOrDefault(c => string.IsNullOrWhiteSpace(c) is false);
}
