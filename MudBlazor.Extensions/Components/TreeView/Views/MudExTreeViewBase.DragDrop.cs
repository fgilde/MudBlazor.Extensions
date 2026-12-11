using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using MudBlazor.Extensions.Attribute;
using MudBlazor.Extensions.Helper;
using Nextended.Core.Extensions;
using Nextended.Core.Types;

namespace MudBlazor.Extensions.Components;

// The handlers sit on the wrapper RenderItemContent puts around each node's content, so every view mode
// gets drag and drop without opting in.
public abstract partial class MudExTreeViewBase<TItem>
{
    // One browser, one drag: one slot per closed generic, which is what lets two instances exchange nodes. The
    // slot is per service scope, because on Blazor Server all circuits share the statics, and a drag in one
    // browser must not show drop zones in another.
    private static readonly ConditionalWeakTable<object, MudExTreeViewDragState<TItem>> ActiveDrags = new();
    private static readonly object NoScope = new();

    private object DragOwner => (object)ServiceProvider ?? NoScope;

    private MudExTreeViewDragState<TItem> ActiveDrag
    {
        get => ActiveDrags.TryGetValue(DragOwner, out var drag) ? drag : null;
        set
        {
            if (value == null)
                ActiveDrags.Remove(DragOwner);
            else
                ActiveDrags.AddOrUpdate(DragOwner, value);
        }
    }

    private int _dndKeyCounter;

    private readonly Dictionary<string, TItem> _dndNodesByKey = new();
    private readonly Dictionary<TItem, string> _dndKeysByNode = new();
    private TItem _dragOverNode;
    private MudExTreeViewDropPosition _dragOverPosition;
    private string _externalDropTargetKey;
    private InputFile _externalDropInput;
    private IJSObjectReference _externalDropJs;
    private DotNetObjectReference<MudExTreeViewBase<TItem>> _externalDropRef;

    /// <summary>
    /// Lets the user drag nodes out of this tree view.
    /// </summary>
    [Parameter, SafeCategory("Behavior")]
    public bool AllowDrag { get; set; }

    /// <summary>
    /// Decides per node whether it may be dragged. Only consulted when <see cref="AllowDrag"/> is set.
    /// </summary>
    [Parameter, SafeCategory("Behavior")]
    public Func<TItem, bool> AllowDragFunc { get; set; }

    /// <summary>
    /// Lets the user drop nodes, and files from outside the browser, onto this tree view.
    /// </summary>
    [Parameter, SafeCategory("Behavior")]
    public bool AllowDrop { get; set; }

    /// <summary>
    /// Decides whether a specific drop is allowed. Runs after the built-in checks, which already refuse a drop
    /// on the dragged node itself and a drop into the dragged node's own subtree.
    /// </summary>
    [Parameter, SafeCategory("Behavior")]
    public Func<MudExTreeViewDropInfo<TItem>, bool> CanDropFunc { get; set; }

    /// <summary>
    /// Lets the user drop a node above or below another node, not only onto it. While a drag is in progress
    /// each node splits into drop zones, and <see cref="OnNodeDropped"/> reports the zone in
    /// <see cref="MudExTreeViewDropInfo{TItem}.Position"/>. Use it when the order of the nodes matters.
    /// </summary>
    [Parameter, SafeCategory("Behavior")]
    public bool AllowDropBetweenNodes { get; set; }

    /// <summary>
    /// Two tree views accept each other's nodes only when their scope matches. Change it to keep unrelated
    /// trees on the same page from exchanging nodes.
    /// </summary>
    [Parameter, SafeCategory("Behavior")]
    public string DragScope { get; set; } = "mud-ex-tree-view";

    /// <summary>
    /// Raised when a node was dropped on this tree view and every check allowed it. Moving the node is the
    /// consumer's job: the tree view does not touch the structure.
    /// </summary>
    [Parameter, SafeCategory("Behavior")]
    public EventCallback<MudExTreeViewDropInfo<TItem>> OnNodeDropped { get; set; }

    /// <summary>
    /// Raised when files from outside the browser were dropped on a node.
    /// </summary>
    /// <remarks>Files only - a dropped folder arrives as nothing. Use <see cref="MudExUploadEdit"/> for those.</remarks>
    [Parameter, SafeCategory("Behavior")]
    public EventCallback<MudExTreeViewExternalDropInfo<TItem>> OnExternalFilesDropped { get; set; }

    /// <summary>
    /// Css class put on the wrapper of the node the pointer currently hovers during a drag.
    /// </summary>
    [Parameter, SafeCategory("Appearance")]
    public string DragOverClass { get; set; } = "mud-ex-tree-view-drag-over";

    /// <summary>The node the pointer currently hovers during a drag, if any.</summary>
    public TItem DragOverNode => _dragOverNode;

    /// <summary>Where the drag in progress would land relative to <see cref="DragOverNode"/>.</summary>
    public MudExTreeViewDropPosition DragOverPosition => _dragOverPosition;

    /// <summary>True while a drag started from any tree view of this node type in this app (circuit) is in progress.</summary>
    public bool IsDragging => ActiveDrag != null;

