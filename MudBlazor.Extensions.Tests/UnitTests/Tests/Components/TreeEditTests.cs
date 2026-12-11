using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor.Extensions.Components;
using MudBlazor.Extensions.Components.ObjectEdit;
using MudBlazor.Extensions.Core.Enums;
using MudBlazor.Extensions.Helper;
using MudBlazor.Extensions.Services;
using Nextended.Core.Extensions;
using Nextended.Core.Types;

namespace MudBlazor.Extensions.Tests.UnitTests.Tests.Components;

/// <summary>
/// Covers <see cref="MudExTreeEdit{T}"/>: every change works on the consumer's ordered lists, is asked through
/// CanChange first and reported afterwards, from code, keyboard and drag and drop.
/// </summary>
public class TreeEditTests : IAsyncLifetime
{
    private sealed class Item
    {
        public Item(string name, params Item[] children) => (Name, Children) = (name, children.ToList());
        public Item(string name) => Name = name;

        public string Name { get; set; }

        /// <summary>null for a leaf.</summary>
        public List<Item>? Children { get; set; }

        public override string ToString() => Name;
    }

    private readonly TestContext _context = new();
    private IRenderedComponent<MudPopoverProvider> _provider = null!;
    private readonly List<MudExTreeEditChange<Item>> _events = new();
    private List<Item> _items = null!;

