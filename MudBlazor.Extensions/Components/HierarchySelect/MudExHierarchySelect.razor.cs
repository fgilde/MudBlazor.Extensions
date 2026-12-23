using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor.Extensions.Attribute;
using MudBlazor.Extensions.Helper;
using MudBlazor.Extensions.Options;

namespace MudBlazor.Extensions.Components;

/// <summary>
/// Chooses one item of a tree: a level at a time with a breadcrumb back up, any level can be chosen as a whole or narrowed down,
/// and a search over every level that shows each hit with its path. The field shows the chosen item with its path
/// ("01 Live animals › 0101 Horses"). The tree comes either as a flat list with <see cref="KeyFunc"/> and <see cref="ParentKeyFunc"/>
/// or as roots with a <see cref="ChildrenSelector"/>. Renders one level or at most <see cref="MaxItems"/> rows, so lists of thousands stay fast.
/// Keyboard: arrows move, Enter chooses, Right opens the children, Left goes up, Escape closes.
/// </summary>
/// <typeparam name="TItem">Type of the items.</typeparam>
public partial class MudExHierarchySelect<TItem>
{
    private readonly string _listId = "mud-ex-hierarchy-" + Guid.NewGuid().ToString("N")[..8];
    private object _builtFrom;
    private List<TItem> _all = [];
    private Dictionary<object, TItem> _byKey = [];
    private Dictionary<object, TItem> _parentOf = [];
    private Dictionary<object, List<TItem>> _children = [];
    private List<TItem> _roots = [];

    private bool _open;
    private string _text = string.Empty;
    private TItem _level;
    private List<TItem> _levelPath = [];
    private List<Row> _rows = [];
    private int _more;
    private int _active;
    private int _levelMove; // 1 forward, -1 back, 0 none
    private int _levelVersion;
    private MudTextField<string> _search;
    private MudTextField<string> _field;

    private sealed record Row(TItem Item, bool Whole);

    [Inject] private IScrollManager ScrollManager { get; set; }

    /// <summary>
    /// The items: every item of the tree in the order to show them when <see cref="ParentKeyFunc"/> is set (or a flat list without it),
    /// the top-level items when <see cref="ChildrenSelector"/> is set.
    /// </summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Data)]
    public IEnumerable<TItem> Items { get; set; }

    /// <summary>The children of an item (null or empty for a leaf); <see cref="Items"/> are then the roots.</summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Data)]
    public Func<TItem, IEnumerable<TItem>> ChildrenSelector { get; set; }

    /// <summary>The key of an item; defaults to the item itself.</summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Data)]
    public Func<TItem, object> KeyFunc { get; set; }

    /// <summary>
    /// The key of an item's parent in a flat <see cref="Items"/> list; null, or a key that is not among the items, makes it a top-level item.
    /// For codes whose parent is their longest prefix (01 › 0101 › 010121) use <see cref="MudExHierarchy.PrefixParentFunc{TItem}"/>.
    /// </summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Data)]
    public Func<TItem, object> ParentKeyFunc { get; set; }

    /// <summary>The text of an item; defaults to <see cref="object.ToString"/>.</summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Data)]
    public Func<TItem, string> TextFunc { get; set; }

    /// <summary>An optional short code shown as a chip before the text, in the path and the breadcrumb, and searched with the text.</summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Data)]
    public Func<TItem, string> CodeFunc { get; set; }

    /// <summary>
    /// Only items this returns true for are offered (e.g. only visible ones). The children of a left out item move up to its nearest offered ancestor.
    /// A chosen item that is left out still shows in the field.
    /// </summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Data)]
    public Func<TItem, bool> ItemFilter { get; set; }

    /// <summary>Own content for an item's text in the list; the code chip, path, check mark and children button stay.</summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Appearance)]
    public RenderFragment<TItem> ItemTemplate { get; set; }

    /// <summary>
    /// Set to true to allow selection of items with children, as in MudExTreeView: the level of a parent then starts with a row that chooses
    /// the parent as a whole. Off (default), only leaves can be chosen; choosing a parent, in a level or among the search hits, opens its children.
    /// </summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Behavior)]
    public bool AllowSelectionOfNonEmptyNodes { get; set; }

