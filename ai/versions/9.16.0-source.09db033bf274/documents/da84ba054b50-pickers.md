# Picker Components

MudBlazor.Extensions provides several specialized picker components for selecting colors, icons, fonts, enums, and more.

## MudExColorPicker

Enhanced color picker with advanced features and color utilities integration.

### Basic Usage

```razor
<MudExColorPicker @bind-Value="@selectedColor" />
```

### Features

- Color selection with various formats (RGB, HEX, HSL)
- Support for transparency/alpha channel
- Color swatches and presets
- Integration with MudExColor utilities
- Inline or dialog mode

### Example

```razor
@code {
    private MudExColor selectedColor = MudExColor.Primary;
}

<MudExColorPicker @bind-Value="@selectedColor" 
                  Label="Select Color"
                  ShowAlpha="true" />
```

## MudExIconPicker

Icon picker component for selecting from MudBlazor icons library.

### Basic Usage

```razor
<MudExIconPicker @bind-Value="@selectedIcon" />
```

### Features

- Search and filter icons
- Category-based browsing
- Preview selected icon
- Support for custom icon sets
- Inline or dialog mode

### Example

```razor
@code {
    private string selectedIcon = Icons.Material.Filled.Home;
}

<MudExIconPicker @bind-Value="@selectedIcon" 
                 Label="Select Icon"
                 ShowPreview="true" />
```

## MudExFontSelect

Font selection component with preview functionality.

### Basic Usage

```razor
<MudExFontSelect @bind-Value="@selectedFont" />
```

### Features

- Browse system and web fonts
- Live font preview
- Font family and weight selection
- Google Fonts integration
- Custom font support

### Example

```razor
@code {
    private string selectedFont = "Roboto";
}

<MudExFontSelect @bind-Value="@selectedFont" 
                 Label="Select Font"
                 ShowPreview="true" />
```

## MudExEnumSelect

Specialized select component for enum types with automatic option generation.

### Basic Usage

```razor
<MudExEnumSelect T="MyEnum" @bind-Value="@selectedValue" />
```

### Features

- Automatic enum value discovery
- Display name attributes support
- Description tooltips
- Icon support for enum values
- Grouping support

### Example

```razor
@code {
    public enum Priority
    {
        [Display(Name = "Low Priority")]
        Low,
        [Display(Name = "Medium Priority")]
        Medium,
        [Display(Name = "High Priority")]
        High
    }

    private Priority selectedPriority = Priority.Medium;
}

<MudExEnumSelect T="Priority" 
                 @bind-Value="@selectedPriority" 
                 Label="Select Priority" />
```

## MudExCultureSelect

Culture and language selection component.

### Basic Usage

```razor
<MudExCultureSelect @bind-Culture="@selectedCulture" />
```

### Features

- Browse available cultures
- Display culture names in native language
- Filter and search cultures
- Support for specific or neutral cultures
- Flag icons for countries

### Example

```razor
@code {
    private CultureInfo selectedCulture = CultureInfo.CurrentCulture;
}

<MudExCultureSelect @bind-Culture="@selectedCulture" 
                    Label="Select Language"
                    ShowFlags="true" />
```

## MudExHierarchySelect

Chooses one item of a tree, for example customs tariff codes, product categories or locations. The field shows the chosen item with its path ("01 Live animals › 0101 Live horses"). The dropdown shows one level at a time with a breadcrumb back up; the count button of a row opens its children, and the level slides forward and back. The search covers every level by text and code and shows each hit with its path; codes that start with the search text come first. At most `MaxItems` rows are rendered (a note tells how many more there are), so lists of thousands stay fast.

### Basic Usage

A flat list with parent keys:

```razor
<MudExHierarchySelect TItem="Category"
                      Items="@categories"
                      KeyFunc="@(c => c.Id)"
                      ParentKeyFunc="@(c => c.ParentId)"
                      TextFunc="@(c => c.Name)"
                      Label="Category"
                      @bind-Value="@category" />
```

Nested items:

```razor
<MudExHierarchySelect TItem="Place" Items="@continents" ChildrenSelector="@(p => p.Children)" TextFunc="@(p => p.Name)" @bind-Value="@office" />
```

Codes whose parent is their longest prefix (01 › 0101 › 010121) need no parent column: `MudExHierarchy.PrefixParentFunc` builds it.