    public Task InitializeAsync()
    {
        _context.Services.AddMudServicesWithExtensions();
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _provider = _context.Render<MudPopoverProvider>();
        // A    (group: A1, A2, A3)
        // B    (group: B1)
        // c    (leaf)
        // D    (empty group)
        _items =
        [
            new Item("A", new Item("A1"), new Item("A2"), new Item("A3")),
            new Item("B", new Item("B1")),
            new Item("c"),
            new Item("D") { Children = [] }
        ];
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _context.DisposeAsync();

    private IRenderedComponent<MudExTreeEdit<Item>> Render(Action<ComponentParameterCollectionBuilder<MudExTreeEdit<Item>>>? configure = null)
        => _context.Render<MudExTreeEdit<Item>>(p =>
        {
            p.Add(c => c.Items, _items)
                .Add(c => c.ChildrenSelector, i => i.Children)
                .Add(c => c.TextFunc, i => i.Name)
                .Add(c => c.SetText, (i, text) => i.Name = text)
                .Add(c => c.CreateNode, _ => new Item("new"))
                .Add(c => c.CreateGroup, _ => new Item("new group") { Children = [] })
                .Add(c => c.ConfirmDelete, false)
                .Add(c => c.InitiallyExpanded, true)
                .Add(c => c.Changed, change => _events.Add(change));
            configure?.Invoke(p);
        });

    private Item Get(string name) => _items.Recursive(i => i.Children ?? []).First(i => i.Name == name);

    private static string Names(IEnumerable<Item>? items) => string.Join(",", items?.Select(i => i.Name) ?? []);

    private static async Task<bool> Run(IRenderedComponent<MudExTreeEdit<Item>> cut, Func<MudExTreeEdit<Item>, Task<bool>> action)
    {
        var result = false;
        await cut.InvokeAsync(async () => result = await action(cut.Instance));
        return result;
    }

    // The content element of a node in the current markup, found by its accessible name.
    private static IElement NodeElement(IRenderedComponent<MudExTreeEdit<Item>> cut, string name)
        => cut.FindAll(".mud-ex-tree-edit-node").First(e => e.GetAttribute("aria-label") == name);

    private static IElement DragWrapper(IRenderedComponent<MudExTreeEdit<Item>> cut, string name)
        => cut.FindAll(".mud-ex-tree-view-dnd").First(e => e.QuerySelector($".mud-ex-tree-edit-node[aria-label='{name}']") != null);

    private static IEnumerable<string> RenderedNames(IRenderedComponent<MudExTreeEdit<Item>> cut)
        => cut.FindAll(".mud-ex-tree-edit-node").Select(e => e.GetAttribute("aria-label")!);

    [Fact]
    public async Task MoveUpAndDownChangeTheOrderAndReportBothIndices()
    {
        var cut = Render();

        Assert.True(await Run(cut, t => t.MoveDownAsync(Get("A1"))));
        Assert.Equal("A2,A1,A3", Names(Get("A").Children));

        var moved = Assert.Single(_events);
        Assert.Equal(MudExTreeEditChangeKind.Moved, moved.Kind);
        Assert.Same(Get("A"), moved.OldParent);
        Assert.Same(Get("A"), moved.NewParent);
        Assert.Equal((0, 1), (moved.OldIndex, moved.NewIndex));

        Assert.True(await Run(cut, t => t.MoveUpAsync(Get("B"))));
        Assert.Equal("B,A,c,D", Names(_items));

        // At the edges there is nowhere to go.
        Assert.False(await Run(cut, t => t.MoveUpAsync(Get("B"))));
        Assert.False(await Run(cut, t => t.MoveDownAsync(Get("D"))));
        Assert.Equal(2, _events.Count);
    }

    [Fact]
    public async Task TheRenderedOrderFollowsTheLists()
    {
        var cut = Render();
        Assert.Equal(["A", "A1", "A2", "A3", "B", "B1", "c", "D"], RenderedNames(cut));

        await Run(cut, t => t.MoveAsync(Get("A3"), null!, 0));
        await Run(cut, t => t.MoveDownAsync(Get("A1")));

        cut.WaitForAssertion(() => Assert.Equal(["A3", "A", "A2", "A1", "B", "B1", "c", "D"], RenderedNames(cut)));
    }

    [Fact]
    public async Task IndentMakesTheNodeTheLastChildOfTheGroupAbove()
    {
        var cut = Render();

        Assert.True(await Run(cut, t => t.IndentAsync(Get("B"))));
        Assert.Equal("A,c,D", Names(_items));
        Assert.Equal("A1,A2,A3,B", Names(Get("A").Children));
        Assert.Same(Get("A"), cut.Instance.ParentOf(Get("B")));

        // The first node has nothing above it, and a leaf above can not take children.
        Assert.False(await Run(cut, t => t.IndentAsync(Get("A"))));
        Assert.False(await Run(cut, t => t.IndentAsync(Get("D"))));
    }

    [Fact]
    public async Task OutdentPutsTheNodeRightAfterItsGroup()
    {
        var cut = Render();

        Assert.True(await Run(cut, t => t.OutdentAsync(Get("A2"))));
        Assert.Equal("A,A2,B,c,D", Names(_items));
        Assert.Equal("A1,A3", Names(Get("A").Children));

        var moved = _events.Single();
        Assert.Equal((1, 1), (moved.OldIndex, moved.NewIndex));
        Assert.Null(moved.NewParent);

        Assert.False(await Run(cut, t => t.OutdentAsync(Get("A"))));
    }

    [Fact]
    public async Task ANodeCanNotMoveIntoItselfOrALeaf()
    {
        _items[0].Children![0].Children = [new Item("deep")];
        var cut = Render();

        Assert.False(await Run(cut, t => t.MoveAsync(Get("A"), Get("A"), 0)));
        Assert.False(await Run(cut, t => t.MoveAsync(Get("A"), Get("deep"), 0)));
        Assert.False(await Run(cut, t => t.MoveAsync(Get("A"), Get("A1"), 0)));
        Assert.False(await Run(cut, t => t.MoveAsync(Get("A1"), Get("c"), 0)));
        Assert.Empty(_events);
        Assert.Equal("A,B,c,D", Names(_items));
    }

    [Fact]
    public async Task AddRemoveAndRenameRaiseTheirEvents()
    {
        var added = new List<MudExTreeEditChange<Item>>();
        var removed = new List<MudExTreeEditChange<Item>>();
        var renamed = new List<MudExTreeEditChange<Item>>();
        var cut = Render(p => p
            .Add(c => c.NodeAdded, c => added.Add(c))
            .Add(c => c.NodeRemoved, c => removed.Add(c))
            .Add(c => c.NodeRenamed, c => renamed.Add(c))
            .Add(c => c.RenameAfterAdd, false));

        Item? created = null;
        await cut.InvokeAsync(async () => created = await cut.Instance.AddGroupAsync(Get("D")));
        Assert.NotNull(created);
        Assert.Equal("new group", Names(Get("D").Children));
        Assert.Same(Get("D"), added.Single().NewParent);
        Assert.Same(created, cut.Instance.SelectedNode);

        Assert.True(await Run(cut, t => t.InsertAsync(new Item("first"), null!, 0)));
        Assert.Equal("first,A,B,c,D", Names(_items));

        Assert.True(await Run(cut, t => t.RenameAsync(Get("c"), "C")));
        Assert.Equal(("c", "C"), (renamed.Single().OldText, renamed.Single().NewText));
        Assert.False(await Run(cut, t => t.RenameAsync(Get("C"), " ")));

        var b = Get("B");
        Assert.True(await Run(cut, t => t.RemoveAsync(b)));
        Assert.Equal("first,A,C,D", Names(_items));
        Assert.Equal((2, (Item?)null), (removed.Single().OldIndex, removed.Single().OldParent));
        Assert.Equal(-1, cut.Instance.IndexOf(b));

        // Nodes can only be added to groups, and only once.
        Assert.False(await Run(cut, t => t.InsertAsync(new Item("x"), Get("C"))));
        Assert.False(await Run(cut, t => t.InsertAsync(Get("A1"), null!)));
        Assert.Equal(4, _events.Count);
    }

    [Fact]
    public async Task CanChangeRefusesAChangeBeforeItHappens()
    {
        var asked = new List<MudExTreeEditChange<Item>>();
        var cut = Render(p => p.Add(c => c.CanChange, change =>
        {
            asked.Add(change);
            return change.Kind != MudExTreeEditChangeKind.Removed && change.NewParent?.Name != "B";
        }));

        Assert.False(await Run(cut, t => t.RemoveAsync(Get("c"))));
        Assert.False(await Run(cut, t => t.MoveAsync(Get("A1"), Get("B"), 0)));
        Assert.True(await Run(cut, t => t.MoveAsync(Get("A1"), Get("D"), 0)));

        Assert.Equal("A,B,c,D", Names(_items));
        Assert.Equal("A1", Names(Get("D").Children));
        Assert.Single(_events);
        Assert.Equal(MudExTreeEditChangeKind.Moved, asked.Last().Kind);
    }

    [Fact]
    public async Task RemovingTheSelectedBranchClearsTheSelection()
    {
        Item? selected = null;
        var cut = Render(p => p.Add(c => c.SelectedNodeChanged, n => selected = n));

        await cut.InvokeAsync(() => cut.Instance.SelectAsync(Get("A2")));
        Assert.Same(Get("A2"), selected);

        await Run(cut, t => t.RemoveAsync(Get("A")));
        Assert.Null(selected);
        Assert.Null(cut.Instance.SelectedNode);
    }

    [Fact]
    public async Task ClickingANodeSelectsIt()
    {
        Item? selected = null;
        var cut = Render(p => p.Add(c => c.SelectedNodeChanged, n => selected = n));

        await NodeElement(cut, "c").ClickAsync(new());

        Assert.Same(Get("c"), selected);
    }

    [Fact]
    public async Task KeyboardMovesRenamesAndDeletes()
    {
        var cut = Render();

        await NodeElement(cut, "B").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowUp", CtrlKey = true });
        Assert.Equal("B,A,c,D", Names(_items));
        // The moved node keeps the focus, so the next key press moves it further.
        _context.JSInterop.VerifyFocusAsyncInvoke();

        await NodeElement(cut, "c").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowLeft", CtrlKey = true });
        Assert.Equal("B,A,c,D", Names(_items));
        await NodeElement(cut, "A2").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowLeft", CtrlKey = true });
        Assert.Equal("B,A,A2,c,D", Names(_items));
        await NodeElement(cut, "A2").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowRight", CtrlKey = true });
        Assert.Equal("A1,A3,A2", Names(Get("A").Children));

        // Without Ctrl an arrow is navigation, not a move.
        await NodeElement(cut, "A").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowUp" });
        Assert.Equal("B,A,c,D", Names(_items));

        await NodeElement(cut, "c").KeyDownAsync(new KeyboardEventArgs { Key = "F2" });
        Assert.Same(Get("c"), cut.Instance.RenamingNode);
        var field = cut.Find(".mud-ex-tree-edit-rename input");
        await field.InputAsync(new ChangeEventArgs { Value = "cee" });
        await field.KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });
        Assert.Null(cut.Instance.RenamingNode);
        Assert.Equal("B,A,cee,D", Names(_items));