    /// <summary>
    /// The animation of a level change: forward (into the children) it enters from the right, back (breadcrumb, Left key) from the left.
    /// Null turns it off; it is left out anyway when the user prefers reduced motion.
    /// </summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Appearance)]
    public AnimationType? LevelAnimation { get; set; } = AnimationType.Slide;

    /// <summary>Duration of the <see cref="LevelAnimation"/>.</summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Appearance)]
    public TimeSpan LevelAnimationDuration { get; set; } = TimeSpan.FromMilliseconds(220);

    /// <summary>Shows a button that clears the chosen item.</summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Behavior)]
    public bool Clearable { get; set; } = true;

    /// <summary>Compact field and rows.</summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Appearance)]
    public bool Dense { get; set; }

    /// <summary>The most rows rendered at once (search hits or a level); a note tells how many more there are.</summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Behavior)]
    public int MaxItems { get; set; } = 100;

    /// <summary>Milliseconds the search waits after the last key stroke.</summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Behavior)]
    public int SearchDebounceInterval { get; set; } = 150;

    /// <summary>Placeholder of the search box.</summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Appearance)]
    public string SearchPlaceholder { get; set; } = "Search";

    /// <summary>Separator between the levels of a path.</summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Appearance)]
    public string PathSeparator { get; set; } = " › ";

    /// <summary>Whether the field shows the chosen item with its parents (default) or the item alone.</summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Appearance)]
    public bool ShowPathInField { get; set; } = true;

    /// <summary>Shows the keyboard hints below the list (hidden on narrow screens anyway).</summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Appearance)]
    public bool ShowKeyboardHints { get; set; } = true;

    /// <summary>Maximum height of the list in pixels.</summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Appearance)]
    public int ListMaxHeight { get; set; } = 320;

    /// <summary>Additional classes for the dropdown panel.</summary>
    [Parameter, SafeCategory(CategoryTypes.FormComponent.Appearance)]
    public string PopoverClass { get; set; }

    /// <summary>Whether the dropdown is open.</summary>
    public bool IsOpen => _open;

    /// <summary>The chosen item with its path, e.g. "01 Live animals › 0101 Horses".</summary>
    public string Shown => ReadValue is null ? null
        : ShowPathInField ? string.Join(PathSeparator, Ancestors(ReadValue).Append(ReadValue).Select(Caption)) : Caption(ReadValue);

    // the inner field does not validate on its own (the select does), so the asterisk goes into the label
    private string FieldLabel => Required && !string.IsNullOrEmpty(Label) ? $"{TryLocalize(Label)} *" : TryLocalize(Label);

    private string LevelClass => _levelMove switch { > 0 => "mud-ex-level-forward", < 0 => "mud-ex-level-back", _ => null };

