using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging;
using MudBlazor.Extensions.Attribute;
using MudBlazor.Extensions.Components.ObjectEdit;
using MudBlazor.Extensions.Core.Enums;
using Nextended.Core.Types;

namespace MudBlazor.Extensions.Components;

/// <summary>
/// An editable tree: add nodes and groups, rename, delete, reorder and move nodes by drag and drop
/// (before, inside or after a node) or with the node menu and keyboard (move up and down, indent and outdent).
/// The order lives in the consumer's lists: <see cref="Items"/> for the root and <see cref="ChildrenSelector"/>
/// for every group. The editor changes those lists in place and reports every change.
/// It renders with <see cref="MudExTreeView{T}"/>, so its view modes work here too.
/// </summary>
/// <typeparam name="T">The node type. A node is a group when <see cref="ChildrenSelector"/> returns a list for it.</typeparam>
public partial class MudExTreeEdit<T> where T : class
{
    private const int End = int.MaxValue;

    private readonly Dictionary<T, MudExTreeEditNode<T>> _nodes = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<MudExTreeEditNode<T>, ElementReference> _nodeElements = new();
    private IReadOnlyCollection<MudExTreeEditNode<T>> _roots = [];
    private MudExTreeView<MudExTreeEditNode<T>> _tree;

    internal MudExTreeView<MudExTreeEditNode<T>> TreeView => _tree;
    private T _renaming;
    private string _renameText;
    private T _focusAfterRender;
    private bool _selectRenameText;
    private bool _warnedDuplicate;
    private MudTextField<string> _renameField;

    /// <summary>
    /// The root nodes, in order. Changed in place. Every node is one reference that appears once in the whole tree:
    /// a reference found twice is shown and edited only at its first place.
    /// </summary>
    [Parameter, EditorRequired, IgnoreOnObjectEdit]
    public IList<T> Items { get; set; }

    /// <summary>
    /// The children of a node, in order, changed in place. <c>null</c> makes the node a leaf that can not have
    /// children; an empty list makes it an empty group. Without it the tree is a flat, reorderable list.
    /// The same reference must not appear in two lists (see <see cref="Items"/>).
    /// </summary>
    [Parameter, IgnoreOnObjectEdit]
    public Func<T, IList<T>> ChildrenSelector { get; set; }

    /// <summary>The text of a node, shown and searched.</summary>
    [Parameter]
    public Func<T, string> TextFunc { get; set; } = n => n?.ToString();

    /// <summary>Writes a new text to a node. Renaming is offered only when this is set.</summary>
    [Parameter]
    public Action<T, string> SetText { get; set; }

    /// <summary>Creates a new leaf for the given parent (<c>null</c> for the root). Adding nodes is offered only when this is set.</summary>
    [Parameter]
    public Func<T, T> CreateNode { get; set; }

    /// <summary>
    /// Creates a new group for the given parent (<c>null</c> for the root). Adding groups is offered only when this
    /// is set. <see cref="ChildrenSelector"/> must return a list for what it creates.
    /// </summary>
    [Parameter]
    public Func<T, T> CreateGroup { get; set; }

    /// <summary>
    /// Asked before every change, from the UI and from code. Return false to refuse it. Also decides which drop
    /// targets light up and which menu entries are enabled.
    /// </summary>
    [Parameter]
    public Func<MudExTreeEditChange<T>, bool> CanChange { get; set; }

    /// <summary>Raised after a node was added.</summary>
    [Parameter] public EventCallback<MudExTreeEditChange<T>> NodeAdded { get; set; }

    /// <summary>Raised after a node was removed.</summary>
    [Parameter] public EventCallback<MudExTreeEditChange<T>> NodeRemoved { get; set; }

    /// <summary>Raised after a node was renamed.</summary>
    [Parameter] public EventCallback<MudExTreeEditChange<T>> NodeRenamed { get; set; }

    /// <summary>Raised after a node was moved.</summary>
    [Parameter] public EventCallback<MudExTreeEditChange<T>> NodeMoved { get; set; }

    /// <summary>Raised after every change, after the specific event.</summary>
    [Parameter] public EventCallback<MudExTreeEditChange<T>> Changed { get; set; }

    /// <summary>The selected node.</summary>
    [Parameter, IgnoreOnObjectEdit]
    public T SelectedNode { get; set; }

    /// <summary>Raised when the selection changes.</summary>
    [Parameter] public EventCallback<T> SelectedNodeChanged { get; set; }

