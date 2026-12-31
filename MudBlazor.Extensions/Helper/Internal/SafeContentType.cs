using System.Text.RegularExpressions;

namespace MudBlazor.Extensions.Helper.Internal;

/// <summary>
/// The content type of a file is written by somebody else: it goes into a blob, a data url, a type attribute or a style only
/// in the form this class returns, never as the raw string.
/// </summary>
internal static class SafeContentType
{
    internal const string Unknown = "application/octet-stream";

    private const string Token = @"[A-Za-z0-9!#$%&'*+.^_`|~-]+";
    private const string Name = @"[A-Za-z0-9][A-Za-z0-9.+_-]*";
    // recorders report lists, also unquoted: "video/webm;codecs=vp8,opus"
    private const string Codecs = @"[A-Za-z0-9._-]+(?:, ?[A-Za-z0-9._-]+)*";

    private static readonly Regex Valid = new(
        $@"^ *(?<type>{Name}/{Name}) *(?:; *(?:(?i:codecs)=(?:{Codecs}|""{Codecs}"")|(?!(?i:codecs)=)(?<key>{Token})=(?<value>{Token}|""[^""\\,\x00-\x1f\x7f]*""))? *)*\z",
        RegexOptions.Compiled);

    private static readonly Regex Charset = new(@"^[A-Za-z0-9._-]+\z", RegexOptions.Compiled);

    /// <summary>
    /// "type/subtype" in lower case, followed by the charset if it is a plain one; null if <paramref name="contentType"/>
    /// is not exactly one type with well formed parameters.
    /// </summary>
    internal static string TryNormalize(string contentType)
    {
        var match = Valid.Match(contentType ?? string.Empty);
        if (!match.Success)
            return null;
        var type = match.Groups["type"].Value.ToLowerInvariant();
        var keys = match.Groups["key"].Captures;
        for (var i = 0; i < keys.Count; i++)
        {
            var value = match.Groups["value"].Captures[i].Value;
            if (keys[i].Value.Equals("charset", StringComparison.OrdinalIgnoreCase) && Charset.IsMatch(value))
                return $"{type};charset={value}";
        }
        return type;
    }

    /// <summary>
    /// <see cref="TryNormalize"/>, with application/octet-stream for everything that is not a content type
    /// </summary>
    internal static string Normalize(string contentType) => TryNormalize(contentType) ?? Unknown;

    /// <summary>
    /// Reads a base64 data url, also with a type like image/svg+xml or with parameters
    /// </summary>
    internal static bool TryReadDataUrl(string url, out byte[] bytes, out string contentType)
    {
        bytes = null;
        contentType = null;
        var comma = url?.StartsWith("data:", StringComparison.OrdinalIgnoreCase) == true ? url.IndexOf(',') : -1;
        if (comma < 0 || !url.AsSpan(0, comma).EndsWith(";base64", StringComparison.OrdinalIgnoreCase))
            return false;
        try
        {
            bytes = Convert.FromBase64String(url[(comma + 1)..]);
        }
        catch (FormatException)
        {
            return false;
        }
        contentType = TryNormalize(url[5..(comma - ";base64".Length)]);
        return true;
    }
}
