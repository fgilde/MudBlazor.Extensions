using System.IO.Compression;
using System.Text;
using Bunit;
using Markdig;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Extensions.Components;
using MudBlazor.Extensions.Core;
using MudBlazor.Extensions.Core.FileManager;
using MudBlazor.Extensions.Core.Enums;
using MudBlazor.Extensions.Services;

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
        { "noextension", null },
        // a content type that is not exactly one type/subtype with parameters is not a type at all
        { "a.txt", "text/plain;,text/html" },
        { "a.txt", "text/plain,text/html" },
        { "a.txt", "text/plain; charset=utf-8, text/html" },
        { "a.txt", "text/plain;x=a,text/html" },
        { "a.txt", "text/plain\r\ntext/html" },
        { "a.txt", "text/plain\n" },
        { "a.txt", "\ttext/plain" },
        { "a.txt", "text/plain text/html" },
        { "a.txt", "text/plain;codecs=a,text/html" },
        { "a.pdf", "application/pdf;,text/html" }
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
        { "a.json", "application/json" },
        // names the MIME map knows nothing about say nothing against an inert type
        { "photo.avif", "image/avif" },
        { "Report 2.5 final", "application/pdf" },
        { "a.pdf?sig=1", "application/pdf" },
        { "x.unknownthing", "text/plain" }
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
        Assert.Contains(contentType.ToLowerInvariant().Replace("; ", ";"), BlobTypes(context));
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ZipEntry_ViewerKeepsTheHostsSettings(bool allowActive)
    {
        var zip = new MemoryStream();
        using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, true))
        using (var entry = archive.CreateEntry("x.html").Open())
            entry.Write("<script>alert(1)</script>"u8);
        var context = CreateContext();
        context.Render<MudPopoverProvider>();
        var cut = Display(context, "a.zip", "application/zip", zip.ToArray(), p => p.Add(c => c.AllowOpenInNewTab, false).TryAdd("AllowActiveContent", allowActive));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindComponents<MudIconButton>().Where(b => b.Instance.Icon == Icons.Material.Filled.ZoomIn)), Wait);

        cut.FindComponents<MudIconButton>().First(b => b.Instance.Icon == Icons.Material.Filled.ZoomIn).Find("button").Click();

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindComponents<MudExFileDisplay>().Count + 1), Wait);
        var inner = cut.FindComponents<MudExFileDisplay>().Single().Instance;
        Assert.False(inner.AllowOpenInNewTab);
        Assert.Equal(allowActive, inner.AllowActiveContent);
        if (!allowActive)
            Assert.DoesNotContain("text/html", BlobTypes(context));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MailAttachment_ViewerKeepsTheHostsSettings(bool allowActive)
    {
        const string mail = "Subject: s\r\nMIME-Version: 1.0\r\nContent-Type: multipart/mixed; boundary=b\r\n\r\n" +
                            "--b\r\nContent-Type: text/plain\r\n\r\nbody\r\n" +
                            "--b\r\nContent-Type: text/html\r\nContent-Disposition: attachment; filename=x.html\r\n\r\n<p>x</p>\r\n--b--\r\n";
        var context = CreateContext();
        context.Render<MudPopoverProvider>();
        var cut = Display(context, "m.eml", "message/rfc822", Encoding.ASCII.GetBytes(mail), p => p.Add(c => c.AllowOpenInNewTab, false).TryAdd("AllowActiveContent", allowActive));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".mud-chip")), Wait);

        cut.Find(".mud-chip").Click();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindComponents<MudExFileDisplay>()), Wait);
        Assert.False(cut.FindComponents<MudExFileDisplay>().First().Instance.AllowOpenInNewTab);
        Assert.Equal(allowActive, cut.FindComponents<MudExFileDisplay>().First().Instance.AllowActiveContent);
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

    [Theory]
    [InlineData("text/plain", "a.txt", true)]
    [InlineData("text/plain;x=\"y\"", "a.txt", true)]
    [InlineData("image/png", null, true)]
    [InlineData("image/png", "a.svg", false)]
    [InlineData("text/plain", "a.html", false)]
    [InlineData("text/plain;,text/html", null, false)]
    [InlineData("image/svg+xml", "a.png", false)]
    [InlineData(null, "a.png", false)]
    [InlineData("", "a.png", false)]
    public void CanShowAsDocument_Table(string contentType, string fileName, bool expected)
        => Assert.Equal(expected, MudExFileDisplay.CanShowAsDocument(contentType, fileName));

    [Theory]
    [InlineData("Text/Plain ; Charset=UTF-8", "text/plain;charset=UTF-8")]
    [InlineData("text/plain;charset=u'x", "text/plain")]
    [InlineData("text/plain; charset=\"utf-8\"", "text/plain;charset=utf-8")]
    [InlineData("text/plain;x=\"'}\"", "text/plain")]
    [InlineData("video/webm; codecs=vp9", "video/webm")]
    [InlineData("video/webm;codecs=vp8,opus", "video/webm")]
    [InlineData("video/webm; codecs=\"vp8, opus\"", "video/webm")]
    [InlineData("text/plain;,text/html", "application/octet-stream")]
    [InlineData("image/png'); x", "application/octet-stream")]
    public void UrlType_IsNeverTheRawString_EvenWhenActiveContentIsAllowed(string contentType, string expected)
        => Assert.Equal(expected, MudExFileDisplay.UrlTypeFor(contentType, "a", true, allowActiveContent: true).ContentType);

    [Theory]
    [InlineData("text/plain;x=\"y\"", "object", "text/plain")]
    [InlineData("video/mp4;x=\"y\"", "video", "video/mp4")]
    [InlineData("audio/mpeg;x=\"y\"", "audio", "audio/mpeg")]
    public void RenderInfos_CarryTheNormalisedType(string contentType, string tag, string expected)
    {
        var infos = MudExFileDisplay.GetFileRenderInfos("1", "https://example.org/a", null, contentType);

        Assert.Equal(tag, infos.tag);
        Assert.Equal(expected, infos.attributes["type"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FileService_MakesUrlsWithTheNormalisedType(bool useBlob)
    {
        var context = CreateContext();
        var service = context.Services.GetRequiredService<MudExFileService>();

        var url = await service.CreateDataUrlAsync([1], "text/plain;,text/html", useBlob);

        if (useBlob)
            Assert.Equal("application/octet-stream", Assert.Single(BlobTypes(context)));
        else
            Assert.StartsWith("data:application/octet-stream;base64,", url);
    }

    [Theory]
    [InlineData("data:image/svg+xml;base64,PHN2Zy8+")]
    [InlineData("data:text/plain;charset=utf-8;base64,PHN2Zy8+")]
    public async Task FileService_ReadsItsOwnDataUrls(string url)
    {
        var service = CreateContext().Services.GetRequiredService<MudExFileService>();

        Assert.Equal("<svg/>"u8.ToArray(), await service.ReadBytesAsync(url));
    }

    [Fact]
    public void RedirectIntoAFrame_MakesTheUrlAgainWithTheType()
    {
        var context = CreateContext();
        var cut = Display(context, "a.bin", "application/x-unknown", [1], p => p.Add(c => c.HandleContentErrorFunc, _ =>
        {
            var result = MudExFileDisplayContentErrorResult.Handled;
            result.FallBackInIframe = true;
            return Task.FromResult(result);
        }));

        cut.WaitForAssertion(() => Assert.StartsWith("data:application/x-unknown;",
            cut.Find("iframe[data-id]").GetAttribute("src")), Wait);
    }

    [Theory]
    [InlineData("a.ttf", "font/ttf');}*{display:none}('", "data:font/ttf;base64,")]
    [InlineData("a.woff2", "text/html", "data:font/woff2;base64,")]
    [InlineData("a", "font/otf", "data:font/otf;base64,")]
    [InlineData("a", "font/x');}*{display:none}('", null)]
    public void FontViewer_WritesOnlyAKnownTypeIntoItsStyle(string fileName, string contentType, string expected)
    {
        var context = CreateContext();
        context.Render<MudPopoverProvider>();

        var cut = context.Render<MudExFileDisplayFont>(p => p.TryAdd("FileDisplayInfos", new FileInfos(fileName, contentType, Utf8("x"))));

        string Style() => cut.FindAll("style").FirstOrDefault(s => s.TextContent.Contains("@font-face"))?.TextContent;
        if (expected == null)
            Assert.Null(Style());
        else
            cut.WaitForAssertion(() => Assert.Contains($"url('{expected}", Style()), Wait);
        Assert.DoesNotContain("display:none", Style() ?? "");
    }

    [Fact]
    public void CidImage_WithABrokenType_AddsNoMarkup()
    {
        const string mail = "MIME-Version: 1.0\r\nContent-Type: multipart/related; boundary=b\r\n\r\n" +
                            "--b\r\nContent-Type: text/html\r\n\r\n<img src=\"cid:a\">\r\n" +
                            "--b\r\nContent-Type: image/png\" onerror=\"alert(1)\r\nContent-ID: <a>\r\nContent-Transfer-Encoding: base64\r\n\r\nAAAA\r\n--b--\r\n";
        var message = MudBlazor.Extensions.Helper.Internal.MimeMessage.Parse(mail);

        Assert.DoesNotContain("onerror", message.ResolveCidImages(message.HtmlBody));
    }

    [Fact]
    public void Svgz_GetsNoRunnableBlob()
    {
        var zipped = new MemoryStream();
        using (var gzip = new GZipStream(zipped, CompressionMode.Compress, true))
            gzip.Write("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"u8);
        var context = CreateContext();
        context.Render<MudPopoverProvider>();

        context.Render<MudExImageViewer>(p => p.TryAdd("FileDisplayInfos", new FileInfos("a.svgz", "image/svg+xml-compressed", new MemoryStream(zipped.ToArray()))));

        Assert.DoesNotContain(BlobTypes(context), type => type.Contains("svg"));
    }

    [Theory]
    [InlineData("a.mp3", "text/html")]
    [InlineData("a.mp3", "audio/mpeg;,text/html")]
    public void AudioPlayer_MakesNoRunnableBlob(string fileName, string contentType)
    {
        var context = CreateContext();
        context.Render<MudPopoverProvider>();

        context.Render<MudExAudioPlayer>(p => p.TryAdd("FileDisplayInfos", new FileInfos(fileName, contentType, Utf8("<p/>"))));

        Assert.Equal("application/octet-stream", Assert.Single(BlobTypes(context)));
    }

    private sealed class UploadProbe : MudExUploadEdit<UploadableFile>
    {
        public Task<string> Preview(UploadableFile file) => ResolvePreviewUrlAsync(file);
    }

    [Fact]
    public async Task UploadPreview_MakesNoRunnableBlob()
    {
        var context = CreateContext();
        context.Render<MudPopoverProvider>();
        var upload = context.Render<UploadProbe>().Instance;

        await upload.Preview(new UploadableFile { FileName = "a.html", ContentType = "text/html", Data = "<p/>"u8.ToArray() });

        Assert.Equal("application/octet-stream", Assert.Single(BlobTypes(context)));
    }

    [Fact]
    public void EInvoice_MakesNoRunnableBlobOfItsXml()
    {
        const string invoice = "<Invoice xmlns=\"urn:oasis:names:specification:ubl:schema:xsd:Invoice-2\"><ID>1</ID></Invoice>";
        var context = CreateContext();
        context.Render<MudPopoverProvider>();

        var cut = context.Render<MudExFileDisplayEInvoice>(p => p.TryAdd("FileDisplayInfos", new FileInfos("invoice.xml", "application/xml", Utf8(invoice))));

        cut.WaitForAssertion(() => Assert.NotEmpty(BlobTypes(context)), Wait);
        Assert.All(BlobTypes(context), type => Assert.Equal("text/plain", type));
    }

    [Theory]
    [InlineData(255, "image/")]
    [InlineData(256, "application/octet-stream")]
    public void ContentType_HasALengthLimit(int length, string expected)
        => Assert.StartsWith(expected, MudExFileDisplay.UrlTypeFor("image/" + new string('a', length - "image/".Length), "a", true).ContentType);

    public static TheoryData<string> Crafted => new()
    {
        "text/plain" + string.Concat(Enumerable.Repeat(";  ", 20)) + ",", // 71 characters
        "text/plain" + string.Concat(Enumerable.Repeat(";  ", 33333)) + ",", // 100010
        "text/plain;a=" + new string('a', 100_000),
        "image/" + new string('a', 100_000)
    };

    [Theory]
    [MemberData(nameof(Crafted))]
    public async Task CraftedContentType_IsRefusedAtOnce(string contentType)
    {
        // on another thread, so that a matcher that hangs fails the test instead of the run
        var answer = Task.Run(() => MudExFileDisplay.UrlTypeFor(contentType, "a", true));

        Assert.Same(answer, await Task.WhenAny(answer, Task.Delay(TimeSpan.FromSeconds(1))));
        Assert.Equal("application/octet-stream", (await answer).ContentType);
    }

    [Theory]
    [InlineData("\f", "")]
    [InlineData("\r", "")]
    [InlineData("\n", "")]
    [InlineData("\0", "")]
    [InlineData("\\", "%5C")]
    [InlineData("'", "%27")]
    [InlineData("\"", "%22")]
    [InlineData("<", "%3C")]
    public void FontViewer_UrlCannotLeaveItsCssString(string character, string written)
    {
        var context = CreateContext();
        context.Render<MudPopoverProvider>();

        var cut = context.Render<MudExFileDisplayFont>(p => p.TryAdd("FileDisplayInfos", new UrlInfos($"https://example.org/a{character}b.ttf")));

        cut.WaitForAssertion(() => Assert.Contains($"url('https://example.org/a{written}b.ttf')", cut.Find("style").TextContent), Wait);
    }

    [Theory]
    [InlineData("image", "img")]
    [InlineData("image/*", "img")]
    [InlineData("video", "video")]
    [InlineData("audio/*", "audio")]
    [InlineData(" image/*", "img")]
    [InlineData(" video", "video")]
    public void RenderInfos_ChooseTheTagByTheMainType_AndCarryNoRawType(string contentType, string tag)
    {
        var infos = MudExFileDisplay.GetFileRenderInfos("1", "https://example.org/a", null, contentType);

        Assert.Equal(tag, infos.tag);
        Assert.Null(infos.attributes.GetValueOrDefault("type"));
        Assert.Null(infos.attributes.GetValueOrDefault("data-mimetype"));
    }

    [Fact]
    public async Task FileManager_DownloadsEveryFileAsOctetStream()
    {
        var context = CreateContext();
        context.Render<MudPopoverProvider>();
        var manager = new MudExInMemoryFileStructureManager { Capabilities = MudExFileManagerCapabilities.Read | MudExFileManagerCapabilities.Download };
        manager.AddFile("page.html", 4);
        manager.SetContent("page.html", "<p/>"u8.ToArray());
        var cut = context.Render<MudExFileManager>(p => p.Add(c => c.Manager, manager).Add(c => c.Panels, MudExFileManagerPanels.Files));
        var view = (MudExTreeViewBase<MudExFileStructureNode>)cut.FindComponent<MudExTreeView<MudExFileStructureNode>>().Instance;
        await cut.InvokeAsync(() => view.NodeClick(cut.Instance.RootItems.Single()));

        await cut.InvokeAsync(() => cut.Instance.DownloadSelectedAsync());

        Assert.Single(context.JSInterop.Invocations["MudBlazorExtensions.downloadFile"]);
        Assert.All(BlobTypes(context), type => Assert.Equal("application/octet-stream", type));
        Assert.NotEmpty(BlobTypes(context));
    }

    [Fact]
    public void EpubChapterFrame_HasAFullSandbox()
    {
        var context = CreateContext();
        context.Render<MudPopoverProvider>();
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(root.FullName, "Samples")))
            root = root.Parent!;
        var book = new MemoryStream(File.ReadAllBytes(Path.Combine(root.FullName, "Samples", "MainSample.WebAssembly", "wwwroot", "sample-data", "sample.epub")));

        var cut = context.Render<MudExFileDisplayEpub>(p => p.TryAdd("FileDisplayInfos", new FileInfos("sample.epub", "application/epub+zip", book)));

        cut.WaitForAssertion(() => Assert.Equal("", cut.Find("iframe.mud-ex-epub-frame").GetAttribute("sandbox")), Wait);
    }

    [Fact]
    public void NotebookHtmlOutputFrame_HasAFullSandbox()
    {
        const string notebook = """{"nbformat":4,"metadata":{},"cells":[{"cell_type":"code","source":"x","outputs":[{"output_type":"display_data","data":{"text/html":"<p>x</p>"}}]}]}""";
        var context = CreateContext();
        context.Render<MudPopoverProvider>();

        var cut = context.Render<MudExFileDisplayNotebook>(p => p.TryAdd("FileDisplayInfos", new FileInfos("a.ipynb", "application/x-ipynb+json", Utf8(notebook))));

        cut.WaitForAssertion(() => Assert.Equal("", cut.Find("iframe.mud-ex-notebook-html-output").GetAttribute("sandbox")), Wait);
    }

    [Theory]
    [InlineData("text/plain;,text/html")]
    [InlineData("video")]
    [InlineData(" image/png")]
    [InlineData("a b/c")]
    [InlineData("text/plain;charset=utf-8;charset=utf-16")]
    [InlineData("application/pdf; name=a; Name=b")]
    public void Icon_OfAMalformedContentType_DoesNotThrow(string contentType)
        => Assert.NotEmpty(MudBlazor.Extensions.Helper.BrowserFileExt.IconForFile(contentType));

    [Theory]
    [InlineData(" image/*", "image")]
    [InlineData(" Video ", "video")]
    public void MediaType_IsTrimmed(string contentType, string expected)
    {
#pragma warning disable BL0005 // no renderer needed for a derived property
        Assert.Equal(expected, new MudExFileDisplay { ContentType = contentType }.MediaType);
#pragma warning restore BL0005
    }

    [Fact]
    public async Task FileService_DisposesItsStreams_WhenTheCircuitIsGone()
    {
        var service = new MudExFileService(new GoneRuntime(), new ServiceCollection().BuildServiceProvider());
        await service.ReadDataUrlForStreamAsync(new MemoryStream([1]), "image/png", true);
        var streams = (List<Stream>)typeof(MudExFileService)
            .GetField("_streams", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(service)!;
        var copy = Assert.Single(streams);

        await service.DisposeAsync();

        Assert.False(copy.CanRead);
        Assert.Empty(streams);
    }

    // hands out a blob url, then the browser is gone
    private sealed class GoneRuntime : Microsoft.JSInterop.IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object[] args) => InvokeAsync<TValue>(identifier, default, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object[] args)
            => identifier == BlobCall
                ? ValueTask.FromResult((TValue)(object)"blob:gone")
                : throw new Microsoft.JSInterop.JSDisconnectedException("gone");
    }

    // a frame of its own cannot show octet-stream either way; a media element plays it from a blob, not from a data url
    [Theory]
    [InlineData("video", "v.webm")]
    [InlineData("audio/*", "a.mp3")]
    public void UnknownType_StaysABlob_AlsoWhenForcedNative(string contentType, string fileName)
        => Assert.Equal(("application/octet-stream", true), MudExFileDisplay.UrlTypeFor(contentType, fileName, true, framed: true));

    private sealed record UrlInfos(string Url) : IMudExFileDisplayInfos
    {
        public string FileName => "a.ttf";
        public string ContentType => "font/ttf";
        public Stream ContentStream => null;
    }

    private sealed record FileInfos(string FileName, string ContentType, Stream ContentStream) : IMudExFileDisplayInfos
    {
        public string Url => null;
    }
}