    /// <summary>Returns true when the given node may be dragged.</summary>
    public bool CanDrag(TItem node) =>
        AllowDrag && node != null && (AllowDragFunc?.Invoke(node) ?? true);

    /// <summary>
    /// Returns true when the drag in progress may be dropped on the given node. <c>null</c> asks for the tree
    /// itself, which means the root.
    /// </summary>
    public bool CanDrop(TItem node) => CanDrop(node, MudExTreeViewDropPosition.Inside);

    /// <summary>
    /// Returns true when the drag in progress may be dropped at the given position relative to the given node.
    /// Before and after are only possible with <see cref="AllowDropBetweenNodes"/>.
    /// </summary>
    public bool CanDrop(TItem node, MudExTreeViewDropPosition position)
    {
        if (!AllowDrop || ActiveDrag == null)
            return false;
        if (!string.Equals(ActiveDrag.Scope, DragScope, StringComparison.Ordinal))
            return false;

        if (position != MudExTreeViewDropPosition.Inside && (!AllowDropBetweenNodes || node == null))
            return false;

        var info = BuildDropInfo(node, position);

        // Not on itself and not into its own subtree. Path() is the node plus its ancestors, so one check does both.
        if (node != null && node.Path().Contains(info.DraggedNode))
            return false;

        return CanDropFunc?.Invoke(info) ?? true;
    }

    private MudExTreeViewDropInfo<TItem> BuildDropInfo(TItem target, MudExTreeViewDropPosition position) => new()
    {
        DraggedNode = ActiveDrag.Node,
        TargetNode = target,
        Position = position,
        SourceTreeView = ActiveDrag.Source,
        TargetTreeView = this,
        DragScope = ActiveDrag.Scope
    };

    /// <summary>Starts a drag for the given node.</summary>
    protected virtual void OnNodeDragStart(TItem node)
    {
        if (!CanDrag(node))
            return;
        ActiveDrag = new MudExTreeViewDragState<TItem> { Node = node, Source = this, Scope = DragScope };
        // The drop zones render only during a drag.
        if (AllowDropBetweenNodes)
            Update();
    }

    /// <summary>Ends the current drag, whether it was dropped or cancelled.</summary>
    protected virtual void OnNodeDragEnd()
    {
        ActiveDrag = null;
        _dragOverNode = default;
        Update();
    }

    /// <summary>Marks the given node as the current drop candidate.</summary>
    protected virtual void OnNodeDragOver(TItem node) => OnNodeDragOver(node, MudExTreeViewDropPosition.Inside);

    /// <summary>Marks the given node and position as the current drop candidate.</summary>
    protected virtual void OnNodeDragOver(TItem node, MudExTreeViewDropPosition position)
    {
        if (ReferenceEquals(_dragOverNode, node) && _dragOverPosition == position)
            return;
        if (!CanDrop(node, position))
        {
            // The node itself only gets the event while its drop zones are not rendered yet, which is the case
            // for a drag that started in another tree view: render so they show up.
            if (ShowsDropZones && position == MudExTreeViewDropPosition.Inside)
                Update();
            return;
        }
        _dragOverNode = node;
        _dragOverPosition = position;
        Update();
    }

    /// <summary>Clears the drop candidate when the pointer leaves the node.</summary>
    protected virtual void OnNodeDragLeave(TItem node) => OnNodeDragLeave(node, _dragOverPosition);

    /// <summary>Clears the drop candidate when the pointer leaves the given drop zone of the node.</summary>
    protected virtual void OnNodeDragLeave(TItem node, MudExTreeViewDropPosition position)
    {
        if (!ReferenceEquals(_dragOverNode, node) || _dragOverPosition != position)
            return;
        _dragOverNode = default;
        Update();
    }

    /// <summary>Completes a node drop.</summary>
    protected virtual Task OnNodeDrop(TItem node) => OnNodeDrop(node, MudExTreeViewDropPosition.Inside);

    /// <summary>Completes a node drop at the given position relative to the node.</summary>
    protected virtual async Task OnNodeDrop(TItem node, MudExTreeViewDropPosition position)
    {
        _dragOverNode = default;

        // External file drops raise this too and have no active drag - the hidden file input handles those.
        if (!CanDrop(node, position))
        {
            ActiveDrag = null;
            Update();
            return;
        }

        var info = BuildDropInfo(node, position);
        ActiveDrag = null;
        await OnNodeDropped.InvokeAsync(info);
        Update();
    }

    /// <summary>
    /// Stable per-node key for a data attribute, so a drop from JavaScript maps back to its node.
    /// </summary>
    protected string DragDropKey(TItem node)
    {
        if (node == null)
            return null;
        if (_dndKeysByNode.TryGetValue(node, out var existing))
            return existing;

        var key = $"n{++_dndKeyCounter}";
        _dndKeysByNode[node] = key;
        _dndNodesByKey[key] = node;
        return key;
    }

    /// <summary>
    /// Drops what the tree view remembers about a node that left the data for good (expanded state, drag and drop
    /// key), so a long running editor does not hold on to removed nodes.
    /// </summary>
    internal virtual void Forget(TItem node)
    {
        if (node == null)
            return;
        _expanded.Remove(node);
        if (_dndKeysByNode.Remove(node, out var key))
            _dndNodesByKey.Remove(key);
    }