        await NodeElement(cut, "D").KeyDownAsync(new KeyboardEventArgs { Key = "Delete" });
        Assert.Equal("B,A,cee", Names(_items));
    }

    [Fact]
    public async Task EscapeLeavesTheNameAlone()
    {
        var cut = Render();
        await cut.InvokeAsync(() => cut.Instance.BeginRename(Get("c")));

        var field = cut.Find(".mud-ex-tree-edit-rename input");
        await field.InputAsync(new ChangeEventArgs { Value = "changed" });
        await field.KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });

        Assert.Null(cut.Instance.RenamingNode);
        Assert.Equal("A,B,c,D", Names(_items));
        Assert.Empty(_events);
    }

    [Theory]
    [InlineData("A3", "before", "B", "A,A3,B,c,D")]
    [InlineData("A3", "after", "B", "A,B,A3,c,D")]
    [InlineData("c", "before", "A", "c,A,B,D")]
    [InlineData("A", "after", "B", "B,A,c,D")]
    [InlineData("A", "before", "D", "B,c,A,D")]
    public async Task DroppingBeforeOrAfterANodeReorders(string dragged, string position, string target, string expected)
    {
        var cut = Render();

        await DragWrapper(cut, dragged).DragStartAsync(new());
        await DragWrapper(cut, target).QuerySelector($".mud-ex-tree-view-drop-zone-{position}")!.DropAsync(new());

        Assert.Equal(expected, Names(_items));
        Assert.Equal(MudExTreeEditChangeKind.Moved, _events.Single().Kind);
    }

    [Fact]
    public async Task DroppingInsideAGroupAppendsAndALeafOffersNoInsideZone()
    {
        var cut = Render();

        await DragWrapper(cut, "c").DragStartAsync(new());
        Assert.Null(DragWrapper(cut, "B1").QuerySelector(".mud-ex-tree-view-drop-zone-inside"));
        await DragWrapper(cut, "D").QuerySelector(".mud-ex-tree-view-drop-zone-inside")!.DropAsync(new());

        Assert.Equal("A,B,D", Names(_items));
        Assert.Equal("c", Names(Get("D").Children));
        Assert.Same(Get("D"), _events.Single().NewParent);
    }

    [Fact]
    public async Task TwoEditorsDoNotExchangeNodes()
    {
        var first = Render();
        var otherItems = new List<Item> { new("X", new Item("X1")), new("Y") };
        var second = _context.Render<MudExTreeEdit<Item>>(p => p
            .Add(c => c.Items, otherItems)
            .Add(c => c.ChildrenSelector, i => i.Children)
            .Add(c => c.TextFunc, i => i.Name));

        await DragWrapper(first, "c").DragStartAsync(new());
        await second.FindAll(".mud-ex-tree-view-dnd").First(e => e.TextContent.Contains('Y')).DragOverAsync(new());
        await second.FindAll(".mud-ex-tree-view-dnd").First(e => e.TextContent.Contains('Y')).DropAsync(new());

        Assert.Empty(second.FindAll(".mud-ex-tree-view-drop-zone"));
        Assert.Equal("X,Y", Names(otherItems));
        Assert.Equal("A,B,c,D", Names(_items));
        await DragWrapper(first, "c").DragEndAsync(new());
    }

    [Fact]
    public async Task KeysTypedInTheNodeTemplateAreNotShortcuts()
    {
        var typed = 0;
        var cut = Render(p => p.Add(c => c.NodeTemplate, item => builder =>
        {
            builder.OpenElement(0, "input");
            builder.AddAttribute(1, "class", "tpl-input");
            builder.AddAttribute(2, "data-name", item.Name);
            builder.AddAttribute(3, "onkeydown", EventCallback.Factory.Create<KeyboardEventArgs>(this, () => typed++));
            builder.CloseElement();
        }));

        var input = cut.Find(".tpl-input[data-name='c']");
        await input.KeyDownAsync(new KeyboardEventArgs { Key = "Delete" });
        await cut.Find(".tpl-input[data-name='c']").KeyDownAsync(new KeyboardEventArgs { Key = "F2" });
        await cut.Find(".tpl-input[data-name='B']").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowUp", CtrlKey = true });

        Assert.Equal(3, typed);
        Assert.Equal("A,B,c,D", Names(_items));
        Assert.Null(cut.Instance.RenamingNode);

        // The node itself still takes them.
        await NodeElement(cut, "B").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowUp", CtrlKey = true });
        Assert.Equal("B,A,c,D", Names(_items));
    }

    [Fact]
    public async Task ListsChangedFromOutsideWithoutRefreshAreNotTouched()
    {
        var cut = Render();
        var c = Get("c");
        _items.Remove(c);
        _items.Insert(0, new Item("outside"));

        // The cached positions no longer match the lists: nothing is removed or moved at a wrong place.
        Assert.False(await Run(cut, t => t.RemoveAsync(c)));
        Assert.False(await Run(cut, t => t.MoveUpAsync(Get("B"))));
        Assert.Equal(-1, cut.Instance.IndexOf(Get("B")));
        Assert.Equal("outside,A,B,D", Names(_items));
        Assert.Empty(_events);

        await cut.InvokeAsync(() => cut.Instance.Refresh());
        Assert.True(await Run(cut, t => t.MoveUpAsync(Get("B"))));
        Assert.Equal("outside,B,A,D", Names(_items));
    }

    [Fact]
    public async Task RemovedNodesAreForgottenByTheTreeView()
    {
        var cut = Render();
        var a = cut.Instance.NodeOf(Get("A"));
        var view = cut.Instance.TreeView.RenderedTreeComponent;
        var expanded = typeof(MudExTreeViewBase<MudExTreeEditNode<Item>>)
            .GetField("_expanded", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        cut.WaitForAssertion(() => Assert.Contains(a, (HashSet<MudExTreeEditNode<Item>>)expanded.GetValue(view)!));

        Assert.True(await Run(cut, t => t.RemoveAsync(Get("A"))));

        Assert.DoesNotContain(a, (HashSet<MudExTreeEditNode<Item>>)expanded.GetValue(view)!);
        Assert.DoesNotContain(a, (HashSet<MudExTreeEditNode<Item>>)expanded.GetValue(cut.Instance.TreeView)!);
    }

    [Fact]
    public void AReferenceListedTwiceIsShownOnce()
    {
        _items.Add(_items[2]);

        var cut = Render();

        Assert.Single(RenderedNames(cut), n => n == "c");
        Assert.Equal(2, cut.Instance.IndexOf(Get("c")));
    }

    // Opens the menu of a node and returns the text of its entries and whether each is disabled.
    private async Task<List<(string Text, bool Disabled)>> MenuEntries(IRenderedComponent<MudExTreeEdit<Item>> cut, string node)
    {
        await NodeElement(cut, node).QuerySelector(".mud-ex-tree-edit-node-menu button")!.ClickAsync(new MouseEventArgs());
        return _provider.FindComponents<MudMenuItem>()
            .Select(i => (i.Markup.Replace("Ctrl+", "").Trim(), i.Instance.Disabled))
            .ToList();
    }

    [Fact]
    public async Task ActionsChooseTheBuiltInEntriesAndShortcuts()
    {
        var cut = Render(p => p.Add(c => c.Actions, MudExTreeEditActions.MoveDown | MudExTreeEditActions.Rename));

        var entries = await MenuEntries(cut, "B");
        Assert.Contains(entries, e => e.Text.Contains("Move down"));
        Assert.Contains(entries, e => e.Text.Contains("Rename"));
        Assert.DoesNotContain(entries, e => e.Text.Contains("Move up") || e.Text.Contains("Delete") || e.Text.Contains("Indent") || e.Text.Contains("Add node"));
        Assert.Empty(cut.FindAll("button[aria-label='Add node']"));

        await NodeElement(cut, "B").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowUp", CtrlKey = true });
        await NodeElement(cut, "B").KeyDownAsync(new KeyboardEventArgs { Key = "Delete" });
        Assert.Equal("A,B,c,D", Names(_items));
        await NodeElement(cut, "B").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowDown", CtrlKey = true });
        Assert.Equal("A,c,B,D", Names(_items));
    }

    [Fact]
    public async Task HideDisallowedActionsLeavesOutRefusedEntries()
    {
        var cut = Render(p => p
            .Add(c => c.HideDisallowedActions, true)
            .Add(c => c.CanChange, change => change.Kind != MudExTreeEditChangeKind.Removed));

        var entries = await MenuEntries(cut, "c");
        Assert.DoesNotContain(entries, e => e.Text.Contains("Delete"));
        Assert.Contains(entries, e => e.Text.Contains("Move up") && !e.Disabled);
    }

    // A1 is the first node of A, with no group above it: up and indent cannot happen, so they are left out, not shown as entries that do nothing
    [Fact]
    public async Task HideDisallowedActionsLeavesOutMovesThatCannotHappen()
    {
        var cut = Render(p => p.Add(c => c.HideDisallowedActions, true));

        var entries = await MenuEntries(cut, "A1");
        Assert.DoesNotContain(entries, e => e.Text.Contains("Move up"));
        Assert.DoesNotContain(entries, e => e.Text.Contains("Indent"));
        Assert.Contains(entries, e => e.Text.Contains("Move down") && !e.Disabled);
        Assert.Contains(entries, e => e.Text.Contains("Outdent") && !e.Disabled);
    }

    [Fact]
    public async Task MovesThatCannotHappenStayDisabledByDefault()
    {
        var cut = Render();

        var entries = await MenuEntries(cut, "A1");
        Assert.Contains(entries, e => e.Text.Contains("Move up") && e.Disabled);
    }

    [Fact]
    public async Task RefusedEntriesStayDisabledByDefault()
    {
        var cut = Render(p => p.Add(c => c.CanChange, change => change.Kind != MudExTreeEditChangeKind.Removed));

        var entries = await MenuEntries(cut, "c");
        Assert.Contains(entries, e => e.Text.Contains("Delete") && e.Disabled);
    }

    [Fact]
    public void ANodeMenuWithoutEntriesIsNotShown()
    {
        var cut = Render(p => p
            .Add(c => c.HideDisallowedActions, true)
            .Add(c => c.Actions, MudExTreeEditActions.Delete)
            .Add(c => c.CanChange, _ => false));

        Assert.Empty(cut.FindAll(".mud-ex-tree-edit-node-menu"));
    }

    [Fact]
    public void ANodeMenuWithoutBuiltInEntriesStaysForNodeActions()
    {
        var cut = Render(p => p
            .Add(c => c.Actions, MudExTreeEditActions.None)
            .Add(c => c.NodeActions, _ => b => { }));

        Assert.NotEmpty(cut.FindAll(".mud-ex-tree-edit-node-menu"));
    }

    [Fact]
    public async Task ReadOnlyOffersNoEditing()
    {
        var cut = Render(p => p.Add(c => c.ReadOnly, true));

        Assert.Empty(cut.FindAll(".mud-ex-tree-edit-node-menu"));
        Assert.DoesNotContain(cut.FindAll("[draggable]"), e => e.GetAttribute("draggable") == "true");

        await NodeElement(cut, "B").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowUp", CtrlKey = true });
        await NodeElement(cut, "B").KeyDownAsync(new KeyboardEventArgs { Key = "Delete" });
        Assert.Equal("A,B,c,D", Names(_items));
    }

    [Theory]
    [InlineData(TreeViewMode.List)]
    [InlineData(TreeViewMode.FlatList)]
    [InlineData(TreeViewMode.CardGrid)]
    [InlineData(TreeViewMode.Horizontal)]
    public async Task OtherViewModesRenderEditableTreeItems(TreeViewMode mode)
    {
        var cut = Render(p => p.Add(c => c.ViewMode, mode));

        Assert.NotNull(cut.Find(".mud-ex-tree-edit[role='tree']"));
        var b = NodeElement(cut, "B");
        Assert.Equal("treeitem", b.GetAttribute("role"));
        Assert.Equal("2", b.GetAttribute("aria-posinset"));
        Assert.Equal("4", b.GetAttribute("aria-setsize"));
        Assert.NotEmpty(cut.FindAll(".mud-ex-tree-edit-node-menu"));

        Assert.True(await Run(cut, t => t.MoveUpAsync(Get("B"))));
        cut.WaitForAssertion(() => Assert.Equal("1", NodeElement(cut, "B").GetAttribute("aria-posinset")));
    }

    // The expand button MudTreeView puts before a node in the default view, and the collapse that holds its children.
    private static IElement ExpandButton(IRenderedComponent<MudExTreeEdit<Item>> cut, string name)
        => NodeElement(cut, name).Closest(".mud-treeview-item-content")!.QuerySelector(".mud-treeview-item-arrow button")!;

    private static bool ChildrenShown(IRenderedComponent<MudExTreeEdit<Item>> cut, string name)
        => !NodeElement(cut, name).Closest("li")!.Children.Single(c => c.ClassList.Contains("mud-collapse-container")).ClassList
            .Any(c => c is "mud-collapse-exiting" or "invisible");

    [Fact]
    public async Task TheDefaultViewRendersTreeItemsWhoseExpandedStateFollowsTheTree()
    {
        var cut = Render();

        Assert.Equal("Tree", cut.Find(".mud-ex-tree-edit[role='tree']").GetAttribute("aria-label"));
        var a = NodeElement(cut, "A");
        Assert.Equal("treeitem", a.GetAttribute("role"));
        Assert.Equal("true", a.GetAttribute("aria-expanded"));
        Assert.Equal("2", NodeElement(cut, "A2").GetAttribute("aria-level"));
        Assert.Equal("2", NodeElement(cut, "A2").GetAttribute("aria-posinset"));
        Assert.Equal("3", NodeElement(cut, "A2").GetAttribute("aria-setsize"));
        // A leaf and an empty group have nothing to open.
        Assert.False(NodeElement(cut, "c").HasAttribute("aria-expanded"));
        Assert.False(NodeElement(cut, "D").HasAttribute("aria-expanded"));

        // Closed with the expand button: the node, the button and the children agree.
        await cut.InvokeAsync(() => ExpandButton(cut, "A").Click());
        cut.WaitForAssertion(() => Assert.Equal("false", NodeElement(cut, "A").GetAttribute("aria-expanded")));
        Assert.Equal("false", ExpandButton(cut, "A").GetAttribute("aria-expanded"));
        Assert.False(ChildrenShown(cut, "A"));
        Assert.Equal("true", NodeElement(cut, "B").GetAttribute("aria-expanded"));
        Assert.True(ChildrenShown(cut, "B"));

        // And opened again from the keyboard.
        await cut.InvokeAsync(() => NodeElement(cut, "A").KeyDown(new KeyboardEventArgs { Key = "ArrowRight" }));
        cut.WaitForAssertion(() => Assert.Equal("true", NodeElement(cut, "A").GetAttribute("aria-expanded")));
        Assert.Equal("true", ExpandButton(cut, "A").GetAttribute("aria-expanded"));
        Assert.True(ChildrenShown(cut, "A"));
    }

    [Fact]
    public async Task ArrowKeysOpenAndCloseGroupsAndMoveBetweenParentAndChild()
    {
        // Read only too: the arrow keys only open, close and move the focus.
        var cut = Render(p => p.Add(c => c.ReadOnly, true));

        await cut.InvokeAsync(() => NodeElement(cut, "A").KeyDown(new KeyboardEventArgs { Key = "ArrowLeft" }));
        cut.WaitForAssertion(() => Assert.Equal("false", NodeElement(cut, "A").GetAttribute("aria-expanded")));
        await cut.InvokeAsync(() => NodeElement(cut, "A").KeyDown(new KeyboardEventArgs { Key = "ArrowRight" }));
        cut.WaitForAssertion(() => Assert.Equal("true", NodeElement(cut, "A").GetAttribute("aria-expanded")));

        // Right on an open group goes to its first child, Left on a child back to its parent; a leaf has nowhere to go right.
        int Focused() => _context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count;
        await cut.InvokeAsync(() => NodeElement(cut, "A").KeyDown(new KeyboardEventArgs { Key = "ArrowRight" }));
        Assert.Equal(1, Focused());
        await cut.InvokeAsync(() => NodeElement(cut, "A2").KeyDown(new KeyboardEventArgs { Key = "ArrowLeft" }));
        Assert.Equal(2, Focused());
        await cut.InvokeAsync(() => NodeElement(cut, "c").KeyDown(new KeyboardEventArgs { Key = "ArrowRight" }));
        Assert.Equal(2, Focused());
        Assert.Equal("true", NodeElement(cut, "A").GetAttribute("aria-expanded"));
        Assert.Equal("A,B,c,D", Names(_items));
        Assert.Empty(_events);
    }

    [Fact]
    public void SwitchingTheViewModeKeepsTheTree()
    {
        var cut = Render();
        Assert.Contains("A1", RenderedNames(cut));

        cut.Render(p => p.Add(c => c.ViewMode, TreeViewMode.FlatList));

        Assert.Contains("A1", RenderedNames(cut));
        Assert.Contains("B1", RenderedNames(cut));
    }

    [Fact]
    public async Task ChangesMadeOutsideShowAfterRefresh()
    {
        var cut = Render(p => p.Add(c => c.FilterMode, PropertyFilterMode.Disabled));
        _items.Add(new Item("E"));

        await cut.InvokeAsync(() => cut.Instance.Refresh());

        cut.WaitForAssertion(() => Assert.Contains("E", RenderedNames(cut)));
        Assert.Equal(4, cut.Instance.IndexOf(Get("E")));
    }
}