    /// <summary>Shows the tree without any way to change it. Selection still works.</summary>
    [Parameter] public bool ReadOnly { get; set; }

    /// <summary>Lets the user move nodes by drag and drop.</summary>
    [Parameter] public bool AllowDragDrop { get; set; } = true;

    /// <summary>Asks before a node is deleted from the UI. <see cref="RemoveAsync"/> never asks.</summary>
    [Parameter] public bool ConfirmDelete { get; set; } = true;

    /// <summary>Starts renaming a node right after it was added from the UI.</summary>
    [Parameter] public bool RenameAfterAdd { get; set; } = true;

    /// <summary>Dense rows and toolbar.</summary>
    [Parameter] public bool Dense { get; set; }

    /// <summary>Expands every group on the first render.</summary>
    [Parameter] public bool InitiallyExpanded { get; set; }

    /// <summary>Content of a node instead of its text. The editor still adds the icon, the rename field and the menu.</summary>
    [Parameter] public RenderFragment<T> NodeTemplate { get; set; }

    /// <summary>Additional entries of a node's menu, e.g. <c>MudMenuItem</c>s.</summary>
    [Parameter] public RenderFragment<T> NodeActions { get; set; }

    /// <summary>Additional toolbar content.</summary>
    [Parameter] public RenderFragment ToolBarContent { get; set; }

    /// <summary>
    /// The icon of a node, <c>null</c> for none. Defaults to a folder for groups and a document for leaves.
    /// </summary>
    [Parameter] public Func<T, string> IconFunc { get; set; }

    /// <summary>How the tree is rendered.</summary>
    [Parameter] public TreeViewMode ViewMode { get; set; } = TreeViewMode.Default;

    /// <summary>Raised when the user switches the view mode.</summary>
    [Parameter] public EventCallback<TreeViewMode> ViewModeChanged { get; set; }

    /// <summary>
    /// The view modes the user can switch between. Left out by default: Breadcrumb, which shows nodes in menus, and
    /// FlatList, which does not list the nodes in tree order.
    /// </summary>
    [Parameter]
    public TreeViewMode[] ToggleableViewModes { get; set; } =
        [TreeViewMode.Default, TreeViewMode.Horizontal, TreeViewMode.List, TreeViewMode.CardGrid];

    /// <summary>Whether and how the user can switch the view mode.</summary>
    [Parameter] public TreeViewModeToggleComponent TreeViewModeToggleComponent { get; set; } = TreeViewModeToggleComponent.None;

    /// <summary>The search box of the tree.</summary>
    [Parameter] public PropertyFilterMode FilterMode { get; set; } = PropertyFilterMode.Toggleable;

    /// <summary>
    /// The built-in actions that exist: their menu entries, toolbar buttons and keyboard shortcuts. Default: all.
    /// </summary>
    [Parameter] public MudExTreeEditActions Actions { get; set; } = MudExTreeEditActions.All;

    /// <summary>
    /// When true, menu entries <see cref="CanChange"/> refuses for a node are left out instead of shown disabled.
    /// A node menu without entries is not shown. Applies to move, indent, outdent and delete.
    /// </summary>
    [Parameter] public bool HideDisallowedActions { get; set; }

    /// <summary>Accessible name of the tree.</summary>
    [Parameter] public string AriaLabel { get; set; } = "Tree";

    /// <summary>
    /// Further parameters for the rendered <see cref="MudExTreeView{T}"/> view, e.g. <c>ItemWidth</c> or colors.
    /// </summary>
    [Parameter, IgnoreOnObjectEdit] public IDictionary<string, object> TreeViewParameters { get; set; }

    #region Reading

    /// <summary>The parent of a node, <c>null</c> for a root node or a node that is not in the tree.</summary>
    public T ParentOf(T node) => NodeOf(node)?.Parent?.Value;

    /// <summary>The children of a node, <see cref="Items"/> for <c>null</c>, <c>null</c> for a leaf.</summary>
    public IList<T> ChildrenOf(T parent) => parent == null ? Items : ChildrenSelector?.Invoke(parent);

    /// <summary>True when the node can have children.</summary>
    public bool IsGroup(T node) => node != null && ChildrenSelector?.Invoke(node) != null;

    /// <summary>The position of a node among its siblings, -1 when it is not in the tree.</summary>
    public int IndexOf(T node) => NodeOf(node) is { } n ? CheckedIndex(n) : -1;

