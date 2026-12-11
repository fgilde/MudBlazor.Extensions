```razor
@inherits ExampleBase

<MudText Typo="Typo.body2" Class="mb-3">
    @L["Without a ChildrenSelector the editor is a reorderable list: drag a row above or below another one, or use Ctrl+Up and Ctrl+Down."]
</MudText>

<MudGrid>
    <MudItem xs="12">
        <MudPaper Outlined="true" Class="pa-2">
            <MudExTreeEdit @ref="ComponentRef"
                           T="Topic"
                           Items="@_agenda"
                           TextFunc="@(t => t.Title)"
                           SetText="@((t, title) => t.Title = title)"
                           CreateNode="@(_ => new Topic($"Topic {_agenda.Count + 1}"))"
                           FilterMode="MudBlazor.Extensions.Components.ObjectEdit.PropertyFilterMode.Disabled"
                           IconFunc="@(_ => Icons.Material.Outlined.DragIndicator)"
                           ConfirmDelete="false"
                           Changed="@(_ => StateHasChanged())" />
        </MudPaper>
    </MudItem>
    <MudItem xs="12">
        <MudText Typo="Typo.subtitle2">@L["The list, in order"]</MudText>
        <ol>
            @foreach (var topic in _agenda)
            {
                <li><MudText Typo="Typo.body2">@topic.Title</MudText></li>
            }
        </ol>
    </MudItem>
</MudGrid>

@code {
    public class Topic(string title)
    {
        public string Title { get; set; } = title;
    }

    private readonly List<Topic> _agenda = [new("Welcome"), new("Review last sprint"), new("Roadmap"), new("Questions")];
}

```
