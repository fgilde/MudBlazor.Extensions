using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Extensions.Components;
using MudBlazor.Extensions.Core;

namespace MudBlazor.Extensions.Tests.UnitTests.Tests.Components;

public class FileDisplayActionsTests : IAsyncLifetime
{
    private readonly List<TestContext> _contexts = [];
    private readonly Dictionary<IRenderedComponent<MudExFileDisplay>, IRenderedComponent<MudPopoverProvider>> _providers = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        foreach (var context in _contexts)
            await context.DisposeAsync();
    }

    private IRenderedComponent<MudExFileDisplay> Create(string fileName, string contentType,
        Action<ComponentParameterCollectionBuilder<MudExFileDisplay>> configure = null,
        Action<IServiceCollection> services = null)
    {
        var context = new TestContext();
        _contexts.Add(context);
        context.Services.AddMudServicesWithExtensions();
        services?.Invoke(context.Services);
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.JSInterop.Setup<CssVariable[]>("MudExCssHelper.getCssVariables", _ => true).SetResult([]);
        var provider = context.Render<MudPopoverProvider>();
        var display = context.Render<MudExFileDisplay>(p =>
        {
            p.Add(c => c.FileName, fileName)
                .Add(c => c.ContentType, contentType)
                .Add(c => c.Url, $"https://files.example/{fileName}")
                .Add(c => c.ForceNativeRender, true);
            configure?.Invoke(p);
        });
        display.InvokeAsync(() => display.FindComponent<MoveContent>().Instance.ElementFoundChanged(false)).GetAwaiter().GetResult();
        _providers[display] = provider;
        return display;
    }

    private string OpenMenu(IRenderedComponent<MudExFileDisplay> cut)
    {
        cut.Find(".mud-menu button").Click();
        _providers[cut].WaitForAssertion(() => Assert.Contains("mud-popover-open", _providers[cut].Markup));
        return _providers[cut].Markup;
    }

    private static MudExFileAction PdfAction(Func<IMudExFileDisplayInfos, Task> onClick = null) => new()
    {
        Label = "Open in PDF tools",
        Icon = Icons.Material.Filled.PictureAsPdf,
        Condition = MudExFileAction.ForContentTypes("application/pdf"),
        OnClick = onClick ?? (_ => Task.CompletedTask)
    };

    [Fact]
    public void ParameterAction_ShownOnlyWhenConditionMatches()
    {
        var pdf = Create("a.pdf", "application/pdf", p => p.Add(c => c.FileActions, [PdfAction()]));
        Assert.Contains("Open in PDF tools", OpenMenu(pdf));

        var text = Create("a.txt", "text/plain", p => p.Add(c => c.FileActions, [PdfAction()]));
        Assert.DoesNotContain("Open in PDF tools", OpenMenu(text));
    }

    [Fact]
    public void ActionWithoutCondition_ShownForEveryFile()
    {
        var action = new MudExFileAction { Label = "Share", OnClick = _ => Task.CompletedTask };
        var cut = Create("a.txt", "text/plain", p => p.Add(c => c.FileActions, [action]));
        Assert.Contains("Share", OpenMenu(cut));
    }

    [Fact]
    public void RegisteredAction_ShownInEveryDisplay_AndGetsTheFile()
    {
        IMudExFileDisplayInfos clicked = null;
        var cut = Create("report.pdf", "application/pdf",
            services: s => s.AddScoped(_ => PdfAction(f => { clicked = f; return Task.CompletedTask; })));

        OpenMenu(cut);
        _providers[cut].Find(".mud-ex-file-display-menu-item-custom").Click();

        Assert.NotNull(clicked);
        Assert.Equal("report.pdf", clicked.FileName);
        Assert.Equal("application/pdf", clicked.ContentType);
        Assert.Equal("https://files.example/report.pdf", clicked.Url);
    }

    [Fact]
    public void FailingAction_ShowsTheError()
    {
        var cut = Create("a.pdf", "application/pdf",
            p => p.Add(c => c.FileActions, [PdfAction(_ => throw new InvalidOperationException("tool offline"))]));

        OpenMenu(cut);
        _providers[cut].Find(".mud-ex-file-display-menu-item-custom").Click();

        cut.WaitForAssertion(() => Assert.Equal("tool offline", cut.Instance.ErrorMessage));
    }

    [Fact]
    public void ForContentTypes_MatchesWildcardsAndIgnoresMissingType()
    {
        var images = MudExFileAction.ForContentTypes("image/*");
        Assert.True(images(new MudExFileDisplayContentErrorResult { ContentType = "image/png" }));
        Assert.False(images(new MudExFileDisplayContentErrorResult { ContentType = "application/pdf" }));
        Assert.False(images(new MudExFileDisplayContentErrorResult()));
    }
}
