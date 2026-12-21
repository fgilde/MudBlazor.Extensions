# MudExTreeView & MudExTreeViewBreadcrumb

Enhanced tree view components with advanced features like breadcrumb navigation, search, and flexible selection modes.

## MudExTreeView Features

- ✅ **Hierarchical Display** - Display nested data structures
- ✅ **Multiple Selection Modes** - Single, multiple, or checkbox selection
- ✅ **Search & Filter** - Built-in search functionality
- ✅ **Breadcrumb Integration** - Automatic breadcrumb navigation
- ✅ **Customizable** - Flexible templates and styling

## Basic Usage

```razor
<MudExTreeView Items="@treeItems" />

@code {
    private List<TreeItem> treeItems = new()
    {
        new TreeItem { Text = "Folder 1" },
        new TreeItem { Text = "Folder 2" }
    };
}
```

## MudExTreeViewBreadcrumb

Display breadcrumb navigation for tree structures:

```razor
<MudExTreeViewBreadcrumb Items="@breadcrumbItems" />
```

## Drop before, inside or after a node

With `AllowDropBetweenNodes` a node can be dropped above or below another node, not only onto it.
`MudExTreeViewDropInfo.Position` (`Before`, `Inside`, `After`) says where. Without it every drop is `Inside`.

```razor
<MudExTreeView Items="@items" AllowDrag="true" AllowDrop="true" AllowDropBetweenNodes="true"
               OnNodeDropped="@(info => Move(info.DraggedNode, info.TargetNode, info.Position))" />
```

## MudExTreeEdit

An editable tree on your own ordered lists: add nodes and groups, rename inline, delete, reorder and move by drag
and drop (before, inside or after a node) or with the node menu and keyboard. The editor changes the lists in
place and reports every change; `CanChange` can refuse one before it happens.

```razor
<MudExTreeEdit T="Entry"
               Items="@items"
               ChildrenSelector="@(e => e.Children)"
               TextFunc="@(e => e.Name)"
               SetText="@((e, name) => e.Name = name)"
               CreateNode="@(_ => new Entry { Name = "New page" })"
               CreateGroup="@(_ => new Entry { Name = "New folder", Children = new() })"
               CanChange="@(c => c.Kind != MudExTreeEditChangeKind.Removed || c.Node.Children?.Count is null or 0)"
               NodeMoved="@(c => Console.WriteLine($"{c.Node.Name}: {c.OldIndex} -> {c.NewIndex}"))"
               @bind-SelectedNode="selected" />

@code {
    // Children == null is a page (leaf), a list is a folder (group).
    public class Entry { public string Name { get; set; } public List<Entry> Children { get; set; } }

    private Entry selected;
    private List<Entry> items = [new() { Name = "Docs", Children = [new() { Name = "Install" }] }, new() { Name = "Changelog" }];
}
```

| Parameter | |
|---|---|
| `Items`, `ChildrenSelector` | the ordered root list and the children of a node (`null` = leaf); changed in place |
| `TextFunc`, `SetText` | the text of a node and how to rename it (renaming only when set) |
| `CreateNode`, `CreateGroup` | factories for the add actions (parent, `null` for the root) |
| `CanChange` | sees a `MudExTreeEditChange<T>` before every change, return false to refuse it |
| `NodeAdded`, `NodeRemoved`, `NodeRenamed`, `NodeMoved`, `Changed` | after a change, with old and new parent and index |
| `NodeTemplate`, `NodeActions`, `IconFunc`, `ToolBarContent` | node content, extra menu entries, icons, toolbar |
| `Actions`, `HideDisallowedActions` | `Actions` (`[Flags] MudExTreeEditActions`, default `All`) chooses which built-in entries and shortcuts exist: `MoveUp`, `MoveDown`, `Indent`, `Outdent`, `Rename`, `Delete`, `AddNode`, `AddGroup`; `HideDisallowedActions` leaves out the move, indent, outdent and delete entries `CanChange` refuses for a node instead of showing them disabled, a node menu with no entries left is not shown |
| `ReadOnly`, `AllowDragDrop`, `ConfirmDelete`, `RenameAfterAdd`, `Dense` | behaviour |
| `ViewMode`, `ToggleableViewModes`, `TreeViewModeToggleComponent`, `FilterMode` | the MudExTreeView view modes and search |

Methods for code: `InsertAsync`, `AddNodeAsync`, `AddGroupAsync`, `RemoveAsync`, `DeleteAsync`, `RenameAsync`,
`MoveAsync`, `MoveUpAsync`, `MoveDownAsync`, `IndentAsync`, `OutdentAsync`, `BeginRename`, `SelectAsync`,
`ExpandAll`, `CollapseAll`, `Refresh` (after the lists changed from outside), `ParentOf`, `IndexOf`.

Keyboard on a focused node: F2 rename, Del delete, Ctrl+Up/Down move, Ctrl+Right indent, Ctrl+Left outdent,
Enter select, Right opens a group or goes to its first child, Left closes it or goes to its parent. The nodes are
`treeitem`s of a `tree` in every view mode, with `aria-expanded`, `aria-selected`, level and position. In the rename field Enter keeps and Escape discards the new text.

## Live Demo

[Tree View Demo](https://www.mudex.org/tree-view) · [Tree Edit Demo](https://www.mudex.org/tree-edit)
