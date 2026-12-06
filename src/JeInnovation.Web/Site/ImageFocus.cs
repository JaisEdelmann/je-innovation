using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors.ValueConverters;
using Umbraco.Extensions;

namespace JeInnovation.Web.Site;

/// <summary>
///     Keeps the part of a picture the editor cares about in view, whatever the slot's shape.
///     Every image slot fills its box with <c>object-fit: cover</c>, which crops around the middle by
///     default; this turns the focal point set on the image in the media library into the matching
///     <c>object-position</c>, so a square card on a phone and a wide card on a desktop both crop
///     around the face or product rather than the centre. One picture serves every shape, so an
///     editor can pick any image for any slot.
/// </summary>
public static class ImageFocus
{
    /// <summary>
    ///     <c>"object-position: 30% 20%"</c>, or null when no focal point has been set - the centre is
    ///     then the browser's own default, and the attribute is left out.
    /// </summary>
    public static string? Style(MediaWithCrops? image)
    {
        if (image is null) return null;

        // A focal point set on this particular pick wins over the one on the media item itself.
        var point = image.LocalCrops?.FocalPoint
            ?? image.Content.Value<ImageCropperValue>(Constants.Conventions.Media.File)?.FocalPoint;

        if (point is null || (point.Left == 0.5m && point.Top == 0.5m)) return null;

        return FormattableString.Invariant($"object-position: {point.Left * 100:0.#}% {point.Top * 100:0.#}%");
    }
}
