using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor.Extensions.Components;
using MudBlazor.Extensions.Helper;

namespace MudBlazor.Extensions.Tests.UnitTests.Tests.Components;

/// <summary>
/// Covers <see cref="MudExHierarchySelect{T}"/>: levels with breadcrumb, choosing a parent as a whole or a child, the search over every level
/// with each hit's path, the item filter, the keyboard, large lists and form validation; and <see cref="MudExHierarchy"/>.
/// </summary>
public class HierarchySelectTests : IAsyncLifetime
{
    private sealed record Node(string Code, string Name, bool Visible = true)
    {
        public List<Node> Children { get; init; } = [];
    }

    private static readonly List<Node> Nodes =
    [
        new("01", "Live animals"),
        new("0101", "Live horses, asses, mules"),
        new("010121", "Pure-bred breeding horses"),
        new("010129", "Other horses", Visible: false),
        new("0102", "Live bovine animals"),
        new("02", "Meat"),
        new("0201", "Meat of bovine animals, fresh"),
        new("03", "Fish")
    ];

    private readonly TestContext _context = new();
    private IRenderedComponent<MudPopoverProvider> _provider = null!;
    private Node? _value;

    public Task InitializeAsync()
    {
        _context.Services.AddMudServicesWithExtensions();
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _provider = _context.Render<MudPopoverProvider>();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _context.DisposeAsync();

    private static Node N(string code) => Nodes.Single(n => n.Code == code);

    private IRenderedComponent<MudExHierarchySelect<Node>> Render(Action<ComponentParameterCollectionBuilder<MudExHierarchySelect<Node>>>? configure = null, IReadOnlyList<Node>? items = null, bool parents = true)
        => _context.Render<MudExHierarchySelect<Node>>(p =>
        {
            items ??= Nodes;
            p.Add(c => c.Items, items)
                .Add(c => c.KeyFunc, n => n.Code)
                .Add(c => c.ParentKeyFunc, MudExHierarchy.PrefixParentFunc(items, n => n.Code))
                .Add(c => c.TextFunc, n => n.Name)
                .Add(c => c.CodeFunc, n => n.Code)
                .Add(c => c.SearchDebounceInterval, 0)
                .Add(c => c.AllowSelectionOfNonEmptyNodes, parents)
                .Add(c => c.Value, _value)
                .Add(c => c.ValueChanged, v => _value = v);
            configure?.Invoke(p);
        });

    private void Open(IRenderedComponent<MudExHierarchySelect<Node>> cut)
    {
        cut.Find("input").Click();
        if (cut.Instance.IsOpen)
            _provider.WaitForAssertion(() => Assert.NotEmpty(_provider.FindAll("input[data-hierarchy-search]")));
    }

    private IElement Search => _provider.Find("input[data-hierarchy-search]");

    private string[] RowKeys() => [.. _provider.FindAll(".mud-ex-hierarchy-select-row:not(.mud-ex-whole)").Select(r => r.GetAttribute("data-key")!)];

    private string[] Paths() => [.. _provider.FindAll(".mud-ex-hierarchy-select-path").Select(p => p.TextContent)];

    // the popover provider renders again after a click: find and click in one go
    private void ClickAt(string selector, int index = 0) => _provider.InvokeAsync(() => _provider.FindAll(selector)[index].Click()).GetAwaiter().GetResult();

    private void Key(string key) => Search.KeyDown(new KeyboardEventArgs { Key = key });

    [Fact]
    public void Opened_it_lists_the_top_level_with_child_counts_and_a_row_click_chooses_and_closes()
    {
        var cut = Render();
        Open(cut);

        _provider.WaitForAssertion(() => Assert.Equal(["01", "02", "03"], RowKeys()));
        _provider.WaitForAssertion(() => Assert.Equal(["2", "1"], _provider.FindAll(".mud-ex-hierarchy-select-open").Select(b => b.TextContent.Trim())));
        _provider.WaitForAssertion(() => Assert.Equal(["01", "02", "03"], _provider.FindAll(".mud-ex-hierarchy-select-code").Select(c => c.TextContent)));

        ClickAt(".mud-ex-hierarchy-select-row", 1);
        Assert.Equal("02", _value?.Code);
        Assert.False(cut.Instance.IsOpen);
    }

    [Fact]
    public void Drilling_down_shows_the_breadcrumb_and_the_whole_level_and_the_field_shows_the_chosen_path()
    {
        var cut = Render();
        Open(cut);

        ClickAt(".mud-ex-hierarchy-select-open", 0); // 01
        _provider.WaitForAssertion(() => Assert.Contains("Choose all of 01 Live animals", _provider.Find(".mud-ex-whole").TextContent));
        _provider.WaitForAssertion(() => Assert.Equal(["0101", "0102"], RowKeys()));
        ClickAt(".mud-ex-hierarchy-select-open", 0); // 0101
        _provider.WaitForAssertion(() => Assert.Equal(["All", "01", "0101"], _provider.FindAll(".mud-ex-hierarchy-select-crumb").Select(c => c.TextContent.Trim())));

        ClickAt(".mud-ex-hierarchy-select-crumb", 1); // back to 01
        _provider.WaitForAssertion(() => Assert.Equal(["0101", "0102"], RowKeys()));
        ClickAt(".mud-ex-hierarchy-select-open", 0);
        _provider.WaitForAssertion(() => Assert.Equal(["010121", "010129"], RowKeys()));
        ClickAt(".mud-ex-hierarchy-select-row:not(.mud-ex-whole)", 0); // 010121

        Assert.Equal("010121", _value?.Code);
        cut.Render(p => p.Add(c => c.Value, _value));
        Assert.Equal("01 Live animals › 0101 Live horses, asses, mules › 010121 Pure-bred breeding horses", cut.Instance.Shown);
        Assert.StartsWith("01 Live animals › 0101", cut.Find("input").GetAttribute("value"));
    }

    [Fact]
    public void A_parent_is_chosen_as_a_whole_and_the_field_can_show_the_item_alone()
    {
        var cut = Render(p => p.Add(c => c.ShowPathInField, false));
        Open(cut);
        ClickAt(".mud-ex-hierarchy-select-open", 0);
        _provider.WaitForAssertion(() => Assert.Equal(["0101", "0102"], RowKeys()));
        ClickAt(".mud-ex-whole");

        Assert.Equal("01", _value?.Code);
        cut.Render(p => p.Add(c => c.Value, N("0102")));
        Assert.Equal("0102 Live bovine animals", cut.Instance.Shown);
    }

    [Fact]
    public void Opened_with_a_value_it_shows_the_values_level_with_the_value_marked()
    {
        _value = N("0102");
        var cut = Render();
        Open(cut);

        _provider.WaitForAssertion(() => Assert.Equal(["0101", "0102"], RowKeys()));
        _provider.WaitForAssertion(() => Assert.Equal("0102", _provider.Find(".mud-ex-chosen").GetAttribute("data-key")));
        _provider.WaitForAssertion(() => Assert.Equal("0102", _provider.Find(".mud-ex-active").GetAttribute("data-key")));
    }

    [Fact]
    public void The_search_finds_every_level_with_the_hits_path_and_puts_codes_that_start_with_it_first()
    {
        var cut = Render(p => p.Add(c => c.ItemFilter, null));
        Open(cut);

        Search.Input("horses");
        _provider.WaitForAssertion(() => Assert.Equal(["0101", "010121", "010129"], RowKeys()));
        _provider.WaitForAssertion(() => Assert.Equal(["01 Live animals", "01 Live animals › 0101 Live horses, asses, mules", "01 Live animals › 0101 Live horses, asses, mules"], Paths()));
        _provider.WaitForAssertion(() => Assert.Empty(_provider.FindAll(".mud-ex-hierarchy-select-crumbs")));

        Search.Input("bovine");
        _provider.WaitForAssertion(() => Assert.Equal(["0102", "0201"], RowKeys()));

        Search.Input("02");
        _provider.WaitForAssertion(() => Assert.Equal("02", RowKeys()[0])); // the code that starts with it before 0102, 0201

        Search.Input("other horses");
        _provider.WaitForAssertion(() => Assert.Equal(["010129"], RowKeys()));

        Search.Input("zebra");
        _provider.WaitForAssertion(() => Assert.NotNull(_provider.Find(".mud-ex-hierarchy-select-empty")));

        Search.Input("");
        _provider.WaitForAssertion(() => Assert.Equal(["01", "02", "03"], RowKeys()));
    }

    [Fact]
    public void The_filter_hands_the_children_of_a_left_out_item_up_and_a_left_out_value_still_shows()
    {
        var items = Nodes.Select(n => n.Code == "0101" ? n with { Visible = false } : n).ToList();
        _value = items.Single(n => n.Code == "010129");
        var cut = Render(p => p.Add(c => c.ItemFilter, n => n.Visible), items);

        Assert.Equal("010129 Other horses", cut.Instance.Shown);
        Open(cut);
        ClickAt(".mud-ex-hierarchy-select-open", 0); // 01
        // 0101 is left out, its offered child 010121 moves up to 01; 010129 is left out too
        _provider.WaitForAssertion(() => Assert.Equal(["010121", "0102"], RowKeys()));
        Search.Input("horses");
        _provider.WaitForAssertion(() => Assert.Equal(["010121"], RowKeys()));
        _provider.WaitForAssertion(() => Assert.Equal(["01 Live animals"], Paths()));
    }

    [Fact]
    public void The_keyboard_moves_opens_goes_back_chooses_and_closes()
    {
        var cut = Render();
        Open(cut);

        Key("ArrowRight"); // into 01
        _provider.WaitForAssertion(() => Assert.Equal(["0101", "0102"], RowKeys()));
        Key("ArrowDown"); // the whole row is first
        Key("ArrowRight"); // into 0101
        _provider.WaitForAssertion(() => Assert.Equal(["010121", "010129"], RowKeys()));
        Key("ArrowLeft"); // back to 01 with 0101 active
        _provider.WaitForAssertion(() => Assert.Equal("0101", _provider.Find(".mud-ex-active").GetAttribute("data-key")));
        Key("ArrowDown");
        Key("ArrowUp");
        Key("ArrowDown");
        Key("Enter");
        Assert.Equal("0102", _value?.Code);
        Assert.False(cut.Instance.IsOpen);

        Open(cut);
        Assert.True(cut.Instance.IsOpen);
        Key("Escape");
        Assert.False(cut.Instance.IsOpen);
    }

    [Fact]
    public void Without_selectable_parents_a_parent_opens_its_children_and_only_leaves_are_chosen()
    {
        var cut = Render(parents: false);
        Open(cut);

        ClickAt(".mud-ex-hierarchy-select-row", 0); // 01 opens
        Assert.Null(_value);
        _provider.WaitForAssertion(() => Assert.Empty(_provider.FindAll(".mud-ex-whole")));
        Key("Enter"); // 0101 has children: opens
        _provider.WaitForAssertion(() => Assert.Equal(["010121", "010129"], RowKeys()));
        Key("Enter");
        Assert.Equal("010121", _value?.Code);
    }

    [Fact]
    public void A_tree_given_by_its_children_works_the_same()
    {
        var horses = new Node("0101", "Horses") { Children = [new("010121", "Pure-bred"), new("010129", "Other")] };
        var roots = new List<Node> { new("01", "Live animals") { Children = [horses, new("0102", "Bovine")] }, new("02", "Meat") };
        var cut = _context.Render<MudExHierarchySelect<Node>>(p => p
            .Add(c => c.Items, roots)
            .Add(c => c.ChildrenSelector, n => n.Children)
            .Add(c => c.TextFunc, n => n.Name)
            .Add(c => c.SearchDebounceInterval, 0)
            .Add(c => c.ValueChanged, v => _value = v));
        Open(cut);

        _provider.WaitForAssertion(() => Assert.Equal(2, _provider.FindAll(".mud-ex-hierarchy-select-row").Count));
        _provider.WaitForAssertion(() => Assert.Empty(_provider.FindAll(".mud-ex-hierarchy-select-code")));
        Search.Input("other");
        _provider.WaitForAssertion(() => Assert.Equal(["Live animals › Horses"], Paths()));
        ClickAt(".mud-ex-hierarchy-select-row");
        Assert.Equal("010129", _value?.Code);
    }

    [Fact]
    public void Thousands_of_items_render_one_level_and_at_most_the_cap()
    {
        // 100 chapters with 40 headings each: 4100 items
        var items = Enumerable.Range(1, 100).SelectMany(ch => new[] { new Node($"{ch:000}", $"Chapter {ch}") }
            .Concat(Enumerable.Range(1, 40).Select(h => new Node($"{ch:000}{h:00}", $"Heading {h} of chapter {ch}")))).ToList();
        var cut = Render(p => p.Add(c => c.MaxItems, 50), items);
        Open(cut);

        _provider.WaitForAssertion(() => Assert.Equal(50, RowKeys().Length));
        _provider.WaitForAssertion(() => Assert.Contains("50 more", _provider.Find(".mud-ex-hierarchy-select-more").TextContent));

        Search.Input("Heading");
        _provider.WaitForAssertion(() => Assert.Equal(50, RowKeys().Length));
        _provider.WaitForAssertion(() => Assert.Contains($"{100 * 40 - 50} more", _provider.Find(".mud-ex-hierarchy-select-more").TextContent));

        Search.Input("00107");
        _provider.WaitForAssertion(() => Assert.Equal(["00107"], RowKeys()));
        _provider.WaitForAssertion(() => Assert.Equal(["001 Chapter 1"], Paths()));
    }

    [Fact]
    public async Task In_a_form_a_required_select_is_invalid_until_an_item_is_chosen()
    {
        MudExHierarchySelect<Node>? select = null;
        var form = _context.Render<MudForm>(p => p.AddChildContent<MudExHierarchySelect<Node>>(s => s
            .Add(c => c.Items, Nodes)
            .Add(c => c.KeyFunc, n => n.Code)
            .Add(c => c.ParentKeyFunc, MudExHierarchy.PrefixParentFunc(Nodes, n => n.Code))
            .Add(c => c.TextFunc, n => n.Name)
            .Add(c => c.Label, "Commodity")
            .Add(c => c.Required, true)
            .Add(c => c.RequiredError, "Choose one")));
        select = form.FindComponent<MudExHierarchySelect<Node>>().Instance;

        await form.InvokeAsync(() => form.Instance.Validate());
        Assert.False(form.Instance.IsValid);
        form.WaitForAssertion(() => Assert.Contains("Choose one", form.Markup));
        Assert.Contains("Commodity *", form.Markup);

        form.Find("input").Click();
        _provider.WaitForAssertion(() => Assert.Equal(3, _provider.FindAll(".mud-ex-hierarchy-select-row").Count));
        ClickAt(".mud-ex-hierarchy-select-row", 2); // 03
        await form.InvokeAsync(() => form.Instance.Validate());
        Assert.True(form.Instance.IsValid);
        Assert.Equal("Fish", select.Shown);
        Assert.DoesNotContain("Choose one", form.Markup);
    }

    [Fact]
    public void Clear_removes_the_value_and_disabled_or_read_only_do_not_open()
    {
        _value = N("02");
        var cut = Render();
        cut.Find("button[aria-label='Clear']").Click();
        Assert.Null(_value);

        cut = Render(p => p.Add(c => c.Disabled, true));
        Open(cut);
        Assert.False(cut.Instance.IsOpen);
        cut = Render(p => p.Add(c => c.ReadOnly, true));
        Open(cut);
        Assert.False(cut.Instance.IsOpen);
    }

    [Fact]
    public void A_custom_template_renders_the_item_text()
    {
        var cut = Render(p => p.Add(c => c.ItemTemplate, n => $"<b class='own'>{n.Name.ToUpperInvariant()}</b>"));
        Open(cut);
        _provider.WaitForAssertion(() => Assert.Equal("LIVE ANIMALS", _provider.Find(".own").TextContent));
    }

    [Fact]
    public void Prefix_parents_take_the_longest_known_prefix()
    {
        var parents = MudExHierarchy.PrefixParents(["01", "0101", "010121", " 0102 ", "0103", "02", "02x"]);

        Assert.Null(parents["01"]);
        Assert.Equal("01", parents["0101"]);
        Assert.Equal("0101", parents["010121"]);
        Assert.Equal("01", parents["0102"]);
        Assert.Equal("02", parents["02X"]); // without case
        Assert.Empty(MudExHierarchy.PrefixParents(null!));
    }

    [Fact]
    public void Leaves_only_a_parent_among_the_search_hits_opens_its_children()
    {
        var cut = Render(parents: false);
        Open(cut);

        Search.Input("horses");
        _provider.WaitForAssertion(() => Assert.Equal("0101", RowKeys()[0]));
        ClickAt(".mud-ex-hierarchy-select-row"); // 0101
        Assert.Null(_value);
        Assert.True(cut.Instance.IsOpen);
        _provider.WaitForAssertion(() => Assert.Equal(["010121", "010129"], RowKeys()));
        _provider.WaitForAssertion(() => Assert.Equal(["All", "01", "0101"], _provider.FindAll(".mud-ex-hierarchy-select-crumb").Select(c => c.TextContent.Trim())));
    }

    [Fact]
    public void A_level_change_slides_in_forward_from_the_right_and_back_from_the_left()
    {
        var cut = Render();
        Open(cut);
        _provider.WaitForAssertion(() => Assert.Empty(_provider.FindAll(".mud-ex-level-forward, .mud-ex-level-back"))); // opening does not slide

        ClickAt(".mud-ex-hierarchy-select-open"); // into 01
        _provider.WaitForAssertion(() => Assert.Contains("slideInRight", _provider.Find(".mud-ex-level-forward").GetAttribute("style")));

        ClickAt(".mud-ex-hierarchy-select-crumb"); // back to all
        _provider.WaitForAssertion(() => Assert.Contains("slideInLeft", _provider.Find(".mud-ex-level-back").GetAttribute("style")));

        Key("ArrowRight");
        Key("ArrowLeft");
        _provider.WaitForAssertion(() => Assert.NotNull(_provider.Find(".mud-ex-level-back")));

        Search.Input("horses");
        _provider.WaitForAssertion(() => Assert.Empty(_provider.FindAll(".mud-ex-level-forward, .mud-ex-level-back"))); // search hits do not slide
    }

    [Fact]
    public void The_level_animation_can_be_turned_off_and_is_left_out_for_reduced_motion()
    {
        var cut = Render(p => p.Add(c => c.LevelAnimation, null));
        Open(cut);
        ClickAt(".mud-ex-hierarchy-select-open");
        _provider.WaitForAssertion(() => Assert.DoesNotContain("animation", _provider.Find(".mud-ex-hierarchy-select-level").GetAttribute("style") ?? ""));

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MudBlazor.Extensions", "wwwroot", "mudBlazorExtensions.css")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        var css = File.ReadAllText(Path.Combine(dir!.FullName, "MudBlazor.Extensions", "wwwroot", "mudBlazorExtensions.css"));
        var rule = css[css.LastIndexOf("@media (prefers-reduced-motion: reduce)", StringComparison.Ordinal)..];
        Assert.Contains(".mud-ex-hierarchy-select-level", rule[..rule.IndexOf('}')]);
        Assert.Contains("animation: none !important", rule);
    }
}