```razor
@using MudBlazor.Extensions.Helper

<MudExHierarchySelect TItem="TariffCode"
                      Items="@codes"
                      KeyFunc="@(c => c.Code.Trim())"
                      ParentKeyFunc="@MudExHierarchy.PrefixParentFunc(codes, c => c.Code)"
                      CodeFunc="@(c => c.Code)"
                      TextFunc="@(c => c.Text)"
                      AllowSelectionOfNonEmptyNodes="true"
                      ItemFilter="@(c => c.Visible)"
                      @bind-Value="@code" />
```

`MudExHierarchy.PrefixParents(codes)` returns the same parents as a dictionary (code to parent code, null at the top).

### Parameters

| Parameter | |
|---|---|
| `Items` | all items with `ParentKeyFunc` (or a flat list without it), the roots with `ChildrenSelector` |
| `ChildrenSelector` | the children of an item; null or empty for a leaf |
| `KeyFunc`, `ParentKeyFunc` | key of an item (default: the item) and of its parent; an unknown or null parent key makes a top-level item |
| `TextFunc`, `CodeFunc` | text (default `ToString()`) and an optional code shown as a chip, in the path and the breadcrumb; both are searched |
| `AllowSelectionOfNonEmptyNodes` | as in MudExTreeView: true lets a parent be chosen as a whole (its level starts with a "Choose all of ..." row); false (default) allows only leaves, and choosing a parent, in a level or among the search hits, opens its children |
| `ItemFilter` | only items it returns true for are offered; the children of a left out item move up to its nearest offered ancestor; a chosen item that is left out still shows in the field |
| `ItemTemplate` | own content for an item's text; code chip, path, check mark and children button stay |
| `LevelAnimation`, `LevelAnimationDuration` | the level change animation (`AnimationType`, default `Slide`, 220 ms): forward it enters from the right, back from the left; null turns it off, `prefers-reduced-motion` leaves it out |
| `MaxItems` | the most rows rendered at once (default 100) |
| `SearchDebounceInterval`, `SearchPlaceholder` | search delay in ms (default 150) and placeholder |
| `ShowPathInField`, `PathSeparator` | the field shows the path (default) or the item alone; separator " › " |
| `ShowKeyboardHints`, `ListMaxHeight`, `PopoverClass`, `Dense`, `Clearable` | appearance |
| `Label`, `Placeholder`, `HelperText`, `Variant`, `Margin`, `Disabled`, `ReadOnly` | as on every MudBlazor input |
| `Required`, `RequiredError`, `Validation`, `For` | MudBlazor form validation (`MudForm`, `EditForm`) |

Keyboard: ↑ ↓ move, Enter chooses (or opens a parent when only leaves can be chosen), → opens the children, ← goes back, Esc closes. In the field, ↓, Enter or Space open the dropdown, Delete clears. `OpenAsync()`, `Close()`, `Refresh()` (after `Items` changed in place) and `Ancestors(item)` work from code. Texts go through the component's localizer.

[Hierarchy Select Demo](https://www.mudex.org/hierarchy-select)

## MudExPicker

Base picker component for creating custom pickers.

### Features

- Dialog or inline mode
- Customizable picker content
- Action buttons (OK, Cancel)
- Keyboard navigation
- Validation support

### Example

```razor
<MudExPicker Label="Custom Picker" 
             PickerOpened="@OnPickerOpened"
             PickerClosed="@OnPickerClosed">
    <PickerContent>
        <!-- Your custom picker content -->
    </PickerContent>
</MudExPicker>
```

## Best Practices

- Use appropriate picker for the data type being selected
- Enable search/filter for large datasets
- Provide clear labels and descriptions
- Consider inline vs dialog mode based on available space
- Use validation to ensure required selections

## See Also

- [Form Components](https://github.com/fgilde/MudBlazor.Extensions/blob/09db033bf2744a19501aeeaaf7efc20167066fde/docs/components/other-components.md)
- [Object Edit](https://github.com/fgilde/MudBlazor.Extensions/blob/09db033bf2744a19501aeeaaf7efc20167066fde/docs/components/object-edit.md) - Pickers are automatically used in object editing
- [Utilities](https://github.com/fgilde/MudBlazor.Extensions/blob/09db033bf2744a19501aeeaaf7efc20167066fde/docs/utilities/index.md)
