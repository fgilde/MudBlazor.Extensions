```razor
@inherits ExampleBase
@using MudBlazor.Extensions.Options

<MudForm @ref="_form" @bind-IsValid="_valid">
    <MudGrid>
        <MudItem xs="12">
            <MudExHierarchySelect @ref="ComponentRef"
                                  TItem="Place"
                                  Items="@_world"
                                  ChildrenSelector="@(p => p.Children)"
                                  TextFunc="@(p => p.Name)"
                                  Label="Office"
                                  Required="true"
                                  RequiredError="Choose an office"
                                  Variant="Variant.Filled"
                                  Dense="true"
                                  LevelAnimation="AnimationType.Fade"
                                  @bind-Value="_office">
                <ItemTemplate>
                    <div class="d-flex align-center gap-2">
                        <MudIcon Icon="@(context.Children is null ? Icons.Material.Outlined.Apartment : Icons.Material.Outlined.Public)" Size="Size.Small" />
                        <span>@context.Name</span>
                    </div>
                </ItemTemplate>
            </MudExHierarchySelect>
        </MudItem>
        <MudItem xs="12" Class="d-flex align-center gap-4">
            <MudButton Variant="Variant.Outlined" Color="Color.Primary" OnClick="@(() => _form.Validate())">@L["Validate"]</MudButton>
            <MudText Typo="Typo.body2">@L["Valid"]: <b>@_valid</b></MudText>
        </MudItem>
    </MudGrid>
</MudForm>

@code {
    public record Place(string Name, List<Place> Children = null);

    private static readonly List<Place> _world =
    [
        new("Europe", [new("Germany", [new("Hamburg office"), new("Munich office")]), new("Netherlands", [new("Rotterdam office")])]),
        new("Asia", [new("China", [new("Shanghai office"), new("Shenzhen office")]), new("Singapore", [new("Singapore office")])]),
        new("Americas", [new("United States", [new("Chicago office"), new("Houston office")])])
    ];

    private MudForm _form;
    private bool _valid;
    private Place _office;
}

```
