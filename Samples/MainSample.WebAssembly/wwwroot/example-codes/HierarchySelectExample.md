```razor
@inherits ExampleBase
@using MudBlazor.Extensions.Helper

<MudGrid>
    <MudItem xs="12">
        <MudExHierarchySelect @ref="ComponentRef"
                              TItem="TariffCode"
                              Items="@_codes"
                              KeyFunc="@(c => c.Code)"
                              ParentKeyFunc="@_parentOf"
                              CodeFunc="@(c => c.Code)"
                              TextFunc="@(c => c.Text)"
                              ItemFilter="@(_commonOnly ? _common : null)"
                              AllowSelectionOfNonEmptyNodes="@_allowParents"
                              SearchPlaceholder="Search by code or description"
                              Label="Goods"
                              HelperText="Choose a chapter, a heading or a subheading"
                              @bind-Value="_chosen" />
    </MudItem>
    <MudItem xs="12" Class="d-flex flex-wrap align-center gap-4">
        <MudSwitch @bind-Value="_allowParents" Color="Color.Primary" Label="@L["AllowSelectionOfNonEmptyNodes"]" />
        <MudSwitch @bind-Value="_commonOnly" Color="Color.Primary" Label="@L["Only common goods (ItemFilter)"]" />
        <MudText Typo="Typo.body2">@L["Chosen"]: <b>@(_chosen is null ? "-" : $"{_chosen.Code} {_chosen.Text}")</b></MudText>
    </MudItem>
</MudGrid>

@code {
    public record TariffCode(string Code, string Text, bool Common = true);

    private static readonly List<TariffCode> _codes =
    [
        new("01", "Live animals"),
        new("0101", "Live horses, asses, mules and hinnies"),
        new("010121", "Pure-bred breeding horses"),
        new("010129", "Other horses", Common: false),
        new("0102", "Live bovine animals"),
        new("010221", "Pure-bred breeding cattle"),
        new("010229", "Other cattle"),
        new("02", "Meat and edible meat offal"),
        new("0201", "Meat of bovine animals, fresh or chilled"),
        new("0202", "Meat of bovine animals, frozen", Common: false),
        new("03", "Fish and crustaceans"),
        new("0301", "Live fish"),
        new("0302", "Fish, fresh or chilled"),
        new("09", "Coffee, tea, mate and spices"),
        new("0901", "Coffee"),
        new("090111", "Coffee, not roasted, not decaffeinated"),
        new("090121", "Coffee, roasted, not decaffeinated"),
        new("0902", "Tea")
    ];

    // the codes make the tree: the parent of a code is its longest known prefix
    private readonly Func<TariffCode, object> _parentOf = MudExHierarchy.PrefixParentFunc(_codes, c => c.Code);
    private readonly Func<TariffCode, bool> _common = c => c.Common;
    private TariffCode _chosen;
    private bool _allowParents = true;
    private bool _commonOnly;
}

```