/// <summary>
/// The drop position added to <see cref="MudExTreeViewBase{TItem}"/> for the editor, seen from a plain tree view.
/// </summary>
public class TreeViewDropPositionTests : IAsyncLifetime
{
    private readonly TestContext _context = new();

    public Task InitializeAsync()
    {
        _context.Services.AddMudServicesWithExtensions();
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _context.DisposeAsync();

    private static HashSet<SampleNode> Nodes() =>
    [
        new SampleNode("one") { Children = [new SampleNode("one.a")] },
        new SampleNode("two")
    ];

    private sealed class SampleNode : Hierarchical<SampleNode>
    {
        public SampleNode() { }
        public SampleNode(string name) => Name = name;
        public string Name { get; set; } = "";
    }

    private IElement Wrapper<T>(IRenderedComponent<T> cut, string name) where T : Microsoft.AspNetCore.Components.IComponent
        => cut.FindAll(".mud-ex-tree-view-dnd").First(e => e.TextContent.Trim() == name);

    [Fact]
    public async Task WithoutDropBetweenNodesADropIsInsideAndNoZonesRender()
    {
        MudExTreeViewDropInfo<SampleNode>? dropped = null;
        var cut = _context.Render<MudExTreeViewDefault<SampleNode>>(p => p
            .Add(c => c.Items, Nodes())
            .Add(c => c.TextFunc, n => n.Name)
            .Add(c => c.AllowDrag, true)
            .Add(c => c.AllowDrop, true)
            .Add(c => c.OnNodeDropped, info => dropped = info));

        await Wrapper(cut, "two").DragStartAsync(new());
        Assert.Empty(cut.FindAll(".mud-ex-tree-view-drop-zone"));
        await Wrapper(cut, "one").DropAsync(new());

        Assert.NotNull(dropped);
        Assert.Equal(MudExTreeViewDropPosition.Inside, dropped!.Position);
        Assert.Equal("one", dropped.TargetNode.Name);
    }

    [Theory]
    [InlineData("before", MudExTreeViewDropPosition.Before)]
    [InlineData("inside", MudExTreeViewDropPosition.Inside)]
    [InlineData("after", MudExTreeViewDropPosition.After)]
    public async Task DropZonesReportTheirPosition(string zone, MudExTreeViewDropPosition expected)
    {
        MudExTreeViewDropInfo<SampleNode>? dropped = null;
        var cut = _context.Render<MudExTreeViewDefault<SampleNode>>(p => p
            .Add(c => c.Items, Nodes())
            .Add(c => c.TextFunc, n => n.Name)
            .Add(c => c.AllowDrag, true)
            .Add(c => c.AllowDrop, true)
            .Add(c => c.AllowDropBetweenNodes, true)
            .Add(c => c.OnNodeDropped, info => dropped = info));

        await Wrapper(cut, "two").DragStartAsync(new());
        await Wrapper(cut, "one").QuerySelector($".mud-ex-tree-view-drop-zone-{zone}")!.DragOverAsync(new());
        Assert.Equal(expected, cut.Instance.DragOverPosition);
        Assert.Contains($"mud-ex-tree-view-drag-over-{zone}", Wrapper(cut, "one").ClassName);

        await Wrapper(cut, "one").QuerySelector($".mud-ex-tree-view-drop-zone-{zone}")!.DropAsync(new());

        Assert.Equal(expected, dropped!.Position);
        Assert.Equal("one", dropped.TargetNode.Name);
        Assert.Empty(cut.FindAll(".mud-ex-tree-view-drop-zone"));
    }

    private IRenderedComponent<MudExTreeViewDefault<SampleNode>> RenderBetween(BunitContext context) =>
        context.Render<MudExTreeViewDefault<SampleNode>>(p => p
            .Add(c => c.Items, Nodes())
            .Add(c => c.TextFunc, n => n.Name)
            .Add(c => c.AllowDrag, true)
            .Add(c => c.AllowDrop, true)
            .Add(c => c.AllowDropBetweenNodes, true));

    [Fact]
    public async Task ADragInAnotherCircuitShowsNoZonesHere()
    {
        // Two contexts are two service scopes, like two circuits of one Blazor Server app sharing the statics.
        await using var other = new BunitContext();
        other.Services.AddMudServicesWithExtensions();
        other.JSInterop.Mode = JSRuntimeMode.Loose;
        var here = RenderBetween(_context);
        var there = RenderBetween(other);

        await Wrapper(there, "two").DragStartAsync(new());
        Assert.True(there.Instance.IsDragging);
        Assert.NotEmpty(there.FindAll(".mud-ex-tree-view-drop-zone"));

        Assert.False(here.Instance.IsDragging);
        await Wrapper(here, "one").DragOverAsync(new());
        Assert.Empty(here.FindAll(".mud-ex-tree-view-drop-zone"));
        Assert.Null(here.Instance.DragOverNode);

        await Wrapper(there, "two").DragEndAsync(new());
    }

    [Fact]
    public async Task APointerPressClearsADragWhoseEndGotLost()
    {
        var cut = RenderBetween(_context);

        await Wrapper(cut, "two").DragStartAsync(new());
        Assert.NotEmpty(cut.FindAll(".mud-ex-tree-view-drop-zone"));

        // No dragend (the source element was gone): the zones would stay over the nodes and swallow clicks.
        await cut.FindAll(".mud-ex-tree-view-drop-zone").First().PointerDownAsync(new());

        Assert.False(cut.Instance.IsDragging);
        Assert.Empty(cut.FindAll(".mud-ex-tree-view-drop-zone"));
    }

    [Fact]
    public async Task ADraggedNodeOffersNoZoneOnItself()
    {
        var cut = _context.Render<MudExTreeViewDefault<SampleNode>>(p => p
            .Add(c => c.Items, Nodes())
            .Add(c => c.TextFunc, n => n.Name)
            .Add(c => c.AllowDrag, true)
            .Add(c => c.AllowDrop, true)
            .Add(c => c.AllowDropBetweenNodes, true));

        await Wrapper(cut, "two").DragStartAsync(new());

        Assert.False(cut.Instance.CanDrop(cut.Instance.Items.Last(), MudExTreeViewDropPosition.Before));
        await Wrapper(cut, "two").QuerySelector(".mud-ex-tree-view-drop-zone-before")!.DragOverAsync(new());
        Assert.Null(cut.Instance.DragOverNode);

        await Wrapper(cut, "two").DragEndAsync(new());
        Assert.False(cut.Instance.IsDragging);
    }
}
