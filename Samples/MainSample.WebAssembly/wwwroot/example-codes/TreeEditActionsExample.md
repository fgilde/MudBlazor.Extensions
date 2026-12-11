```razor
@inherits ExampleBase

<MudText Typo="Typo.body2" Class="mb-3">
    @L["Actions chooses the built-in entries and shortcuts, here without rename and delete. With HideDisallowedActions the entries CanChange refuses (the pinned Home entry can not move) are left out instead of disabled."]
</MudText>

<MudSwitch T="bool" @bind-Value="_hide" Color="Color.Primary" Label="@L["HideDisallowedActions"]" />

<MudPaper Outlined="true" Class="pa-2" Style="max-width: 640px; min-height: 240px;">
    <MudExTreeEdit T="Entry"
                   Items="@_items"
                   ChildrenSelector="@(e => e.Children)"
                   TextFunc="@(e => e.Title)"
                   SetText="@((e, title) => e.Title = title)"
                   Actions="@(MudExTreeEditActions.All & ~(MudExTreeEditActions.Rename | MudExTreeEditActions.Delete))"
                   HideDisallowedActions="@_hide"
                   CanChange="@(c => c.Node.Title != "Home")"
                   FilterMode="MudBlazor.Extensions.Components.ObjectEdit.PropertyFilterMode.Disabled"
                   InitiallyExpanded="true"
                   Dense="true" />
</MudPaper>

@code {
    public class Entry(string title, params Entry[] children)
    {
        public string Title { get; set; } = title;
        public List<Entry> Children { get; set; } = children.ToList();
    }

    private bool _hide;
    private readonly List<Entry> _items = [new("Home"), new("Products", new("Tools"), new("Toys")), new("About")];
}

```
