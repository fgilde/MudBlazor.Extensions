using System.IO.Compression;
using System.Text;
using Bunit;
using Markdig;
using Microsoft.AspNetCore.Components;
using MudBlazor.Extensions.Components;
using MudBlazor.Extensions.Core;

namespace MudBlazor.Extensions.Tests.UnitTests.Tests.Components;

/// <summary>
/// A file of somebody else must not become a document of the application's origin (new tab, object, unsandboxed frame).
/// </summary>
public class FileDocumentOriginTests : IAsyncLifetime
{
    private const string BlobCall = "MudExUriHelper.createBlobUrlFromByteArray";
    private const string OpenMenuText = "Open in new browser tab";
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private readonly List<BunitContext> _contexts = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        foreach (var context in _contexts)
            await context.DisposeAsync();
    }

    public static TheoryData<string, string> Active => new()
    {
        { "x.html", "text/html" },
        { "x.png", "text/html" },
        { "x.html", "image/png" },
        { "noextension", "text/html" },
        { "X.HTML", "IMAGE/PNG" },
        { "x.html.", "text/plain" },
        { "x.html ", "text/plain" },
        { "x.txt", "text/html; charset=utf-8" },
        { "x.xhtml", "application/xhtml+xml" },
        { "x.svg", "image/svg+xml" },
        { "x.png", "image/svg+xml" },
        { "x.svg", "image/png" },
        { "x.xml", "text/xml" },
        { "feed.rss", "application/rss+xml" },
        { "data.bin", "application/octet-stream" },
        { "x.unknownthing", "text/plain" },
        { "noextension", null }
    };

    public static TheoryData<string, string> Inert => new()
    {
        { "a.png", "image/png" },
        { "A.JPG", "IMAGE/JPEG" },
        { "noextension", "image/png" },
        { "a.pdf", "application/pdf" },
        { "a.mp4", "video/mp4" },
        { "a.mp3", "audio/mpeg" },
        { "a.txt", "text/plain; charset=utf-8" },
        { "a.json", "application/json" }
    };

    private static MemoryStream Utf8(string content) => new(Encoding.UTF8.GetBytes(content));

    private BunitContext CreateContext()
    {
        var context = new BunitContext();
        _contexts.Add(context);
        context.Services.AddMudServicesWithExtensions();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.JSInterop.Setup<CssVariable[]>("MudExCssHelper.getCssVariables", _ => true).SetResult([]);
        context.JSInterop.Setup<bool>("eval", _ => true).SetResult(true);
        context.JSInterop.Setup<string>(BlobCall, _ => true).SetResult("blob:http://localhost/1");
        return context;
    }

    private static IRenderedComponent<MudExFileDisplay> Display(BunitContext context, string fileName, string contentType, byte[] content,
        Action<ComponentParameterCollectionBuilder<MudExFileDisplay>> configure = null)
        => context.Render<MudExFileDisplay>(p =>
        {
            p.Add(c => c.FileName, fileName).Add(c => c.ContentType, contentType).Add(c => c.ContentStream, new MemoryStream(content));
            configure?.Invoke(p);
        });

    private static List<string> BlobTypes(BunitContext context)
        => context.JSInterop.Invocations[BlobCall].Select(i => (string)i.Arguments[1]).ToList();

    private static List<object> Opened(BunitContext context)
        => context.JSInterop.Invocations["window.open"].Select(i => i.Arguments[0]).ToList();

    [Theory]
    [MemberData(nameof(Active))]
    public async Task ActiveFile_IsNotOpenedInATab_AndGetsNoRunnableBlob(string fileName, string contentType)
    {
        var context = CreateContext();
        var cut = Display(context, fileName, contentType, "<script>alert(1)</script>"u8.ToArray());

        await cut.InvokeAsync(() => cut.Instance.OpenFileInNewTabAsync());
        await cut.InvokeAsync(() => cut.Instance.DownloadFileAsync());

        Assert.Empty(Opened(context));
        // viewers of the file may make urls of their own, so every one counts
        Assert.All(BlobTypes(context), type => Assert.Equal("application/octet-stream", type));
    }

    [Theory]
    [MemberData(nameof(Inert))]
    public async Task InertFile_IsOpenedInATab_WithItsType(string fileName, string contentType)
    {
        var context = CreateContext();
        var cut = Display(context, fileName, contentType, [1, 2, 3], p => p.Add(c => c.ForceNativeRender, true));

        await cut.InvokeAsync(() => cut.Instance.OpenFileInNewTabAsync());

        Assert.Single(Opened(context));
        Assert.Contains(contentType, BlobTypes(context));
    }

    [Theory]
    [InlineData("x.html", "text/html", false)]
    [InlineData("a.txt", "text/plain", true)]
    public async Task Menu_OffersTheTabOnlyForInertFiles(string fileName, string contentType, bool offered)
    {
        var context = CreateContext();
        var popovers = context.Render<MudPopoverProvider>();
        var cut = Display(context, fileName, contentType, "x"u8.ToArray());
        await cut.InvokeAsync(() => cut.FindComponent<MoveContent>().Instance.ElementFoundChanged(false));

        await cut.InvokeAsync(() => cut.FindComponent<MudMenu>().Instance.OpenMenuAsync(EventArgs.Empty));

        popovers.WaitForAssertion(() => Assert.Contains("Info", popovers.Markup), Wait);
        Assert.Equal(offered, popovers.Markup.Contains(OpenMenuText));
    }

    [Fact]
    public void ForcedNativeRender_OfAnActiveFile_IsASandboxedFrame()
    {
        var context = CreateContext();
        var cut = Display(context, "x.html", "text/html", "<script>alert(1)</script>"u8.ToArray(), p => p.Add(c => c.ForceNativeRender, true));

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".mud-ex-file-display iframe")), Wait);
        Assert.Empty(cut.FindAll("object"));
        Assert.Equal("", cut.Find(".mud-ex-file-display iframe").GetAttribute("sandbox"));
        // opaque origin: a data url, never a blob url of the application
        Assert.StartsWith("data:text/html", cut.Find(".mud-ex-file-display iframe").GetAttribute("src"));
        Assert.Empty(BlobTypes(context));
    }

    [Fact]
    public void UnclaimedActiveFile_IsNotRenderedNatively()
    {
        var context = CreateContext();
        var asked = 0;
        var cut = Display(context, "x.unknownthing", "application/x-thing+xml", "<a/>"u8.ToArray(), p => p.Add(c => c.HandleContentErrorFunc, _ =>
        {
            asked++;
            return Task.FromResult(MudExFileDisplayContentErrorResult.Unhandled);
        }));

        cut.WaitForAssertion(() => Assert.Equal(1, asked), Wait);
        Assert.Empty(cut.FindAll("object, iframe"));
    }

    [Fact]
    public void InertFile_IsStillRenderedAsObject()
    {
        var context = CreateContext();
        var cut = Display(context, "a.txt", "text/plain", "x"u8.ToArray(), p => p.Add(c => c.ForceNativeRender, true));

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("object[data-id]")), Wait);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RenderInfos_OfAnActiveFile_AreASandboxedFrame(bool fallBackInIframe, bool withoutSandboxWanted)
    {
        var (tag, attributes) = MudExFileDisplay.GetFileRenderInfos("1", "https://example.org/x.html", "x.html", "text/html",
            fallBackInIframe: fallBackInIframe, sandBoxIframes: !withoutSandboxWanted);

        Assert.Equal("iframe", tag);
        Assert.Equal("", attributes["sandbox"]);
    }

    [Fact]
    public async Task AllowActiveContent_BringsTheOldBehaviourBack()
    {
        var context = CreateContext();
        var cut = Display(context, "x.html", "text/html", "x"u8.ToArray(), p => p.Add(c => c.ForceNativeRender, true).TryAdd("AllowActiveContent", true));

        await cut.InvokeAsync(() => cut.Instance.OpenFileInNewTabAsync());

        Assert.Single(Opened(context));
        Assert.Contains("text/html", BlobTypes(context));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("object[data-id]")), Wait);
    }

    [Fact]
    public void ZipEntry_ViewerKeepsTheHostsSettings()
    {
        var zip = new MemoryStream();
        using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, true))
        using (var entry = archive.CreateEntry("x.html").Open())
            entry.Write("<script>alert(1)</script>"u8);
        var context = CreateContext();
        context.Render<MudPopoverProvider>();
        var cut = Display(context, "a.zip", "application/zip", zip.ToArray(), p => p.Add(c => c.AllowOpenInNewTab, false));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindComponents<MudIconButton>().Where(b => b.Instance.Icon == Icons.Material.Filled.ZoomIn)), Wait);

        cut.FindComponents<MudIconButton>().First(b => b.Instance.Icon == Icons.Material.Filled.ZoomIn).Find("button").Click();

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindComponents<MudExFileDisplay>().Count + 1), Wait);
        var inner = cut.FindComponents<MudExFileDisplay>().Single().Instance;
        Assert.False(inner.AllowOpenInNewTab);
        Assert.DoesNotContain("text/html", BlobTypes(context));
    }

    [Fact]
    public void MailAttachment_ViewerKeepsTheHostsSettings()
    {
        const string mail = "Subject: s\r\nMIME-Version: 1.0\r\nContent-Type: multipart/mixed; boundary=b\r\n\r\n" +
                            "--b\r\nContent-Type: text/plain\r\n\r\nbody\r\n" +
                            "--b\r\nContent-Type: text/html\r\nContent-Disposition: attachment; filename=x.html\r\n\r\n<p>x</p>\r\n--b--\r\n";
        var context = CreateContext();
        context.Render<MudPopoverProvider>();
        var cut = Display(context, "m.eml", "message/rfc822", Encoding.ASCII.GetBytes(mail), p => p.Add(c => c.AllowOpenInNewTab, false));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".mud-chip")), Wait);

        cut.Find(".mud-chip").Click();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindComponents<MudExFileDisplay>()), Wait);
        Assert.False(cut.FindComponents<MudExFileDisplay>().First().Instance.AllowOpenInNewTab);
    }

    [Fact]
    public void ImageViewer_MakesNoRunnableBlobOfAFalselyTypedImage()
    {
        var context = CreateContext();
        context.Render<MudPopoverProvider>();

        context.Render<MudExImageViewer>(p => p.TryAdd("FileDisplayInfos", new FileInfos("x.png", "text/html", Utf8("<p/>"))));

        Assert.DoesNotContain("text/html", BlobTypes(context));
        Assert.NotEmpty(BlobTypes(context));
    }

    [Fact]
    public void MarkdownViewer_ChecksLinksAlsoWithAPipelineOfTheDeveloper()
    {
        var context = CreateContext();
        context.Render<MudPopoverProvider>();
        var file = new FileInfos("a.md", "text/markdown", Utf8("[a](javascript:alert(1)) ![b](javascript:alert(2)) **done**"));

        var cut = context.Render<MudExFileDisplayMarkdown>(p => p.Add(c => c.FileDisplayInfos, file)
            .Add(c => c.MarkdownPipeline, new MarkdownPipelineBuilder().UseAdvancedExtensions().Build()));

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".mud-markdown-body b")), Wait);
        Assert.DoesNotContain(cut.FindAll("[href], [src]"), e => (e.GetAttribute("href") ?? e.GetAttribute("src")).StartsWith("javascript"));
    }

    private sealed record FileInfos(string FileName, string ContentType, Stream ContentStream) : IMudExFileDisplayInfos
    {
        public string Url => null;
    }
}
