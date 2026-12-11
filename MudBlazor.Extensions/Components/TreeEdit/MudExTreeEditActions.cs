namespace MudBlazor.Extensions.Components;

/// <summary>
/// The built-in actions of a <see cref="MudExTreeEdit{T}"/>, see <see cref="MudExTreeEdit{T}.Actions"/>.
/// </summary>
[Flags]
public enum MudExTreeEditActions
{
    /// <summary>No built-in action.</summary>
    None = 0,

    /// <summary>Move up (menu, Ctrl+Up).</summary>
    MoveUp = 1,

    /// <summary>Move down (menu, Ctrl+Down).</summary>
    MoveDown = 2,

    /// <summary>Indent (menu, Ctrl+Right).</summary>
    Indent = 4,

    /// <summary>Outdent (menu, Ctrl+Left).</summary>
    Outdent = 8,

    /// <summary>Rename (menu, F2).</summary>
    Rename = 16,

    /// <summary>Delete (menu, Del).</summary>
    Delete = 32,

    /// <summary>Add node (toolbar, group menu).</summary>
    AddNode = 64,

    /// <summary>Add group (toolbar, group menu).</summary>
    AddGroup = 128,

    /// <summary>All built-in actions.</summary>
    All = MoveUp | MoveDown | Indent | Outdent | Rename | Delete | AddNode | AddGroup
}
