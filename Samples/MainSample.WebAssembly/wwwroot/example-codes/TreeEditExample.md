```razor
@using MudBlazor.Extensions.Core.Enums
@inherits ExampleBase

<MudToolBar Dense="true" WrapContent="true" Class="gap-2">
    <MudSwitch T="bool" @bind-Value="_readOnly" Color="Color.Primary" Label="@L["Read only"]" />
    <MudSwitch T="bool" @bind-Value="_dense" Color="Color.Primary" Label="@L["Dense"]" />
    <MudSwitch T="bool" @bind-Value="_confirmDelete" Color="Color.Primary" Label="@L["Confirm delete"]" />
    <MudSpacer />
    <MudExEnumSelect Variant="Variant.Outlined" Margin="Margin.Dense" TEnum="TreeViewMode" @bind-Value="@_viewMode" Label="ViewMode" Style="max-width: 220px" />
</MudToolBar>

<MudGrid>
    <MudItem xs="12">
        <MudPaper Outlined="true" Class="pa-2" Style="min-height: 380px; max-height: 520px; overflow: auto;">
            <MudExTreeEdit @ref="ComponentRef"
                           T="Entry"
                           Items="@_items"
                           ChildrenSelector="@(e => e.Children)"
                           TextFunc="@(e => e.Name)"
                           SetText="@((e, name) => e.Name = name)"
                           CreateNode="@(_ => new Entry { Name = L["New page"] })"
                           CreateGroup="@(_ => new Entry { Name = L["New folder"], Children = new() })"
                           @bind-SelectedNode="_selected"
                           @bind-ViewMode="_viewMode"
                           TreeViewModeToggleComponent="TreeViewModeToggleComponent.ToggleButton"
                           ReadOnly="@_readOnly"
                           Dense="@_dense"
                           ConfirmDelete="@_confirmDelete"
                           InitiallyExpanded="true"
                           Changed="@OnChanged" />
        </MudPaper>
    </MudItem>
    <MudItem xs="12">
        <MudText Typo="Typo.subtitle2">@L["Selected"]: @(_selected?.Name ?? "-")</MudText>
        <MudText Typo="Typo.caption" Class="d-block mb-2">
            @L["Keyboard: F2 rename, Del delete, Ctrl+Up/Down move, Ctrl+Right indent, Ctrl+Left outdent, Enter select, Right and Left open and close."]
        </MudText>
        <MudText Typo="Typo.subtitle2">@L["Events"]</MudText>
        <MudPaper Outlined="true" Class="pa-2" Style="max-height: 200px; overflow: auto;">
            @foreach (var line in _log)
            {
                <MudText Typo="Typo.caption" Class="d-block">@line</MudText>
            }
        </MudPaper>
    </MudItem>
</MudGrid>

@code {
    // A node is a folder when Children is a list, a page when it is null.
    public class Entry
    {
        public string Name { get; set; }
        public List<Entry> Children { get; set; }
    }

    private TreeViewMode _viewMode = TreeViewMode.Default;
    private bool _readOnly;
    private bool _dense;
    private bool _confirmDelete = true;
    private Entry _selected;
    private readonly List<string> _log = new();

    private readonly List<Entry> _items =
    [
        new() { Name = "Getting started", Children = [new() { Name = "Installation" }, new() { Name = "Configuration" }] },
        new() { Name = "Components", Children =
        [
            new() { Name = "Inputs", Children = [new() { Name = "Text field" }, new() { Name = "Select" }] },
            new() { Name = "Tree edit" },
            new() { Name = "Dialogs" }
        ] },
        new() { Name = "Changelog" }
    ];

    private void OnChanged(MudExTreeEditChange<Entry> change)
    {
        var line = change.Kind switch
        {
            MudExTreeEditChangeKind.Moved => $"Moved {change.Node.Name}: {change.OldParent?.Name ?? "root"}[{change.OldIndex}] -> {change.NewParent?.Name ?? "root"}[{change.NewIndex}]",
            MudExTreeEditChangeKind.Renamed => $"Renamed {change.OldText} -> {change.NewText}",
            MudExTreeEditChangeKind.Added => $"Added {change.Node.Name} to {change.NewParent?.Name ?? "root"}",
            _ => $"Removed {change.Node.Name} from {change.OldParent?.Name ?? "root"}"
        };
        _log.Insert(0, line);
    }
}

```
