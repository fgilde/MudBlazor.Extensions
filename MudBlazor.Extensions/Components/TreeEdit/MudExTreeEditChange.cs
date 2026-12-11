using Nextended.Core.Types;

namespace MudBlazor.Extensions.Components;

/// <summary>
/// What a <see cref="MudExTreeEditChange{T}"/> does.
/// </summary>
public enum MudExTreeEditChangeKind
{
    /// <summary>A node was added.</summary>
    Added,

    /// <summary>A node was removed, together with its children.</summary>
    Removed,

    /// <summary>A node got a new text.</summary>
    Renamed,

    /// <summary>A node moved to another position or parent.</summary>
    Moved
}

/// <summary>
/// One change of a <see cref="MudExTreeEdit{T}"/>. <see cref="MudExTreeEdit{T}.CanChange"/> sees it before it is
/// applied, the change events after.
/// </summary>
public class MudExTreeEditChange<T>
{
    /// <summary>What the change does.</summary>
    public MudExTreeEditChangeKind Kind { get; init; }

    /// <summary>The node that is added, removed, renamed or moved.</summary>
    public T Node { get; init; }

    /// <summary>The parent before the change, <c>null</c> for the root. Not set for <see cref="MudExTreeEditChangeKind.Added"/>.</summary>
    public T OldParent { get; init; }

    /// <summary>The index in the parent's children before the change, -1 for <see cref="MudExTreeEditChangeKind.Added"/>.</summary>
    public int OldIndex { get; init; } = -1;

    /// <summary>The parent after the change, <c>null</c> for the root. Not set for <see cref="MudExTreeEditChangeKind.Removed"/>.</summary>
    public T NewParent { get; init; }

    /// <summary>The index in the new parent's children after the change, -1 for <see cref="MudExTreeEditChangeKind.Removed"/>.</summary>
    public int NewIndex { get; init; } = -1;

    /// <summary>The text before a <see cref="MudExTreeEditChangeKind.Renamed"/> change.</summary>
    public string OldText { get; init; }

    /// <summary>The text after a <see cref="MudExTreeEditChangeKind.Renamed"/> change.</summary>
    public string NewText { get; init; }
}

/// <summary>
/// The node <see cref="MudExTreeEdit{T}"/> hands to the <see cref="MudExTreeView{T}"/> it renders with. The tree view
/// needs <see cref="IHierarchical{T}"/>, the editor works on the consumer's ordered lists, this connects the two.
/// </summary>
internal sealed class MudExTreeEditNode<T> : IHierarchical<MudExTreeEditNode<T>>, IChildInfo
{
    public MudExTreeEditNode(T value) => Value = value;

    public T Value { get; }

    public MudExTreeEditNode<T> Parent { get; set; }

    // Rebuilt from the consumer's list on every change and never removed from, so it enumerates in the
    // list's order. ponytail: relies on HashSet keeping insertion order without removals; a tree view with an
    // ordered children hook would make that explicit.
    public HashSet<MudExTreeEditNode<T>> Children { get; set; }

    public bool IsGroup => Children != null;

    public bool HasChildren => Children?.Count > 0;

    public int Index { get; set; }

    public int SetSize { get; set; }

    public int Level => Parent == null ? 1 : Parent.Level + 1;
}

/// <summary>
/// Runs an action after it rendered. Placed inside a node's content, it runs after that content reached the DOM,
/// which the editor's own after render does not guarantee: the tree view may render the node in a later batch.
/// </summary>
internal sealed class MudExTreeEditAfterRender : Microsoft.AspNetCore.Components.ComponentBase
{
    [Microsoft.AspNetCore.Components.Parameter] public Func<Task> Action { get; set; }

    protected override Task OnAfterRenderAsync(bool firstRender) => Action?.Invoke() ?? Task.CompletedTask;
}
