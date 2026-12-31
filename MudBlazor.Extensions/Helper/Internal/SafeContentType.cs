namespace MudBlazor.Extensions.Helper.Internal;

/// <summary>
/// The content type of a file is written by somebody else: it goes into a blob, a data url, a type attribute or a style only
/// in the form this class returns, never as the raw string.
/// </summary>
internal static class SafeContentType
{
    internal const string Unknown = "application/octet-stream";

    // a type is at most 127 characters on each side of the slash; nothing real comes near this with its parameters
    private const int MaxLength = 255;

    /// <summary>
    /// "type/subtype" in lower case, followed by the charset if it is a plain one; null if <paramref name="contentType"/>
    /// is not exactly one type with well formed parameters.
    /// </summary>
    internal static string TryNormalize(string contentType)
    {
        // plain splitting, no regex: the string is written by somebody else and must not be able to take long
        if (contentType == null || contentType.Length > MaxLength || contentType.Any(char.IsControl))
            return null;
        var parts = contentType.Split(';');
        var names = parts[0].Trim(' ').Split('/');
        if (names.Length != 2 || !names.All(IsName))
            return null;

        string charset = null;
        foreach (var parameter in parts.Skip(1).Select(part => part.Trim(' ')).Where(part => part.Length > 0))
        {
            var equals = parameter.IndexOf('=');
            if (equals < 0)
                return null;
            var key = parameter[..equals];
            var value = parameter[(equals + 1)..];
            var quoted = value.Length > 1 && value[0] == '"' && value[^1] == '"';
            var inner = quoted ? value[1..^1] : value;
            // recorders report lists, also unquoted: "video/webm;codecs=vp8,opus"
            var valid = key.Equals("codecs", StringComparison.OrdinalIgnoreCase)
                ? inner.Split(',').All(codec => IsPlain(codec.StartsWith(' ') ? codec[1..] : codec))
                : IsToken(key) && (quoted ? inner.IndexOfAny(['"', '\\', ',']) < 0 : IsToken(value));
            if (!valid)
                return null;
            if (charset == null && key.Equals("charset", StringComparison.OrdinalIgnoreCase) && IsPlain(inner))
                charset = inner;
        }

        var type = $"{names[0]}/{names[1]}".ToLowerInvariant();
        return charset == null ? type : $"{type};charset={charset}";
    }

    private static bool IsName(string name) => name.Length > 0 && char.IsAsciiLetterOrDigit(name[0]) && name.All(c => char.IsAsciiLetterOrDigit(c) || ".+_-".Contains(c));

    private static bool IsPlain(string value) => value.Length > 0 && value.All(c => char.IsAsciiLetterOrDigit(c) || "._-".Contains(c));

    private static bool IsToken(string value) => value.Length > 0 && value.All(c => char.IsAsciiLetterOrDigit(c) || "!#$%&'*+.^_`|~-".Contains(c));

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
