using System.Text;
using System.Text.Json;
using AngleSharp.Dom;
using Bunit;
using Markdig;
using Microsoft.AspNetCore.Components;
using MudBlazor.Extensions.Components;
using MudBlazor.Extensions.Core;

namespace MudBlazor.Extensions.Tests.UnitTests.Tests.Components;

/// <summary>
/// Files are content of other people: nothing in a shown file may become markup or a script link.
/// </summary>
public class MarkdownFileHtmlTests : IAsyncLifetime
{
    private const string RawHtml = """
                                   <iframe srcdoc="<script>alert(1)</script>"></iframe>

                                   <img src=x onerror="alert(2)">

                                   <script>alert(3)</script>

                                   <form action="https://evil.example"><input name="password"></form>

                                   Inline <b onclick="alert(4)">bold tag</b> and <a href="javascript:alert(5)">raw anchor</a>.

                                   <details><summary>more</summary><img src=y onerror="alert(6)"></details>
                                   """;

    private const string Normal = """
                                  # Title {onclick="alert(7)"}

                                  Some **bold** text and a [safe link](https://example.org/page), [mail](mailto:a@example.org), [relative](./other.md).

                                  - item one
                                  - [x] task

                                  | a | b |
                                  |---|---|
                                  | 1 | 2 |

                                  ```csharp
                                  var x = 1;
                                  ```
                                  """;

    private const string ScriptLinks = """
                                       [a](javascript:alert(1)) [b](JaVaScRiPt:alert(2)) [c](java&#x09;script:alert(3))
                                       [d](<  javascript:alert(4)>) [e][ref] [f](data:text/html;base64,PHNjcmlwdD4=) [g](vbscript:msgbox)
                                       [h](&#x01;javascript:alert(5)) ![i](javascript:alert(6))

                                       [ref]: javascript:alert(7)

                                       **done**
                                       """;