    /// <summary>True when the given change would be applied: it is possible and <see cref="CanChange"/> agrees.</summary>
    public bool IsAllowed(MudExTreeEditChange<T> change) => change != null && CanChange?.Invoke(change) != false;

    /// <summary>The node being renamed, if any.</summary>
    public T RenamingNode => _renaming;

    #endregion

    #region Changing

    /// <summary>Inserts a node into the given parent (<c>null</c> for the root), at the end unless an index is given.</summary>
    public Task<bool> InsertAsync(T item, T parent = null, int? index = null)
        => ApplyAsync(PlanInsert(item, parent, index ?? End), c =>
        {
            ChildrenOf(c.NewParent).Insert(c.NewIndex, c.Node);
            Expand(c.NewParent);
        });

    /// <summary>Creates a leaf with <see cref="CreateNode"/> and adds it to the parent. Returns it, or <c>null</c>.</summary>
    public Task<T> AddNodeAsync(T parent = null) => AddAsync(CreateNode, parent);

    /// <summary>Creates a group with <see cref="CreateGroup"/> and adds it to the parent. Returns it, or <c>null</c>.</summary>
    public Task<T> AddGroupAsync(T parent = null) => AddAsync(CreateGroup, parent);

    /// <summary>Removes a node and everything below it. Does not ask, see <see cref="DeleteAsync"/>.</summary>
    public async Task<bool> RemoveAsync(T node)
    {
        var selectionGoes = NodeOf(SelectedNode)?.Path().Contains(NodeOf(node)) == true;
        if (!await ApplyAsync(PlanRemove(node), c => ChildrenOf(c.OldParent).RemoveAt(c.OldIndex)))
            return false;
        if (selectionGoes)
            await SelectAsync(null);
        return true;
    }

    /// <summary>Removes a node after asking, if <see cref="ConfirmDelete"/> is set.</summary>
    public async Task<bool> DeleteAsync(T node)
    {
        if (!IsAllowed(PlanRemove(node)))
            return false;
        if (ConfirmDelete && DialogService != null)
        {
            var message = ChildrenOf(node)?.Count > 0
                ? TryLocalize("Delete \"{0}\" and everything in it?", TextFunc(node))
                : TryLocalize("Delete \"{0}\"?", TextFunc(node));
            if (!await DialogService.ShowConfirmationDialogAsync(TryLocalize("Delete"), message, TryLocalize("Delete"), TryLocalize("Cancel"), Icons.Material.Outlined.Delete))
                return false;
        }
        return await RemoveAsync(node);
    }

    /// <summary>Gives a node a new text through <see cref="SetText"/>.</summary>
    public Task<bool> RenameAsync(T node, string text)
        => ApplyAsync(PlanRename(node, text), c => SetText(c.Node, c.NewText));

    /// <summary>Moves a node to the given parent (<c>null</c> for the root) and index. The index is the one it has afterwards.</summary>
    public Task<bool> MoveAsync(T node, T newParent, int newIndex) => ApplyMoveAsync(PlanMove(node, newParent, newIndex));

    /// <summary>Moves a node one up among its siblings.</summary>
    public Task<bool> MoveUpAsync(T node) => ApplyMoveAsync(PlanMoveUp(node));

    /// <summary>Moves a node one down among its siblings.</summary>
    public Task<bool> MoveDownAsync(T node) => ApplyMoveAsync(PlanMoveDown(node));

    /// <summary>Makes a node the last child of the group above it.</summary>
    public Task<bool> IndentAsync(T node) => ApplyMoveAsync(PlanIndent(node));

    /// <summary>Moves a node out of its group, right after the group.</summary>
    public Task<bool> OutdentAsync(T node) => ApplyMoveAsync(PlanOutdent(node));

    /// <summary>Shows the rename field for a node.</summary>
    public void BeginRename(T node)
    {
        if (SetText == null || NodeOf(node) == null)
            return;
        _renaming = node;
        _renameText = TextFunc(node);
        _selectRenameText = true;
        StateHasChanged();
    }

    /// <summary>Closes the rename field without renaming.</summary>
    public void CancelRename()
    {
        _focusAfterRender = _renaming;
        _renaming = null;
        StateHasChanged();
    }

    /// <summary>Renames the node in the rename field to the text in it and closes the field.</summary>
    public async Task CommitRenameAsync()
    {
        var node = _renaming;
        if (node == null)
            return;
        _renaming = null;
        _focusAfterRender = node;
        if (!await RenameAsync(node, _renameText))
            StateHasChanged();
    }

