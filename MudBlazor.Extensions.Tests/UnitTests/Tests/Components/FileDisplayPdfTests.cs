using Bunit;
using Gotho.BlazorPdf.MudBlazor;
using MudBlazor.Extensions.Components;
using Nextended.Blazor.Helper;

namespace MudBlazor.Extensions.Tests.UnitTests.Tests.Components;

public class FileDisplayPdfTests
{
    private sealed record FileInfos(string FileName, string ContentType, string Url) : IMudExFileDisplayInfos
    {
        public Stream ContentStream => null;
    }

    [Fact]
    public void HideThumbnails_CanBeSetThroughParametersForSubControls()
    {
        // MudExFileDisplay only forwards ParametersForSubControls entries that are valid parameters of the viewer
        Assert.True(ComponentRenderHelper.IsValidParameter(typeof(MudExFileDisplayPdf), nameof(MudExFileDisplayPdf.HideThumbnails), true));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HideThumbnails_IsForwardedToThePdfViewer(bool hide)
    {
        await using var context = new TestContext();
        context.Services.AddMudServicesWithExtensions();
        context.JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = context.Render<MudExFileDisplayPdf>(parameters => parameters
            .Add(c => c.FileDisplayInfos, new FileInfos("doc.pdf", "application/pdf", "https://example.org/doc.pdf"))
            .Add(c => c.HideThumbnails, hide));

        // the viewer renders after the Gotho module was loaded in OnAfterRenderAsync
        cut.WaitForState(() => cut.FindComponents<MudPdfViewer>().Count > 0);
        Assert.Equal(hide, cut.FindComponent<MudPdfViewer>().Instance.HideThumbnails);
    }
}