    // the target position is mirrored: CenterLeft enters from the right
    private string LevelStyle => LevelAnimation is { } animation && _levelMove != 0
        ? $"animation:{animation.GetAnimationCssStyle(LevelAnimationDuration, AnimationDirection.In, AnimationTimingFunction.EaseOut,
            _levelMove > 0 ? DialogPosition.CenterLeft : DialogPosition.CenterRight)}"
        : null;

    private bool Searching => _text.Trim().Length > 0;

    private bool CanClear => ReadValue is not null && Clearable && !Disabled && !ReadOnly;

    private Dictionary<string, object> SearchAttributes => new()
    {
        ["aria-controls"] = _listId,
        ["aria-activedescendant"] = _rows.Count > 0 ? RowId(_active) : null,
        ["data-hierarchy-search"] = "true"
    };

    /// <inheritdoc />
    protected override IConverter<TItem, string> GetDefaultConverter() => new MudExDefaultConverter<TItem>(Caption, null);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        var source = (Items, ChildrenSelector, KeyFunc, ParentKeyFunc, ItemFilter);
        if (!Equals(_builtFrom, source))
        {
            _builtFrom = source;
            Build();
        }
    }

    /// <summary>Builds the tree again, e.g. after <see cref="Items"/> changed in place.</summary>
    public void Refresh()
    {
        Build();
        if (_open)
            ShowLevel(_level is not null && _byKey.ContainsKey(KeyOf(_level)) ? _level : default);
        StateHasChanged();
    }

    /// <summary>Opens the dropdown at the level of the chosen item.</summary>
    public async Task OpenAsync()
    {
        if (Disabled || ReadOnly || _open)
            return;

        _open = true;
        _text = string.Empty;
        // opens where the chosen item is: its level, so its siblings and the way back up are at hand
        var value = ReadValue;
        var parent = value is not null && _parentOf.TryGetValue(KeyOf(value), out var up) ? up : default;
        ShowLevel(parent);
        if (value is not null && _rows.FindIndex(r => !r.Whole && SameItem(r.Item, value)) is >= 0 and var index)
            _active = index;

        StateHasChanged();
        await Task.Yield();
        await ScrollToActiveAsync();
    }

    /// <summary>Closes the dropdown.</summary>
    public void Close() => _open = false;

    private void Build()
    {
        var rawParent = new Dictionary<object, object>();
        var allByKey = new Dictionary<object, TItem>();
        var order = new List<TItem>();

        void Add(TItem item, object parentKey)
        {
            var key = KeyOf(item);
            if (!allByKey.TryAdd(key, item))
                return; // a repeated key (or a cycle through the children) is taken once
            order.Add(item);
            if (parentKey is not null)
                rawParent[key] = parentKey;
            if (ChildrenSelector?.Invoke(item) is { } children)
                foreach (var child in children)
                    Add(child, key);
        }

        foreach (var item in Items ?? [])
            Add(item, ChildrenSelector is null ? ParentKeyFunc?.Invoke(item) : null);

        bool Offered(TItem item) => ItemFilter?.Invoke(item) ?? true;

        _all = order.Where(Offered).ToList();
        _byKey = _all.ToDictionary(KeyOf);
        _parentOf = [];
        _children = [];
        _roots = [];
        foreach (var item in _all)
        {
            var key = KeyOf(item);
            // the nearest offered ancestor: a left out parent hands its children up
            var seen = new HashSet<object> { key };
            var parent = rawParent.GetValueOrDefault(key);
            while (parent is not null && seen.Add(parent) && !_byKey.ContainsKey(parent) && allByKey.ContainsKey(parent))
                parent = rawParent.GetValueOrDefault(parent);

            if (parent is not null && !Equals(parent, key) && _byKey.TryGetValue(parent, out var parentItem))
            {
                _parentOf[key] = parentItem;
                (_children.TryGetValue(parent, out var list) ? list : _children[parent] = []).Add(item);
            }
            else
            {
                _roots.Add(item);
            }
        }
    }

    private object KeyOf(TItem item) => KeyFunc?.Invoke(item) ?? item;

    private bool SameItem(TItem a, TItem b) => a is not null && b is not null && Equals(KeyOf(a), KeyOf(b));

    private bool IsChosen(TItem item) => SameItem(item, ReadValue);

    private string TextOf(TItem item) => item is null ? null : TextFunc?.Invoke(item) ?? item.ToString();

    private string CodeOf(TItem item) => item is null ? null : CodeFunc?.Invoke(item);

    private string Caption(TItem item) => CodeOf(item) is { Length: > 0 } code ? $"{code} {TextOf(item)}" : TextOf(item);

    private string CodeOrText(TItem item) => CodeOf(item) is { Length: > 0 } code ? code : TextOf(item);

    private int ChildCount(TItem item) => _children.TryGetValue(KeyOf(item), out var list) ? list.Count : 0;

    private string RowId(int index) => $"{_listId}-{index}";

    /// <summary>The offered parents of an item from the top down.</summary>
    public IReadOnlyList<TItem> Ancestors(TItem item)
    {
        var path = new List<TItem>();
        var seen = new HashSet<object> { KeyOf(item) };
        while (_parentOf.TryGetValue(KeyOf(item), out var up) && seen.Add(KeyOf(up)))
        {
            path.Insert(0, up);
            item = up;
        }

        return path;
    }

    private async Task AdornmentAsync()
    {
        if (CanClear)
        {
            await ChooseAsync(default);
            return;
        }

        await OpenAsync();
    }

    private async Task FieldKeyAsync(KeyboardEventArgs e)
    {
        if (e.Key is "ArrowDown" or "Enter" or " ")
            await OpenAsync();
        else if (e.Key is "Delete" or "Backspace" && CanClear)
            await ChooseAsync(default);
    }

    private void GoTo(TItem level)
    {
        var from = _levelPath.Count;
        var to = level is null ? 0 : Ancestors(level).Count + 1;
        _text = string.Empty;
        ShowLevel(level);
        _levelMove = Math.Sign(to - from);
        _levelVersion++;
        _search?.FocusAsync();
    }

    private void ShowLevel(TItem level)
    {
        _levelMove = 0;
        _level = level;
        _levelPath = level is null ? [] : [.. Ancestors(level), level];
        var items = level is null ? _roots : _children.GetValueOrDefault(KeyOf(level)) ?? [];
        var rows = level is not null && AllowSelectionOfNonEmptyNodes ? new List<Row> { new(level, true) } : [];
        rows.AddRange(items.Take(MaxItems).Select(i => new Row(i, false)));
        _rows = rows;
        _more = Math.Max(0, items.Count - MaxItems);
        _active = 0;
    }

    private Task SearchAsync(string text)
    {
        _text = text ?? string.Empty;
        if (!Searching)
        {
            ShowLevel(_level);
            return Task.CompletedTask;
        }

        var terms = _text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var first = terms[0];
        var hits = _all.Where(i => terms.All(t => Matches(i, t)))
            // a code that starts with the text first (typing "0101" lists 0101 and what is below it), then a text that does, then the list's order
            .OrderBy(i => CodeOf(i)?.StartsWith(first, StringComparison.OrdinalIgnoreCase) == true ? 0
                : TextOf(i)?.StartsWith(first, StringComparison.OrdinalIgnoreCase) == true ? 1 : 2)
            .ToList();
        _levelMove = 0;
        _rows = [.. hits.Take(MaxItems).Select(i => new Row(i, false))];
        _more = Math.Max(0, hits.Count - MaxItems);
        _active = 0;
        return Task.CompletedTask;
    }

    private bool Matches(TItem item, string term) =>
        TextOf(item)?.Contains(term, StringComparison.OrdinalIgnoreCase) == true || CodeOf(item)?.Contains(term, StringComparison.OrdinalIgnoreCase) == true;

    private Task RowClickAsync(Row row)
    {
        if (!row.Whole && !AllowSelectionOfNonEmptyNodes && ChildCount(row.Item) > 0)
        {
            GoTo(row.Item);
            return Task.CompletedTask;
        }

        return ChooseAsync(row.Item);
    }

    private async Task ChooseAsync(TItem item)
    {
        var wasOpen = _open;
        _open = false;
        await SetValueAndUpdateTextAsync(item);
        if (wasOpen && _field is not null)
            await _field.FocusAsync();
    }

    private async Task KeyAsync(KeyboardEventArgs e)
    {
        switch (e.Key)
        {
            case "ArrowDown" when _rows.Count > 0:
                _active = Math.Min(_active + 1, _rows.Count - 1);
                await ScrollToActiveAsync();
                break;
            case "ArrowUp" when _rows.Count > 0:
                _active = Math.Max(_active - 1, 0);
                await ScrollToActiveAsync();
                break;
            case "Enter" when _active < _rows.Count:
                await RowClickAsync(_rows[_active]);
                break;
            // the arrows move the caret while there is text
            case "ArrowRight" when !Searching && _active < _rows.Count && !_rows[_active].Whole && ChildCount(_rows[_active].Item) > 0:
                GoTo(_rows[_active].Item);
                break;
            case "ArrowLeft" when !Searching && _level is not null:
                var from = _level;
                GoTo(_levelPath.Count > 1 ? _levelPath[^2] : default);
                _active = Math.Max(0, _rows.FindIndex(r => !r.Whole && SameItem(r.Item, from)));
                break;
            case "Escape":
                Close();
                if (_field is not null)
                    await _field.FocusAsync();
                break;
        }
    }

    private async Task ScrollToActiveAsync()
    {
        if (_rows.Count > 0 && ScrollManager is not null)
            await ScrollManager.ScrollIntoViewAsync("#" + RowId(_active), ScrollBehavior.Auto);
    }
}