    /// <summary>Selects a node, <c>null</c> clears the selection.</summary>
    public async Task SelectAsync(T node)
    {
        if (ReferenceEquals(SelectedNode, node))
            return;
        SelectedNode = node;
        await SelectedNodeChanged.InvokeAsync(node);
        StateHasChanged();
    }

    /// <summary>Expands every group.</summary>
    public void ExpandAll()
    {
        _tree?.ExpandAll();
        _tree?.Update();
    }

    /// <summary>Collapses every group.</summary>
    public void CollapseAll() => _tree?.CollapseAll();

    /// <summary>Rereads <see cref="Items"/> and the children after the lists were changed from outside.</summary>
    public override MudExTreeEdit<T> Refresh()
    {
        Sync();
        return base.Refresh();
    }

    #endregion

    #region Plans

    // Every change is planned first: the plan is what CanChange sees and what enables a menu entry, applying it
    // is then just the list operation.

    private MudExTreeEditChange<T> PlanInsert(T item, T parent, int index)
    {
        var list = ChildrenOf(parent);
        if (item == null || list == null || NodeOf(item) != null || (parent != null && NodeOf(parent) == null))
            return null;
        return new() { Kind = MudExTreeEditChangeKind.Added, Node = item, NewParent = parent, NewIndex = Math.Clamp(index, 0, list.Count) };
    }

    private MudExTreeEditChange<T> PlanRemove(T node)
    {
        if (NodeOf(node) is not { } n)
            return null;
        var parent = n.Parent?.Value;
        var index = CheckedIndex(n);
        return index < 0 ? null : new() { Kind = MudExTreeEditChangeKind.Removed, Node = node, OldParent = parent, OldIndex = index };
    }

    private MudExTreeEditChange<T> PlanRename(T node, string text)
    {
        if (SetText == null || NodeOf(node) is not { } n || string.IsNullOrWhiteSpace(text))
            return null;
        var old = TextFunc(node);
        if (old == text)
            return null;
        var parent = n.Parent?.Value;
        var index = CheckedIndex(n);
        if (index < 0)
            return null;
        return new()
        {
            Kind = MudExTreeEditChangeKind.Renamed, Node = node, OldParent = parent, OldIndex = index,
            NewParent = parent, NewIndex = index, OldText = old, NewText = text
        };
    }

    private MudExTreeEditChange<T> PlanMove(T node, T newParent, int newIndex)
    {
        var target = ChildrenOf(newParent);
        if (NodeOf(node) is not { } n || target == null)
            return null;
        // Not into itself or its own subtree, and not into a node of another tree.
        if (newParent != null && NodeOf(newParent)?.Path().Contains(n) != false)
            return null;

        var oldParent = n.Parent?.Value;
        var source = ChildrenOf(oldParent);
        var oldIndex = CheckedIndex(n);
        if (oldIndex < 0)
            return null;
        var sameList = ReferenceEquals(source, target);
        newIndex = Math.Clamp(newIndex, 0, target.Count - (sameList ? 1 : 0));
        if (sameList && newIndex == oldIndex)
            return null;
        return new()
        {
            Kind = MudExTreeEditChangeKind.Moved, Node = node, OldParent = oldParent, OldIndex = oldIndex,
            NewParent = newParent, NewIndex = newIndex
        };
    }

    private MudExTreeEditChange<T> PlanMoveUp(T node) => IndexOf(node) is var i and > 0 ? PlanMove(node, ParentOf(node), i - 1) : null;

    private MudExTreeEditChange<T> PlanMoveDown(T node) => IndexOf(node) is var i and >= 0 ? PlanMove(node, ParentOf(node), i + 1) : null;

    private MudExTreeEditChange<T> PlanIndent(T node)
    {
        var index = IndexOf(node);
        var above = index > 0 ? ChildrenOf(ParentOf(node))[index - 1] : null;
        return IsGroup(above) ? PlanMove(node, above, End) : null;
    }

    private MudExTreeEditChange<T> PlanOutdent(T node)
    {
        var parent = ParentOf(node);
        return parent == null ? null : PlanMove(node, ParentOf(parent), IndexOf(parent) + 1);
    }

