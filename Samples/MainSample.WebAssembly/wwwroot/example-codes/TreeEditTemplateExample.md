```razor
@inherits ExampleBase

<MudText Typo="Typo.body2" Class="mb-3">
    @L["A navigation editor: every node shows its link, the menu has a Duplicate action, the Home entry is pinned to the top and menus are at most two levels deep. CanChange enforces both rules, so drop targets and menu entries that would break them are disabled."]
</MudText>

<MudPaper Outlined="true" Class="pa-2" Style="max-width: 640px; min-height: 300px;">
    <MudExTreeEdit @ref="_tree"
                   T="MenuEntry"
                   Items="@_menu"
                   ChildrenSelector="@(e => e.Children)"
                   TextFunc="@(e => e.Title)"
                   SetText="@((e, title) => e.Title = title)"
                   CreateNode="@(parent => new MenuEntry { Title = L["New link"], Url = "/" })"
                   CreateGroup="@(parent => new MenuEntry { Title = L["New menu"], Children = new() })"
                   IconFunc="@(e => e.Children != null ? Icons.Material.Outlined.Menu : Icons.Material.Outlined.Link)"
                   CanChange="@CanChange"
                   FilterMode="MudBlazor.Extensions.Components.ObjectEdit.PropertyFilterMode.Disabled"
                   InitiallyExpanded="true"
                   Dense="true">
        <NodeTemplate>
            <div class="d-flex align-center gap-2">
                <MudText Typo="Typo.body2">@context.Title</MudText>
                @if (context.Url != null)
                {
                    <MudChip T="string" Size="Size.Small" Variant="Variant.Text" Color="Color.Info">@context.Url</MudChip>
                }
                @if (context.Pinned)
                {
                    <MudIcon Icon="@Icons.Material.Filled.PushPin" Size="Size.Small" Color="Color.Warning" />
                }
            </div>
        </NodeTemplate>
        <NodeActions>
            <MudMenuItem Icon="@Icons.Material.Outlined.ContentCopy" OnClick="@(() => DuplicateAsync(context))">@L["Duplicate"]</MudMenuItem>
        </NodeActions>
    </MudExTreeEdit>
</MudPaper>

@code {
    public class MenuEntry
    {
        public string Title { get; set; }
        public string Url { get; set; }
        public bool Pinned { get; set; }
        public List<MenuEntry> Children { get; set; }
    }

    private MudExTreeEdit<MenuEntry> _tree;

    private readonly List<MenuEntry> _menu =
    [
        new() { Title = "Home", Url = "/", Pinned = true },
        new() { Title = "Products", Children = [new() { Title = "Tree edit", Url = "/tree-edit" }, new() { Title = "Org chart", Url = "/org-chart" }] },
        new() { Title = "About", Children = [new() { Title = "Team", Url = "/team" }] },
        new() { Title = "Contact", Url = "/contact" }
    ];

    protected override void OnAfterRender(bool firstRender)
    {
        if (firstRender) ComponentRef = _tree;
    }

    private bool CanChange(MudExTreeEditChange<MenuEntry> change)
    {
        // Home stays where it is, and nothing gets in front of it.
        if (change.Node.Pinned && change.Kind is MudExTreeEditChangeKind.Moved or MudExTreeEditChangeKind.Removed)
            return false;
        if (change.NewParent == null && change.NewIndex == 0 && change.Kind is MudExTreeEditChangeKind.Moved or MudExTreeEditChangeKind.Added)
            return false;
        // Two levels: a menu only goes to the root, a link at most into a root menu.
        if (change.NewParent != null && (change.Node.Children != null || _tree.ParentOf(change.NewParent) != null))
            return false;
        return true;
    }

    private Task DuplicateAsync(MenuEntry entry)
    {
        var copy = new MenuEntry { Title = $"{entry.Title} (copy)", Url = entry.Url, Children = entry.Children == null ? null : new() };
        return _tree.InsertAsync(copy, _tree.ParentOf(entry), _tree.IndexOf(entry) + 1);
    }
}

```