    // the markdown control renders only after its scripts are loaded, which it does asynchronously
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private readonly List<BunitContext> _contexts = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        foreach (var context in _contexts)
            await context.DisposeAsync();
    }

    private sealed record FileInfos(string FileName, string ContentType, Stream ContentStream) : IMudExFileDisplayInfos
    {
        public string Url => null;
    }

    private static MemoryStream Utf8(string content) => new(Encoding.UTF8.GetBytes(content));

    private BunitContext CreateContext()
    {
        var context = new BunitContext();
        _contexts.Add(context);
        context.Services.AddMudServicesWithExtensions();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.JSInterop.Setup<CssVariable[]>("MudExCssHelper.getCssVariables", _ => true).SetResult([]);
        context.JSInterop.Setup<bool>("eval", _ => true).SetResult(true); // "the markdown script is loaded"
        context.Render<MudPopoverProvider>();
        return context;
    }

    private IRenderedComponent<T> Viewer<T>(string fileName, string contentType, string content) where T : IComponent
        => CreateContext().Render<T>(p => p.TryAdd("FileDisplayInfos", new FileInfos(fileName, contentType, Utf8(content))));

    private IRenderedComponent<MudExFileDisplay> Display(string content, bool? allowHtml = null)
        => CreateContext().Render<MudExFileDisplay>(p =>
        {
            p.Add(c => c.FileName, "readme.md").Add(c => c.ContentType, "text/markdown").Add(c => c.ContentStream, Utf8(content));
            if (allowHtml != null)
                p.Add(c => c.ParametersForSubControls, new Dictionary<string, object> { ["AllowHtml"] = allowHtml });
        });

    private static void AssertNoForeignMarkup<T>(IRenderedComponent<T> cut) where T : IComponent
    {
        Assert.Empty(cut.FindAll("iframe, script, form, input[name=password], details, img[onerror], b[onclick]"));
        Assert.DoesNotContain(cut.FindAll("*").SelectMany(e => e.Attributes), a => a.Value.Contains("alert("));
    }

    private static string Scheme(IElement element)
    {
        var url = new string((element.GetAttribute("href") ?? element.GetAttribute("src") ?? "").Where(c => c > ' ').ToArray()).ToLowerInvariant();
        var colon = url.IndexOf(':');
        return colon < 0 ? "" : url[..colon];
    }

    [Fact]
    public void RawHtml_IsShownAsText()
    {
        var cut = Viewer<MudExFileDisplayMarkdown>("readme.md", "text/markdown", RawHtml + "\n\n**done**");

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".mud-markdown-body b")), Wait);
        AssertNoForeignMarkup(cut);
        var text = cut.Find(".mud-markdown-body").TextContent;
        foreach (var shown in new[] { "<iframe srcdoc=", "<img src=x onerror=", "<script>alert(3)", "<b onclick=", "<a href=" })
            Assert.Contains(shown, text);
    }

    [Fact]
    public void ScriptLinks_HaveNoScriptAddress()
    {
        var cut = Viewer<MudExFileDisplayMarkdown>("readme.md", "text/markdown", ScriptLinks);

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".mud-markdown-body b")), Wait);
        Assert.DoesNotContain(cut.FindAll("[href], [src]"), e => Scheme(e) is "javascript" or "vbscript" or "data");
    }

    [Fact]
    public void NormalMarkdown_StillRenders()
    {
        var cut = Viewer<MudExFileDisplayMarkdown>("readme.md", "text/markdown", Normal);

        cut.WaitForAssertion(() => Assert.Equal("bold", cut.Find(".mud-markdown-body b").TextContent), Wait);
        Assert.Contains("Title", cut.Find("h1").TextContent);
        Assert.NotEmpty(cut.FindAll("ul li"));
        Assert.NotEmpty(cut.FindAll("table td"));
        Assert.Contains("var", cut.Find("pre code").TextContent);
        foreach (var href in new[] { "https://example.org/page", "mailto:a@example.org", "./other.md" })
            Assert.NotEmpty(cut.FindAll($"a[href='{href}']"));
        Assert.Empty(cut.FindAll("[onclick*=alert]"));
    }

    private static readonly MarkdownPipeline OwnPipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().Build();

    [Fact]
    public void OwnPipeline_DoesNotTurnRawHtmlOn()
    {
        var file = new FileInfos("a.md", "text/markdown", Utf8(RawHtml + "\n\n# <i onclick=\"alert(9)\">h</i>\n\n| <script>alert(10)</script> |\n|---|\n| <img src=z onerror=\"alert(11)\"> |\n\n**done**"));
        var cut = CreateContext().Render<MudExFileDisplayMarkdown>(p => p.Add(c => c.FileDisplayInfos, file).Add(c => c.MarkdownPipeline, OwnPipeline));

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".mud-markdown-body b")), Wait);
        AssertNoForeignMarkup(cut);
        Assert.Empty(cut.FindAll("i[onclick]"));
        var text = cut.Find(".mud-markdown-body").TextContent;
        foreach (var shown in new[] { "<iframe srcdoc=", "<script>alert(3)", "<b onclick=", "<details>", "<script>alert(10)" })
            Assert.Contains(shown, text);
    }

    [Fact]
    public void OwnPipeline_WithAllowHtml_RendersRawHtml()
    {
        var file = new FileInfos("a.md", "text/markdown", Utf8("Inline <b class=\"own\">tag</b>\n\n<div class=\"block\">x</div>"));
        var cut = CreateContext().Render<MudExFileDisplayMarkdown>(p => p.Add(c => c.FileDisplayInfos, file)
            .Add(c => c.MarkdownPipeline, OwnPipeline).Add(c => c.AllowHtml, true));

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("b.own")), Wait);
        Assert.NotEmpty(cut.FindAll("div.block"));
    }

    [Fact]
    public void LinksInTablesAndHeadings_AreChecked_AndSvgDataImagesStay()
    {
        var cut = Viewer<MudExFileDisplayMarkdown>("a.md", "text/markdown",
            "# [h](javascript:alert(1))\n\n| [c](javascript:alert(2)) |\n|---|\n| [d](javascript:alert(3)) |\n\n![s](data:image/svg+xml;base64,PHN2Zy8+) **done**");

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".mud-markdown-body b")), Wait);
        Assert.DoesNotContain(cut.FindAll("[href]"), e => Scheme(e) == "javascript");
        Assert.NotEmpty(cut.FindAll("img[src^='data:image/svg+xml']"));
    }

    [Fact]
    public void Notebook_AllowHtml_BringsRawHtmlBack()
    {
        var notebook = JsonSerializer.Serialize(new
        {
            nbformat = 4,
            metadata = new { },
            cells = new[] { new { cell_type = "markdown", source = "Inline <b class=\"own\">tag</b>" } }
        });
        var file = new FileInfos("book.ipynb", "application/x-ipynb+json", Utf8(notebook));

        var cut = CreateContext().Render<MudExFileDisplayNotebook>(p => p.Add(c => c.FileDisplayInfos, file).Add(c => c.AllowHtml, true));

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("b.own")), Wait);
    }

    [Fact]
    public void FileDisplay_RendersMarkdownFile_WithoutRawHtml()
    {
        var cut = Display(RawHtml + "\n\n**done**");

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".mud-markdown-body b")), Wait);
        Assert.NotEmpty(cut.FindComponents<MudExFileDisplayMarkdown>());
        Assert.Empty(cut.FindAll(".mud-markdown-body iframe, .mud-markdown-body script, .mud-markdown-body img[onerror], .mud-markdown-body b[onclick]"));
    }

    [Fact]
    public void FileDisplay_AllowHtml_BringsRawHtmlBack()
    {
        var cut = Display("Inline <b class=\"own\">tag</b> **done**", allowHtml: true);

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("b.own")), Wait);
    }

    [Theory]
    [InlineData("```")]
    [InlineData("````")]
    [InlineData("  ```  ")]
    public void CodeFile_CannotCloseItsCodeBlock(string fence)
    {
        var file = new FileInfos("notes.txt", "text/plain", Utf8($"before\n{fence}\n\n{RawHtml}\n\n[x](javascript:alert(8))\n"));
        var cut = CreateContext().Render<MudExFileDisplayCode>(p => p.Add(c => c.FileDisplayInfos, file).Add(c => c.ReadOnly, true));

        cut.WaitForAssertion(() => Assert.Contains("before", cut.Find("pre code").TextContent), Wait);
        AssertNoForeignMarkup(cut);
        Assert.Empty(cut.FindAll("a[href^='javascript']"));
        Assert.Contains("<script>alert(3)", cut.Find("pre code").TextContent);
    }

    [Fact]
    public void Notebook_MarkdownCell_IsShownWithoutRawHtml()
    {
        var notebook = JsonSerializer.Serialize(new
        {
            nbformat = 4,
            metadata = new { },
            cells = new[] { new { cell_type = "markdown", source = RawHtml + "\n\n" + ScriptLinks } }
        });
        var cut = Viewer<MudExFileDisplayNotebook>("book.ipynb", "application/x-ipynb+json", notebook);

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".mud-markdown-body b")), Wait);
        AssertNoForeignMarkup(cut);
        Assert.DoesNotContain(cut.FindAll("[href], [src]"), e => Scheme(e) is "javascript" or "vbscript" or "data");
    }
}