    private MudExTreeEditChange<T> PlanDrop(MudExTreeViewDropInfo<MudExTreeEditNode<T>> info)
    {
        var node = info.DraggedNode?.Value;
        var target = info.TargetNode;
        if (target == null || info.Position == MudExTreeViewDropPosition.Inside)
            return PlanMove(node, target?.Value, End);

        var targetIndex = CheckedIndex(target);
        if (targetIndex < 0)
            return null;
        var index = targetIndex + (info.Position == MudExTreeViewDropPosition.After ? 1 : 0);
        // The node leaves its list first, so a slot below it moves up by one.
        if (NodeOf(node) is { } dragged && dragged.Parent == target.Parent && dragged.Index < index)
            index--;
        return PlanMove(node, target.Parent?.Value, index);
    }

    #endregion

    #region Applying

    private Task<bool> ApplyMoveAsync(MudExTreeEditChange<T> change) => ApplyAsync(change, c =>
    {
        ChildrenOf(c.OldParent).RemoveAt(c.OldIndex);
        ChildrenOf(c.NewParent).Insert(c.NewIndex, c.Node);
        Expand(c.NewParent);
    });

    private async Task<bool> ApplyAsync(MudExTreeEditChange<T> change, Action<MudExTreeEditChange<T>> apply)
    {
        if (!IsAllowed(change))
            return false;

        apply(change);
        Sync();
        var specific = change.Kind switch
        {
            MudExTreeEditChangeKind.Added => NodeAdded,
            MudExTreeEditChangeKind.Removed => NodeRemoved,
            MudExTreeEditChangeKind.Renamed => NodeRenamed,
            _ => NodeMoved
        };
        await specific.InvokeAsync(change);
        await Changed.InvokeAsync(change);
        StateHasChanged();
        return true;
    }

    private async Task<T> AddAsync(Func<T, T> factory, T parent)
    {
        if (factory == null || ChildrenOf(parent) == null)
            return null;
        var item = factory(parent);
        if (!await InsertAsync(item, parent))
            return null;
        await SelectAsync(item);
        if (RenameAfterAdd)
            BeginRename(item);
        return item;
    }

    private void Expand(T node)
    {
        if (NodeOf(node) is { } n)
            _tree?.SetExpanded(n, true);
    }

    #endregion