    /// <summary>Whether the drag and drop wrapper is needed at all.</summary>
    protected bool HasDragDrop => AllowDrag || AllowDrop;

    /// <summary>Whether the before / inside / after drop zones are rendered over the nodes right now.</summary>
    protected bool ShowsDropZones => AllowDrop && AllowDropBetweenNodes && ActiveDrag != null
        && string.Equals(ActiveDrag.Scope, DragScope, StringComparison.Ordinal);

    /// <summary>
    /// The drop zones of a node, top to bottom. A node that does not accept the drag inside is split in two.
    /// </summary>
    protected IEnumerable<(MudExTreeViewDropPosition Position, double Top, double Height)> DropZonesFor(TItem node)
        => CanDrop(node, MudExTreeViewDropPosition.Inside)
            ? [(MudExTreeViewDropPosition.Before, 0, 30), (MudExTreeViewDropPosition.Inside, 30, 40), (MudExTreeViewDropPosition.After, 70, 30)]
            : [(MudExTreeViewDropPosition.Before, 0, 50), (MudExTreeViewDropPosition.After, 50, 50)];

    /// <summary>Css class of a node's drag and drop wrapper.</summary>
    protected virtual string DragDropClassStr(TreeViewItemContext<TItem> context) => MudExCssBuilder
        .From("mud-ex-tree-view-dnd")
        .AddClass(DragOverClass, ReferenceEquals(_dragOverNode, context.Value))
        .AddClass($"{DragOverClass}-{_dragOverPosition.ToString().ToLowerInvariant()}", ShowsDropZones && ReferenceEquals(_dragOverNode, context.Value))
        .ToString();

    /// <summary>
    /// Inline style of the wrapper. Inline so it works without a stylesheet; override with
    /// <see cref="DragOverClass"/>.
    /// </summary>
    protected virtual string DragDropStyleStr(TreeViewItemContext<TItem> context)
    {
        var position = ShowsDropZones ? "position: relative; " : null;
        if (!ReferenceEquals(_dragOverNode, context.Value))
            return position;
        return position + (_dragOverPosition switch
        {
            MudExTreeViewDropPosition.Before => "box-shadow: inset 0 3px 0 0 var(--mud-palette-primary);",
            MudExTreeViewDropPosition.After => "box-shadow: inset 0 -3px 0 0 var(--mud-palette-primary);",
            _ => "outline: 2px dashed var(--mud-palette-primary); outline-offset: -2px; border-radius: 4px;"
        });
    }

    /// <summary>Inline style of one drop zone, laid over the node while a drag is in progress.</summary>
    protected virtual string DropZoneStyleStr(double top, double height) =>
        $"position: absolute; left: 0; right: 0; top: {top}%; height: {height}%; z-index: 2;";

    private bool ListensForExternalFiles => AllowDrop && OnExternalFilesDropped.HasDelegate;

    /// <summary>
    /// Called from JavaScript right before the dropped files reach the hidden file input, so the change event
    /// that follows knows which node they belong to.
    /// </summary>
    [JSInvokable]
    public void SetExternalDropTargetKey(string key) => _externalDropTargetKey = key;

    private async Task OnExternalFilesSelected(InputFileChangeEventArgs args)
    {
        var key = _externalDropTargetKey;
        _externalDropTargetKey = null;

        var target = key != null && _dndNodesByKey.TryGetValue(key, out var node) ? node : default;
        var files = args.FileCount == 0 ? Array.Empty<IBrowserFile>() : args.GetMultipleFiles(args.FileCount);
        if (files.Count == 0)
            return;

        await OnExternalFilesDropped.InvokeAsync(new MudExTreeViewExternalDropInfo<TItem>
        {
            TargetNode = target,
            Files = files,
            TreeView = this
        });
        Update();
    }

    private async Task EnsureExternalDropListenerAsync()
    {
        if (!ListensForExternalFiles || _externalDropJs != null || _externalDropInput == null)
            return;

        _externalDropRef = DotNetObjectReference.Create(this);
        try
        {
            _externalDropJs = await JsRuntime.InvokeAsync<IJSObjectReference>(
                "MudExExternalFileDrop.attach", ElementId, _externalDropInput.Element, _externalDropRef);
        }
        catch (Exception)
        {
            // No script means no external file drop; node dragging is pure Blazor and keeps working.
            _externalDropRef.Dispose();
            _externalDropRef = null;
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);
        await EnsureExternalDropListenerAsync();
    }

    /// <inheritdoc />
    public override async ValueTask DisposeAsync()
    {
        if (_externalDropJs != null)
        {
            try
            {
                await _externalDropJs.InvokeVoidAsync("dispose");
                await _externalDropJs.DisposeAsync();
            }
            catch (Exception)
            {
                // ignore
            }

            _externalDropJs = null;
        }

        _externalDropRef?.Dispose();
        _externalDropRef = null;

        await base.DisposeAsync();
    }
}
