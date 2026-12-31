using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using MudBlazor.Extensions.Attribute;
using Nextended.Core;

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
    /// Content type and name both have to say so; a name without an extension says nothing.
    /// </summary>
    internal static bool CanShowAsDocument(string contentType, string fileName)
    {
        var name = fileName?.TrimEnd('.', ' ') ?? string.Empty;
        return IsInert(contentType) && (!Path.HasExtension(name) || IsInert(MimeType.GetMimeType(name)));

        static bool IsInert(string type) => InertType.IsMatch(type?.Split(';')[0].Trim().ToLowerInvariant() ?? string.Empty);
    }

    /// <summary>
    /// The type and kind of url to create for the content of a file, so that the url cannot run as this application
    /// </summary>
    internal static (string ContentType, bool UseBlob) UrlTypeFor(string contentType, string fileName, bool useBlob, bool allowActiveContent = false, bool framed = false)
    {
        if (allowActiveContent || CanShowAsDocument(contentType, fileName))
            return (contentType, useBlob);
        // svg images and sandboxed frames need the real type: a data url is a document of no origin
        var needsType = framed
                        || contentType?.Contains("svg", StringComparison.OrdinalIgnoreCase) == true
                        || fileName?.TrimEnd('.', ' ').EndsWith(".svg", StringComparison.OrdinalIgnoreCase) == true;
        return needsType ? (contentType, false) : ("application/octet-stream", useBlob);
    }
}
