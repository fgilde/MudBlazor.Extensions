using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Extensions.Components;

namespace MudBlazor.Extensions.Tests.UnitTests.Tests.Components;

public class SelectValidationThreadTests
{
    private sealed class Model
    {
        public string Value { get; set; }
    }

    [Fact]
    public async Task Changing_the_selection_validates_on_the_renderer()
    {
        // the validation after a change of SelectedValues ran on a thread pool thread: it changed the EditContext while a render read it
        // (NullReferenceException in EditContext.GetValidationMessages under Blazor Server and bUnit)
        await using var context = new TestContext();
        context.Services.AddMudServicesWithExtensions();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var model = new Model();
        var editContext = new EditContext(model);
        var dispatcher = context.Renderer.Dispatcher;
        var validated = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        editContext.OnFieldChanged += (_, _) => validated.TrySetResult(dispatcher.CheckAccess());

        var cut = context.Render<CascadingValue<EditContext>>(p => p
            .Add(c => c.Value, editContext)
            .AddChildContent<MudExSelect<string>>(s => s
                .Add(c => c.MultiSelection, true)
                .Add(c => c.ItemCollection, ["a", "b"])
                .Add(c => c.For, () => model.Value)));
        var select = cut.FindComponent<MudExSelect<string>>();

        await cut.InvokeAsync(() => select.Instance.SelectedValues = ["a"]);

        var onRenderer = await validated.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(onRenderer, "the validation after a selection change has to run on the renderer's dispatcher");
    }
}