    #region Sync with the consumer's lists

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        Sync();
    }

    // Wraps the consumer's lists in nodes for the tree view. A node keeps its wrapper for as long as it is in
    // the tree, which is what keeps it expanded and selected across changes.
    private void Sync()
    {
        var seen = new HashSet<MudExTreeEditNode<T>>();
        _roots = Wrap(Items, null, seen);
        foreach (var gone in _nodes.Where(p => !seen.Contains(p.Value)).ToList())
        {
            _nodes.Remove(gone.Key);
            _nodeElements.Remove(gone.Value);
            _tree?.Forget(gone.Value);
        }
    }

    private List<MudExTreeEditNode<T>> Wrap(IList<T> items, MudExTreeEditNode<T> parent, HashSet<MudExTreeEditNode<T>> seen)
    {
        var result = new List<MudExTreeEditNode<T>>();
        foreach (var item in items ?? [])
        {
            if (item == null)
                continue;
            if (!_nodes.TryGetValue(item, out var node))
                _nodes[item] = node = new MudExTreeEditNode<T>(item);
            if (!seen.Add(node))
            {
                // The same reference twice, or a cycle: shown once, at its first place.
                WarnDuplicateOnce(item);
                continue;
            }
            node.Parent = parent;
            node.Index = result.Count;
            var children = ChildrenSelector?.Invoke(item);
            node.Children = children == null ? null : new HashSet<MudExTreeEditNode<T>>(Wrap(children, node, seen));
            result.Add(node);
        }
        foreach (var node in result)
            node.SetSize = result.Count;
        return result;
    }

    internal MudExTreeEditNode<T> NodeOf(T item) => item != null && _nodes.TryGetValue(item, out var node) ? node : null;

    // The index cached by the last Sync, if the list still agrees: O(1) per check, which matters because every
    // drop zone asks during a drag. -1 when the lists were changed from outside without a Refresh.
    private int CheckedIndex(MudExTreeEditNode<T> node)
    {
        var list = ChildrenOf(node.Parent?.Value);
        return list != null && node.Index < list.Count && ReferenceEquals(list[node.Index], node.Value) ? node.Index : -1;
    }

    #endregion

    private void WarnDuplicateOnce(T item)
    {
        if (_warnedDuplicate)
            return;
        _warnedDuplicate = true;
        Get<ILogger<MudExTreeEdit<T>>>()?.LogWarning(
            "MudExTreeEdit: \"{Item}\" is in the tree more than once. Every node needs its own reference; only its first place is shown and edited.",
            TextFunc(item));
    }

    #region UI handlers

    private bool CanEdit => !ReadOnly;

    private bool CanRename(T node) => CanEdit && SetText != null;

    private string DragScope => $"mud-ex-tree-edit-{ElementId}";

    private bool CanDropHere(MudExTreeViewDropInfo<MudExTreeEditNode<T>> info) => IsAllowed(PlanDrop(info));

    private Task OnDroppedAsync(MudExTreeViewDropInfo<MudExTreeEditNode<T>> info) => ApplyMoveAsync(PlanDrop(info));

    private Task OnTreeSelectedAsync(MudExTreeEditNode<T> node) => SelectAsync(node?.Value);

    private string IconOf(T node) => IconFunc != null
        ? IconFunc(node)
        : IsGroup(node) ? Icons.Material.Outlined.Folder : Icons.Material.Outlined.Article;

    private async Task OnNodeKeyDownAsync(MudExTreeEditNode<T> node, KeyboardEventArgs e)
    {
        var item = node.Value;
        if (e.Key == "Enter")
        {
            _tree?.RenderedTreeComponent?.NodeClick(node);
            return;
        }
        // The tree pattern without Ctrl: Right opens a group or goes to its first child, Left closes it or goes to the parent.
        if (!e.CtrlKey && !e.AltKey && e.Key is "ArrowRight" or "ArrowLeft")
        {
            await ExpandOrFocusAsync(node, e.Key == "ArrowRight");
            return;
        }
        if (!CanEdit)
            return;

        // Ctrl and not Alt: Alt+Left and Alt+Right are back and forward in every browser.
        var moved = (e.Key, e.CtrlKey) switch
        {
            ("ArrowUp", true) when Actions.HasFlag(MudExTreeEditActions.MoveUp) => await MoveUpAsync(item),
            ("ArrowDown", true) when Actions.HasFlag(MudExTreeEditActions.MoveDown) => await MoveDownAsync(item),
            ("ArrowRight", true) when Actions.HasFlag(MudExTreeEditActions.Indent) => await IndentAsync(item),
            ("ArrowLeft", true) when Actions.HasFlag(MudExTreeEditActions.Outdent) => await OutdentAsync(item),
            _ => false
        };
        if (moved)
            _focusAfterRender = item;
        else if (e.Key == "F2" && Actions.HasFlag(MudExTreeEditActions.Rename) && CanRename(item))
            BeginRename(item);
        else if (e.Key == "Delete" && Actions.HasFlag(MudExTreeEditActions.Delete))
            await DeleteAsync(item);
    }

    private async Task ExpandOrFocusAsync(MudExTreeEditNode<T> node, bool right)
    {
        var expanded = node.HasChildren && _tree?.RenderedTreeComponent?.IsExpanded(node) == true;
        if (right && node.HasChildren && !expanded)
            _tree?.SetExpanded(node, true);
        else if (!right && expanded)
            _tree?.SetExpanded(node, false);
        else if ((right ? (expanded ? node.Children.First() : null) : node.Parent) is { } next)
            await FocusNodeAsync(next);
    }

    // Built by hand: Razor does not see internal components.
    private static RenderFragment AfterRender(Func<Task> action) => builder =>
    {
        builder.OpenComponent<MudExTreeEditAfterRender>(0);
        builder.AddAttribute(1, nameof(MudExTreeEditAfterRender.Action), action);
        builder.CloseComponent();
    };

    private async Task FocusNodeAsync(MudExTreeEditNode<T> node)
    {
        _focusAfterRender = null;
        if (!_nodeElements.TryGetValue(node, out var element))
            return;
        try
        {
            await element.FocusAsync();
        }
        catch (Exception)
        {
            // Gone again before the focus arrived; focus is a nicety.
        }
    }

    private async Task SelectRenameTextAsync()
    {
        if (!_selectRenameText || _renameField == null)
            return;
        _selectRenameText = false;
        await _renameField.SelectAsync();
    }

    private async Task OnRenameKeyDownAsync(KeyboardEventArgs e)
    {
        if (e.Key == "Enter")
            await CommitRenameAsync();
        else if (e.Key == "Escape")
            CancelRename();
    }

    #endregion
}
