using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using MudBlazor.Extensions.Attribute;
using Nextended.Core;

using MudBlazor.Extensions.Helper.Internal;

namespace MudBlazor.Extensions.Components;

public partial class MudExFileDisplay
{
    // shown by the browser without running anything of the file; everything xml based (svg) is not
    private static readonly Regex InertType = new(@"^(application/(pdf|json)|text/(plain|csv)|(image|audio|video)/(?![a-z0-9.+_-]*(svg|xml))[a-z0-9.+_-]+)$", RegexOptions.Compiled);

    /// <summary>
    /// Shows every file as a document of your application (new tab, native object or frame without sandbox); only set this
    /// for files you trust, because their content can then run script as your application.
    /// </summary>
    [Parameter]
    [SafeCategory("Behavior")]
    public bool AllowActiveContent { get; set; }

    private bool MayShowAsDocument => AllowActiveContent || CanShowAsDocument(ContentType, FileName);

    /// <summary>
    /// The one rule for showing a file as a document of this application's origin: only types that cannot run script there.
    /// The content type has to say so, and a file name the MIME map knows must not say something else.
    /// </summary>
    internal static bool CanShowAsDocument(string contentType, string fileName)
    {
        if (!IsInert(SafeContentType.TryNormalize(contentType)))
            return false;
        var name = fileName?.TrimEnd('.', ' ') ?? string.Empty;
        if (!Path.HasExtension(name))
            return true;
        var byName = MimeType.GetMimeType(name);
        return string.IsNullOrEmpty(byName) || byName is SafeContentType.Unknown or "application/unknown" || IsInert(byName);

        static bool IsInert(string type) => type != null && InertType.IsMatch(type.Split(';')[0].ToLowerInvariant());
    }

    /// <summary>
    /// The type and kind of url to create for the content of a file, so that the url cannot run as this application
    /// </summary>
    internal static (string ContentType, bool UseBlob) UrlTypeFor(string contentType, string fileName, bool useBlob, bool allowActiveContent = false, bool framed = false)
    {
        var type = SafeContentType.Normalize(contentType);
        if (allowActiveContent || CanShowAsDocument(contentType, fileName))
            return (type, useBlob);
        // svg images and sandboxed frames need the real type: a data url is a document of no origin
        // without a type there is nothing to keep, and a media element does not play octet-stream from a data url
        var needsType = type != SafeContentType.Unknown
                        && (framed
                            || type.Contains("svg", StringComparison.Ordinal)
                            || fileName?.TrimEnd('.', ' ').EndsWith(".svg", StringComparison.OrdinalIgnoreCase) == true);
        return needsType ? (type, false) : (SafeContentType.Unknown, useBlob);
    }
}
