namespace MudBlazor.Extensions.Helper;

/// <summary>
/// Builds parent links for trees that exist only in codes, like customs tariff numbers ("01" › "0101" › "010121"):
/// the parent of a code is the longest other code that starts it.
/// </summary>
public static class MudExHierarchy
{
    /// <summary>The parent code of every code (null at the top). Codes are trimmed and compared without case; the result holds the codes as given.</summary>
    public static Dictionary<string, string> PrefixParents(IEnumerable<string> codes)
    {
        var all = (codes ?? []).Select(Normalize).Where(c => c.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var parents = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var code in all)
        {
            string parent = null;
            for (var length = code.Length - 1; length > 0 && parent is null; length--)
            {
                if (all.TryGetValue(code[..length], out var found))
                    parent = found;
            }

            parents[code] = parent;
        }

        return parents;
    }

    /// <summary>
    /// A parent key function for <see cref="Components.MudExHierarchySelect{T}.ParentKeyFunc"/> from the items' codes (see <see cref="PrefixParents"/>).
    /// Use it with a key function that returns the trimmed code: <c>KeyFunc="i =&gt; i.Code.Trim()"</c>.
    /// </summary>
    public static Func<T, object> PrefixParentFunc<T>(IEnumerable<T> items, Func<T, string> codeFunc)
    {
        var parents = PrefixParents((items ?? []).Select(codeFunc));
        return item => parents.GetValueOrDefault(Normalize(codeFunc(item)));
    }

    private static string Normalize(string code) => code?.Trim() ?? string.Empty;
}
