using BlazorJS;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using MudBlazor.Extensions.Attribute;
using Nextended.Blazor.Helper;
using MudBlazor.Extensions.Services;
using MudBlazor.Extensions.Components.ObjectEdit;
using MudBlazor.Extensions.Core;
using MudBlazor.Extensions.Core.Enums;
using MudBlazor.Extensions.Helper;
using MudBlazor.Extensions.Helper.Internal;
using MudBlazor.Extensions.Options;
using Nextended.Core.Extensions;
using Nextended.Core.Helper;
using MudBlazor.Interop;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using MudBlazor.Extensions.Core.Css;

namespace MudBlazor.Extensions.Components;

/// <summary>
/// Component to display a file in a iframe or object tag or in a registered viewer that implements IMudExFileDisplay
/// </summary>
public partial class MudExFileDisplay : IMudExFileDisplayInfos
{

    #region private fields
    
    private (MudExDimension? Dimension, MudExPosition? Position)? _lastInfoDialogLocation;
    private DynamicComponent _currentFileDisplay;
    private bool _internalCall;
    private bool _isNativeRendered;
    private bool _resolvingViewer;
    private string _id = Guid.NewGuid().ToString();
    private (string tag, Dictionary<string, object> attributes)? renderInfos;
    private BrowserInfo _info;
    private bool _internalOverwrite;
    private string _blockedUrl;
    private string _createdUrl;
    // Viewers get this component as FileDisplayInfos, so they can't tell a new file by reference; the key gives them a fresh instance per file
    private int _fileVersion;
    private (string Url, Stream Stream, bool FallBackInIframe, bool SandBoxIframes, string Message)? _redirectedFrom;
    private List<IMudExFileDisplay> _possibleRenderControls;

    // Replacement for the original (Type, bool, IDictionary<...>) ValueTuple — ValueTuple
    // elements cannot carry [DynamicallyAccessedMembers] so the trimmer would drop the
    // members needed when the Type is rendered via DynamicComponent. The mutable record
    // class allows ControlType to be cleared without re-allocating.
    private sealed class ComponentForFileInfo
    {
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
        public Type ControlType { get; set; }

        public bool ShouldAddDiv { get; init; }

        public IDictionary<string, object> Parameters { get; init; }
    }

    private ComponentForFileInfo _componentForFile;
    private Stream _contentStream;
    private bool _errorClosed;
    private IMudExFileEditor _editor;
    private CancellationTokenSource _componentCts = new();
    private long? _fileMetaSize;
    private IDictionary<string, object> _fileMetaInformation;
    private object _fileMetaSourceKey;
    private int _metaProbes;

    [Inject] private IJsApiService JsApiService { get; set; }

    /// <summary>
    /// Reference to the FileService
    /// </summary>
    [Inject] public MudExFileService FileService { get; set; }

    #endregion

    #region Parameters and Properties

    /// <summary>
    /// Status text to display in center of file display
    /// </summary>
    //[Parameter, SafeCategory("Appearance")]
    public string StatusText { get; private set; }

    /// <summary>
    /// Specify types of IMudExFileDisplay that should be ignored
    /// </summary>
    [Parameter]
    public Type[] IgnoredRenderControls { get; set; }

    /// <summary>
    /// When true the name of current render control is displayed on the top right
    /// </summary>
    [Parameter]
    public bool ShowRenderer { get; set; }

    /// <summary>
    /// When true the Filename is displayed on the top right
    /// </summary>
    [Parameter]
    public bool ShowFileName { get; set; }

    /// <summary>
    /// How to handle the stream url
    /// </summary>
    [Parameter, SafeCategory("Behaviour")]
    public StreamUrlHandling StreamUrlHandling { get; set; } = StreamUrlHandling.BlobUrl;

    /// <summary>
    /// You can set this object with any simple data object that then is used to display file infos
    /// </summary>
    [Parameter]
    [SafeCategory("Data")]
    public object FileInfo { get; set; }

    /// <summary>
    /// If true, compact vertical padding will be applied to items.
    /// </summary>
    [Parameter]
    [SafeCategory(CategoryTypes.List.Appearance)]
    public bool Dense { get; set; }

    /// <summary>
    /// Url to access file can also be a data Url
    /// </summary>
    [Parameter]
    [SafeCategory("Data")]
    public string Url { get; set; }

    /// <summary>
    /// ContentType of loaded file
    /// </summary>
    [Parameter]
    [SafeCategory("Data")]
    public string ContentType { get; set; }

    /// <summary>
    /// Can close file
    /// </summary>
    [Parameter]
    [SafeCategory("Behavior")]
    public bool CanClose { get; set; }

    /// <summary>
    /// Event for on close click
    /// </summary>
    [Parameter]
    [SafeCategory("Click action")]
    public EventCallback OnCloseClick { get; set; }

    /**
     * Should be true if file is not a binary one
     */
    [Parameter]
    [SafeCategory("Validation")]
    public bool FallBackInIframe { get; set; }

    /// <summary>
    /// Set this to false to show everything in iframe/object tag otherwise zip, images audio and video will displayed in correct tags
    /// </summary>
    [Parameter]
    [SafeCategory("Behavior")]
    public bool ViewDependsOnContentType { get; set; } = true;

    /// <summary>
    /// Set this to true to initially render native and ignore registered IMudExFileDisplay
    /// </summary>
    [Parameter]
    [SafeCategory("Behavior")]
    public bool ForceNativeRender { get; set; }

    /// <summary>
    /// Set to true to use image as background-url instead of img tag
    /// </summary>
    [Parameter]
    [SafeCategory("Appearance")]
    public bool ImageAsBackgroundImage { get; set; } = false;

    /// <summary>
    /// Set to true to display content error is content can't displayed
    /// </summary>
    [Parameter]
    [SafeCategory("Behavior")]
    public bool ShowContentError { get; set; } = true;

    /// <summary>
    /// Set to true to use sandbox mode on iframe to disallow some danger js invocation
    /// </summary>
    [Parameter]
    [SafeCategory("Behavior")]
    public bool SandBoxIframes { get; set; } = true;

    /// <summary>
    /// Set to true to allow user to download the loaded file
    /// </summary>
    [Parameter]
    [SafeCategory("Behavior")]
    public bool AllowDownload { get; set; } = true;

    /// <summary>
    /// Set to true to allow user to download the loaded file and specify directly a folder to save file in
    /// </summary>
    [Parameter]
    [SafeCategory("Behavior")]
    public bool AllowSaveAs { get; set; } = true;

    /// <summary>
    /// Set to true to allow the user to switch to edit mode if an editor is available for the file
    /// </summary>
    [Parameter]
    [SafeCategory("Behavior")]
    public bool AllowEdit { get; set; }

    /// <summary>
    /// True if the file is shown in an editor that accepts changes
    /// </summary>
    [Parameter]
    [SafeCategory("Behavior")]
    public bool EditMode { get; set; }

    /// <summary>
    /// Raised when the edit mode changes
    /// </summary>
    [Parameter]
    public EventCallback<bool> EditModeChanged { get; set; }

    /// <summary>
    /// If true editors may save to a local file when the host does not handle SaveRequested
    /// </summary>
    [Parameter]
    [SafeCategory("Behavior")]
    public bool AllowLocalSave { get; set; } = true;

    /// <summary>
    /// Raised before an editor saves, so the host can take over saving
    /// </summary>
    [Parameter]
    public EventCallback<MudExFileSaveRequest> SaveRequested { get; set; }

    /// <summary>
    /// Raised after an editor saved the file
    /// </summary>
    [Parameter]
    public EventCallback<MudExFileSavedEventArgs> Saved { get; set; }

    /// <summary>
    /// Raised when the editor gets unsaved changes or loses them
    /// </summary>
    [Parameter]
    public EventCallback<bool> IsDirtyChanged { get; set; }

    /// <summary>
    /// True if the active editor has unsaved changes
    /// </summary>
    public bool IsDirty { get; private set; }

    /// <summary>
    /// True if an editor is available that can edit the current file
    /// </summary>
    public bool CanEdit { get; private set; }

    /// <summary>
    /// Set to true to allow user to copy the file url to clipboard
    /// </summary>
    [Parameter]
    [SafeCategory("Behavior")]
    public bool AllowCopyUrl { get; set; } = true;

    /// <summary>
    /// Set to true to allow user to open url in new tab
    /// </summary>
    [Parameter]
    [SafeCategory("Behavior")]
    public bool AllowOpenInNewTab { get; set; } = true;

    /// <summary>
    /// Extra menu entries for this display. Actions registered in DI as <see cref="MudExFileAction"/> are shown in every display in addition.
    /// </summary>
    [Parameter]
    [SafeCategory("Behavior")]
    public IEnumerable<MudExFileAction> FileActions { get; set; }

    /// <summary>
    /// Filename
    /// </summary>
    [Parameter]
    [SafeCategory("Common")]
    public string FileName { get; set; }

    /// <summary>
    /// Content stream of the file.
    /// Note: This stream should not be closed or disposed.
    /// </summary>
    [Parameter, SafeCategory("Data")]
    public Stream ContentStream
    {
        get => _contentStream;
        set
        {
            if (_contentStream == value) return;
            _contentStream = value;
            Url = _contentStream != null ? null : Url;
        }
    }

    /// <summary>
    /// If true icons are colored
    /// </summary>
    [Parameter]
    [SafeCategory("Appearance")]
    public bool ColorizeIcons { get; set; }

    /// <summary>
    /// If true icons are colored
    /// </summary>
    [Parameter]
    [SafeCategory("Appearance")]
    public MudExColor IconColor { get; set; } = Color.Inherit;

    /// <summary>
    /// The frame drawn around the rendered file. 
    /// </summary>
    [Parameter, SafeCategory("Appearance")]
    public BorderStyle Border { get; set; } = BorderStyle.Dashed;
    

    /// <summary>
    /// Set to true to render a <see cref="MudExFileMetaView"/> with the file metadata inline, at the
    /// position given by <see cref="FileMetaPlacement"/>. Fed from the same data the info dialog uses.
    /// </summary>
    [Parameter, SafeCategory("Appearance")]
    public bool ShowFileMeta { get; set; }

    /// <summary>
    /// Where the inline <see cref="MudExFileMetaView"/> is rendered relative to the viewer content when
    /// <see cref="ShowFileMeta"/> is true.
    /// </summary>
    [Parameter, SafeCategory("Appearance")]
    public MudExFileMetaPlacement FileMetaPlacement { get; set; } = MudExFileMetaPlacement.Below;

    /// <summary>
    /// Raised whenever the metadata of the displayed file changes: the same set the info dialog shows, which
    /// is the file's own properties plus whatever the active <see cref="IMudExFileDisplay"/> contributes.
    /// </summary>
    /// <remarks>
    /// A viewer can only report what it has parsed, and parsing happens after the first render - a csv reports
    /// its column and row counts, a pdf its page count, an mp3 its bitrate. So this fires again when the
    /// viewer's contribution actually arrives, not just once. Consumers that render their own
    /// <see cref="MudExFileMetaView"/> somewhere else - a separate panel, a sidebar - bind to this instead of
    /// collecting anything themselves.
    /// </remarks>
    [Parameter, SafeCategory("Behavior")]
    public EventCallback<IDictionary<string, object>> FileMetaInformationChanged { get; set; }

    /// <summary>
    /// A function to handle content error.
    /// Return true if you have handled the error and false if you want to show the error message
    /// For example you can reset Url here to create a proxy fallback or display own not supported image or what ever.
    /// If you reset Url or Data here you need also to reset ContentType
    /// </summary>
    [Parameter]
    [SafeCategory("Validation")]
    public Func<IMudExFileDisplayInfos, Task<MudExFileDisplayContentErrorResult>> HandleContentErrorFunc { get; set; }

    /// <summary>
    /// Custom content error message to show if a native content from object or iframe raises an error
    /// </summary>
    [Parameter]
    [SafeCategory("Behavior")] public string CustomContentErrorMessage { get; set; }

    /// <summary>
    /// Gets or sets a general error message
    /// </summary>
    [Parameter]
    [SafeCategory("Behavior")] public string ErrorMessage { get; set; }


    /// <summary>
    /// Specify parameters for viewer controls. If a possible IMudExFileDisplay is found for current content type this parameters will be forwarded
    /// </summary>
    [Parameter, SafeCategory("Behavior")]
    public IDictionary<string, object> ParametersForSubControls { get; set; }

    /// <summary>
    /// Media Type for current file
    /// </summary>
    public string MediaType
    {
        get
        {
            var ct = ContentType;
            if (ct == null) return null;
            var idx = ct.IndexOf('/');
            return idx >= 0 ? ct[..idx].ToLowerInvariant() : ct.ToLowerInvariant();
        }
    }

    /// <summary>
    /// Returns a plugin that is useful to show the content if the content cant displayed 
    /// </summary>
    public BrowserContentTypePlugin PossiblePlugin { get; private set; }

    /// <summary>
    /// Current browser informations
    /// </summary>
    public BrowserInfo Info
    {
        get => _info;
        set
        {
            _info = value;

            // Null when browser detection has not answered - no javascript at all during prerendering and
            // under test. Then there is no plugin to look up either.
            PossiblePlugin = value == null ? null : BrowserContentTypePlugin.Find(value.BrowserName, ContentType);
            StateHasChanged();
        }
    }

    #endregion

    /// <summary>
    /// Called if the js side has a content render error.
    /// This function returns true if it's handled and false if not.
    /// </summary>
    [JSInvokable]
    public async Task<bool> HandleContentError()
    {
        if (_internalCall)
            return !(_internalCall = false);
        var result = HandleContentErrorFunc != null ? await HandleContentErrorFunc(this) : MudExFileDisplayContentErrorResult.Unhandled;
        if (HandleContentErrorFunc != null && result != null)
        {
            _internalCall = true;
            _internalOverwrite = true;
            _redirectedFrom ??= (Url, ContentStream, FallBackInIframe, SandBoxIframes, CustomContentErrorMessage);
            var wasFramed = FallBackInIframe;
            UpdateChangedFields(result);
            // the url made of a refused file has no type, a frame would stay empty with it
            if (!wasFramed && FallBackInIframe && ContentStream != null && Url != null && Url == _createdUrl)
            {
                Url = null;
                await EnsureUrlAsync(true);
                renderInfos = GetRenderInfos();
            }
            StateHasChanged();
        }

        return result?.IsHandled ?? false;
    }

    /// <inheritdoc/>
    public override object[] GetJsArguments() => base.GetJsArguments().Concat(new object[] { _id }).ToArray();

    /// <summary>
    /// Set the status text to display in center of file display
    /// </summary>
    public async Task<MudExFileDisplay> SetStatusTextAsync(string text)
    {
        StatusText = text;
        CallStateHasChanged();
        await Task.Delay(100);
        return this;
    }

    /// <summary>
    /// Opens the file in a new tab. Does nothing for a file that could run script there, unless <see cref="AllowActiveContent"/> is set.
    /// </summary>
    /// <returns></returns>
    public async Task OpenFileInNewTabAsync()
    {
        if (MayShowAsDocument)
            await JsRuntime.InvokeVoidAsync("window.open", await GetUrlAsync(), "_blank", "noreferrer");
    }

    /// <summary>
    /// Remove the status text
    /// </summary>
    public Task<MudExFileDisplay> RemoveStatusTextAsync() => SetStatusTextAsync(null);

    private void UpdateRenderInfos()
    {
        if (_componentForFile?.ControlType != null) return;
        renderInfos = null;
        StateHasChanged();

        renderInfos = GetRenderInfos();
        StateHasChanged();
    }

    /// <inheritdoc />
    public override async Task SetParametersAsync(ParameterView parameters)
    {
        EndRedirectOnNewFile(parameters);
        var updateRequired = (parameters.TryGetValue<Stream>(nameof(ContentStream), out var stream) && ContentStream != stream)
                             || (parameters.TryGetValue<string>(nameof(Url), out var url) && Url != url);

        if (updateRequired)
        {
            _componentForFile = null;
            _fileVersion++;
        }

        await base.SetParametersAsync(parameters);

        if (!updateRequired)
            return;

        await SetDirtyAsync(false);
        _errorClosed = false;
        ErrorMessage = null;
        // the banner is made visible by inline js on the native object tag - resetting the flags
        // is not enough, otherwise the next file keeps showing the error of the previous one
        CloseContentError();

        await EnsureUrlAsync();

        if (_internalOverwrite)
            return;

        UpdateRenderInfos();
    }

    // A redirect from HandleContentErrorFunc holds for the file that failed: parent renders pass that file again and
    // must not undo it, but another file ends it - otherwise every later file stays on the redirect target.
    private void EndRedirectOnNewFile(ParameterView parameters)
    {
        if (_redirectedFrom is not { } from)
            return;
        var url = parameters.TryGetValue<string>(nameof(Url), out var u) ? u : from.Url;
        var stream = parameters.TryGetValue<Stream>(nameof(ContentStream), out var s) ? s : from.Stream;
        if (url == from.Url && stream == from.Stream)
            return;
        (FallBackInIframe, SandBoxIframes, CustomContentErrorMessage) = (from.FallBackInIframe, from.SandBoxIframes, from.Message);
        _redirectedFrom = null;
        _internalOverwrite = _internalCall = false;
    }

    /// <inheritdoc/>
    protected override async Task OnParametersSetAsync()
    {
        _resolvingViewer = _componentForFile == null;
        var fs = Get<IMudExFileService>();
        var possibleRenderControls = GetServices<IMudExFileDisplay>().Where(c => c.GetType() != GetType() && !Ignored(c)).ToList();
        _possibleRenderControls = new List<IMudExFileDisplay>();
        foreach (var possibleRenderControl in possibleRenderControls)
        {
            if (await possibleRenderControl.CanHandleFileAsync(this, fs))
                _possibleRenderControls.Add(possibleRenderControl);
        }

        _editor = null;
        foreach (var editor in _possibleRenderControls.OfType<IMudExFileEditor>().OrderByDescending(c => c.RenderPriority))
        {
            if (!await editor.CanEditFileAsync(this, fs))
                continue;
            _editor = editor;
            break;
        }
        CanEdit = _editor != null;

        if (ViewDependsOnContentType && _componentForFile == null)
            _componentForFile = GetComponentForFile(_possibleRenderControls
                .OrderByDescending(c => c.RenderPriority)
                .FirstOrDefault(c => c.StartsActive && !ForceNativeRender));
        _resolvingViewer = false;

        if (EditMode && !CanEdit)
        {
            EditMode = false;
            await EditModeChanged.InvokeAsync(false);
            RebuildActiveComponent();
        }
        else if (EditMode && _componentForFile?.ControlType is { } active && !IsEditorType(active))
        {
            var editor = FindEditor();
            if (editor != null)
                _componentForFile = GetComponentForFile(editor);
        }
        else if (_componentForFile?.ControlType is { } current && IsEditorType(current)
                 && _componentForFile.Parameters.TryGetValue(nameof(IMudExFileEditor.ReadOnly), out var readOnly) && (bool)readOnly == EditMode)
        {
            RebuildActiveComponent();
        }
        if (!_internalOverwrite)
            renderInfos = GetRenderInfos();
        await base.OnParametersSetAsync();
    }

    private bool Ignored(IMudExFileDisplay mudExFileDisplay)
    {
        if(IgnoredRenderControls == null || IgnoredRenderControls.Length == 0)
            return false;
        return IgnoredRenderControls.Any(t => t.IsInstanceOfType(mudExFileDisplay));
    }


    private static bool IsEditorType(Type type) => typeof(IMudExFileEditor).IsAssignableFrom(type);

    private IMudExFileDisplay FindEditor() => _editor;

    private void RebuildActiveComponent()
    {
        var type = _componentForFile?.ControlType;
        if (type == null)
            return;
        var control = _possibleRenderControls?.FirstOrDefault(c => c.GetType() == type);
        if (control != null)
            _componentForFile = GetComponentForFile(control);
    }

    private async Task OnEditorDirtyChangedAsync(bool dirty) => await SetDirtyAsync(dirty);

    private async Task SetDirtyAsync(bool dirty)
    {
        if (IsDirty == dirty)
            return;
        IsDirty = dirty;
        await IsDirtyChanged.InvokeAsync(dirty);
        await NotifyJsDirtyAsync(dirty);
        await OnDirtyStateChangedAsync(dirty);
    }

    private async Task NotifyJsDirtyAsync(bool dirty)
    {
        if (JsReference == null)
            return;
        try
        {
            await JsReference.InvokeVoidAsync("setDirty", dirty);
        }
        catch (Exception e) when (e is JSDisconnectedException or ObjectDisposedException or TaskCanceledException)
        {
        }
    }

    /// <summary>
    /// Called after <see cref="IsDirty"/> changed.
    /// </summary>
    /// <param name="dirty">The new dirty state</param>
    protected virtual Task OnDirtyStateChangedAsync(bool dirty) => Task.CompletedTask;

    /// <summary>
    /// If true, closing the file or switching the renderer while <see cref="IsDirty"/> asks the user to save, discard or cancel.
    /// </summary>
    [Parameter]
    [SafeCategory("Behavior")]
    public bool ConfirmDiscardChanges { get; set; } = true;

    /// <summary>
    /// Asks the user what to do with unsaved changes. Returns immediately with true if there is nothing to protect.
    /// </summary>
    /// <returns>True if the caller may continue (nothing to protect, saved or discarded). False if the user cancelled or saving failed.</returns>
    public async Task<bool> ConfirmDiscardChangesAsync()
    {
        if (!IsDirty || !ConfirmDiscardChanges || DialogService == null)
            return true;

        switch (await AskSaveChangesAsync(DialogService, s => TryLocalize(s)))
        {
            case null:
                return false;
            case true:
                return await SaveAsync();
            default:
                await SetDirtyAsync(false);
                return true;
        }
    }

    internal void EditorDocumentChanged() => InvokeAsync(StateHasChanged);

    private string HeaderFileName => _currentFileDisplay?.Instance is IMudExFileEditor { FileName.Length: > 0 } editor ? editor.FileName : FileName;

    internal static async Task<bool?> AskSaveChangesAsync(IDialogService dialogService, Func<string, string> localize)
    {
        if (dialogService == null)
            return false;

        var buttons = new[]
        {
            new MudExDialogResultAction { Label = localize("Cancel"), Variant = Variant.Text, Result = DialogResult.Cancel() },
            new MudExDialogResultAction { Label = localize("Discard"), Variant = Variant.Text, Color = Color.Error, Result = DialogResult.Ok("discard") },
            new MudExDialogResultAction { Label = localize("Save"), Variant = Variant.Filled, Color = Color.Primary, Result = DialogResult.Ok("save") }
        };
        var parameters = new DialogParameters
        {
            { nameof(MudExMessageDialog.Message), localize("The file has unsaved changes. Do you want to save them?") },
            { nameof(MudExMessageDialog.Icon), Icons.Material.Filled.Warning },
            { nameof(MudExMessageDialog.Buttons), buttons }
        };
        var dialog = await dialogService.ShowExAsync<MudExMessageDialog>(localize("Unsaved changes"), parameters, DialogServiceExt.DefaultOptions());
        var result = await dialog.Result;
        if (result == null || result.Canceled)
            return null;
        return result.Data as string == "save";
    }

    /// <summary>
    /// Called by the browser when the save shortcut is pressed.
    /// </summary>
    /// <returns>A task that completes when saving finished.</returns>
    [JSInvokable]
    public Task SaveFromShortcut() => SaveAsync();

    private async Task CloseGuardedAsync()
    {
        if (await ConfirmDiscardChangesAsync())
            await OnCloseClick.InvokeAsync();
    }

    private async Task RenderWithGuardedAsync(IMudExFileDisplay fileComponent)
    {
        if (await ConfirmDiscardChangesAsync())
            await RenderWith(fileComponent);
    }

    /// <summary>
    /// Switches between viewing and editing. Switching to edit mode picks an editor if the active renderer is none.
    /// </summary>
    /// <param name="editMode">True to edit, false to view</param>
    public async Task SetEditModeAsync(bool editMode)
    {
        if (editMode && !CanEdit)
            return;
        if (editMode == EditMode)
            return;

        EditMode = editMode;
        if (editMode && (_componentForFile?.ControlType == null || !IsEditorType(_componentForFile.ControlType)))
            await RenderWith(FindEditor());
        else
            RebuildActiveComponent();

        await EditModeChanged.InvokeAsync(editMode);
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// Saves the file through the active editor
    /// </summary>
    /// <param name="saveAs">If true the user is asked for a new target</param>
    /// <returns>True if the content was saved. False if it was not saved or the active renderer is not an editor.</returns>
    public async Task<bool> SaveAsync(bool saveAs = false)
        => _currentFileDisplay is { Instance: IMudExFileEditor editor } && await editor.SaveAsync(saveAs);

    [UnconditionalSuppressMessage("Trimming", "IL2072",
        Justification = "IMudExFileDisplay implementations are Blazor components resolved from DI; their public members are kept by the Razor compiler + DI roots.")]
    private ComponentForFileInfo GetComponentForFile(IMudExFileDisplay fileComponent)
    {
        var type = fileComponent?.GetType();
        if (type == null)
            return null;
        var parameters = ComponentRenderHelper.GetCompatibleParameters(this, type);

        parameters.Add(nameof(IMudExFileDisplay.FileDisplayInfos), this);

        if (ParametersForSubControls != null)
        {
            foreach (var param in ParametersForSubControls.Where(k => ComponentRenderHelper.IsValidParameter(type, k.Key, k.Value)))
            {
                parameters[param.Key] = param.Value;
            }
        }

        if (fileComponent is IMudExFileEditor)
        {
            parameters[nameof(IMudExFileEditor.ReadOnly)] = !EditMode;
            parameters[nameof(IsDirtyChanged)] = EventCallback.Factory.Create<bool>(this, OnEditorDirtyChangedAsync);
        }


        return new ComponentForFileInfo
        {
            ControlType = type,
            ShouldAddDiv = fileComponent.WrapInMudExFileDisplayDiv,
            Parameters = parameters,
        };
    }

    /// <summary>
    /// Returns the tag and attributes for the file. A file that could run script in this application is returned as a
    /// sandboxed iframe.
    /// </summary>
    public static (string tag, Dictionary<string, object> attributes) GetFileRenderInfos(
        string id,
        string url, 
        string fileName, string contentType, bool viewDependsOnContentType = true, 
        bool imageAsBackgroundImage = false, bool fallBackInIframe = false, bool sandBoxIframes = true, string onErrorMethod = "")
        => GetFileRenderInfos(id, url, fileName, contentType, viewDependsOnContentType, imageAsBackgroundImage,
            fallBackInIframe, sandBoxIframes, onErrorMethod, allowActiveContent: false);

    /// <summary>
    /// Returns the tag and attributes for the file. A file that could run script in this application is returned as a
    /// sandboxed iframe, unless <paramref name="allowActiveContent"/> is set.
    /// </summary>
    public static (string tag, Dictionary<string, object> attributes) GetFileRenderInfos(
        string id,
        string url,
        string fileName, string contentType, bool viewDependsOnContentType,
        bool imageAsBackgroundImage, bool fallBackInIframe, bool sandBoxIframes, string onErrorMethod, bool allowActiveContent)
    {
        string mediaType = null;
        if (contentType != null)
        {
            // the tag follows the main type as written, also for "image" or "image/*"; it is only compared, never handed on
            var idx = contentType.IndexOf('/');
            mediaType = idx >= 0 ? contentType[..idx].ToLowerInvariant() : contentType.ToLowerInvariant();
        }
        contentType = SafeContentType.TryNormalize(contentType);
        if (viewDependsOnContentType && !string.IsNullOrEmpty(mediaType))
        {
            switch (mediaType)
            {
                case "image":
                    return !imageAsBackgroundImage
                        ? ("img", new()
                        {
                            {"data-id", id},
                            {"src", url},
                            {"loading", "lazy"},
                            {"alt", fileName},
                            {"data-mimetype", contentType}
                        })
                        : ("div", new()
                        {
                            {"data-id", id},
                            {"style", $"background-image:url('{url}')"},
                            {"class", "mud-ex-file-display-img-box"},
                            {"src", url},
                            {"loading", "lazy"},
                            {"alt", fileName},
                            {"data-mimetype", contentType}
                        });
                case "video":
                    return ("video", new()
                    {
                        {"data-id", id},
                        {"preload", "metadata"},
                        {"loading", "lazy"},
                        {"controls", true},
                        {"src", url},
                        {"type", contentType}
                    });
                case "audio":
                    return ("audio", new()
                    {
                        {"data-id", id},
                        {"preload", "metadata"},
                        {"loading", "lazy"},
                        {"controls", true},
                        {"src", url},
                        {"type", contentType}
                    });
            }
        }

        if (!allowActiveContent && !CanShowAsDocument(contentType, fileName))
        {
            return ("iframe", WithOnError(new()
            {
                {"data-id", id},
                {"src", url},
                {"loading", "lazy"},
                {"sandbox", string.Empty} // no script, and an origin of its own
            }, onErrorMethod));
        }

        if (!fallBackInIframe) // if binary
        {
            return ("object", WithOnError(new()
            {
                {"data-id", id},
                {"data", url},
                {"loading", "lazy"},
                {"type", contentType}
            }, onErrorMethod));
        }

        return ("iframe", WithOnError(new()
        {
            {"data-id", id},
            {"src", url},
            {"loading", "lazy"},
            {"sandbox", sandBoxIframes}
        }, onErrorMethod));
    }

    private (string tag, Dictionary<string, object> attributes) GetRenderInfos()
    {
        return GetFileRenderInfos(_id, Url, FileName, ContentType, ViewDependsOnContentType, ImageAsBackgroundImage, FallBackInIframe, SandBoxIframes, string.Empty, AllowActiveContent);
    }

    // the native element would show a file that could run script, and the developer did not ask for it
    private bool NativeBlocked => _componentForFile?.ControlType == null && !_resolvingViewer && !ForceNativeRender && !FallBackInIframe
                                  && !MayShowAsDocument && !string.IsNullOrEmpty(Url) && renderInfos?.tag is "object" or "iframe";

    private static Dictionary<string, object> WithOnError(Dictionary<string, object> attributes, string onErrorMethod)
    {
        if (!string.IsNullOrEmpty(onErrorMethod))
            attributes["onerror"] = onErrorMethod;
        return attributes;
    }

    private void UpdateChangedFields(MudExFileDisplayContentErrorResult result)
    {
        bool urlChanged = false;
        if (result.ContentStream != null && result.ContentStream != ContentStream)
            ContentStream = result.ContentStream;
        if (result.FallBackInIframe != null && result.FallBackInIframe.Value != FallBackInIframe)
            FallBackInIframe = result.FallBackInIframe.Value;
        if (result.SandBoxIframes != null && result.SandBoxIframes.Value != SandBoxIframes)
            SandBoxIframes = result.SandBoxIframes.Value;
        if (!string.IsNullOrWhiteSpace(result.Message) && result.Message != CustomContentErrorMessage)
            CustomContentErrorMessage = result.Message;
        if (!string.IsNullOrWhiteSpace(result.ContentType) && result.ContentType != ContentType)
            ContentType = result.ContentType;
        if (!string.IsNullOrWhiteSpace(result.Url) && result.Url != Url)
        {
            urlChanged = true;
            Url = result.Url;
        }

        renderInfos = GetRenderInfos();
        if (renderInfos.Value.tag == "object" && JsRuntime != null && urlChanged)
            JsRuntime.InvokeVoidAsync("eval", $"document.querySelector('object[data-id=\"{_id}\"]').data += ' ';");
    }

    /// <summary>
    /// Downloads the file using the browser download functionality.
    /// </summary>
    public async Task DownloadFileAsync()
    {
        await EnsureUrlAsync(true);

        await JsRuntime.InvokeVoidAsync("MudBlazorExtensions.downloadFile", new
        {
            Url,
            FileName = $"{FileName}",
            MimeType = SafeContentType.Normalize(ContentType)
        });
    }

    /// <summary>
    /// Opens a save file dialog using the File System Access API (showSaveFilePicker) and saves the file to the selected location.
    /// Falls back to a regular download if the API is not supported by the browser.
    /// </summary>
    public async Task SaveFileAsAsync()
    {
        await EnsureUrlAsync(true);

        await JsRuntime.InvokeAsync<bool>("MudBlazorExtensions.saveFileAs", new
        {
            Url,
            FileName = $"{FileName}",
            MimeType = SafeContentType.Normalize(ContentType)
        });
    }

    private async Task EnsureUrlAsync(bool force = false)
    {
        if ((_componentForFile?.ControlType == null || force) && string.IsNullOrWhiteSpace(Url) && ContentStream != null)
        {
            var (type, useBlob) = UrlTypeFor(ContentType, FileName, StreamUrlHandling == StreamUrlHandling.BlobUrl, AllowActiveContent, ForceNativeRender || FallBackInIframe);
            Url = _createdUrl = await FileService.ReadDataUrlForStreamAsync(ContentStream, type, useBlob, _componentCts?.Token ?? CancellationToken.None);
        }
    }

    private async Task<string> GetUrlAsync()
    {
        await EnsureUrlAsync(true);
        return Url;
    }

    private IEnumerable<MudExFileAction> VisibleFileActions()
        => (FileActions ?? []).Concat(GetServices<MudExFileAction>() ?? []).Where(a => a.IsVisibleFor(this));

    private async Task RunFileActionAsync(MudExFileAction action)
    {
        try
        {
            await EnsureUrlAsync(true);
            await action.OnClick(this);
        }
        catch (Exception e)
        {
            ShowError(e.Message);
        }
    }

    private async Task CopyUrl(MouseEventArgs arg) => await JsApiService.CopyToClipboardAsync(await GetUrlAsync());
    //private async Task OpenInNewTab(MouseEventArgs arg) => await JsApiService.OpenInNewTabAsync(await GetUrlAsync());
    // noreferrer is important that's because otherwise the new window is opened in the same process with the opener window.
    private async Task OpenInNewTab(MouseEventArgs arg) => await OpenFileInNewTabAsync();

    private void CloseContentError()
    {
        JsRuntime.InvokeVoidAsync("eval",
            "document.getElementById('content-type-display-error').classList.remove('visible')");
    }

    private async Task RenderWith(IMudExFileDisplay fileComponent)
    {
        CloseContentError();
        if (_componentForFile?.ControlType != fileComponent?.GetType())
            await SetDirtyAsync(false);
        if (EditMode && fileComponent is not IMudExFileEditor)
        {
            EditMode = false;
            await EditModeChanged.InvokeAsync(false);
        }
        _componentForFile = GetComponentForFile(fileComponent);
        if (fileComponent == null)
        {
            EnsureUrlAsync().ContinueWith(_ => UpdateRenderInfos());
        }
        else
        {
            UpdateRenderInfos();
        }
    }

    /// <summary>
    /// Returns the file infos as dictionary with keys like File, ContentType, Url, Size and more
    /// </summary>
    /// <param name="withEmptyValues"></param>
    /// <returns></returns>
    public async Task<IDictionary<string, object>> GetFileFinfosAsync(bool withEmptyValues)
    {
        Stream effectiveStream = ContentStream;
        string size = null;

        if (ContentStream != null)
        {
            try
            {
                if (ContentStream.Length > 0)
                {
                    size = Nextended.Blazor.Extensions.BrowserFileExtensions.GetReadableFileSize(ContentStream.Length);
                }
            }
            catch (NotSupportedException)
            {
                effectiveStream = await ContentStream.CopyStreamAsync();
                size = Nextended.Blazor.Extensions.BrowserFileExtensions.GetReadableFileSize(effectiveStream.Length);
            }
        }
        var dict = new Dictionary<string, object>()
        {
            { "File", FileName },
            { "ContentType", ContentType },
            { "Url", effectiveStream is { Length: > 0 } ? null : Url },
            { "Size", size }
        };

        var meta = await GetActiveDisplayMetaInformationAsync();
        if (meta != null)
            dict.MergeWith(meta);

        if (withEmptyValues)
        {
            foreach (var o in dict.Where(o => o.Value == null))
                dict[o.Key] = string.Empty;
        }
        else
        {
            dict = dict.Where(o => o.Value != null).ToDictionary(o => o.Key, o => o.Value);
        }

        return dict;
    }

    /// <summary>
    /// Gathers the extra meta information the currently active <see cref="IMudExFileDisplay"/> contributes,
    /// via <see cref="IMudExFileDisplay.FileMetaInformationAsync"/>. Shared by <see cref="GetFileFinfosAsync"/>
    /// (used by the info dialog) and by the inline <see cref="MudExFileMetaView"/> rendering.
    /// </summary>
    /// <remarks>
    /// Public because a consumer that renders its own <see cref="MudExFileMetaView"/> beside this component -
    /// <see cref="MudExFileManager"/> does - needs the viewer's contribution without the intrinsic file
    /// properties <see cref="GetFileFinfosAsync"/> adds, which it already has.
    /// </remarks>
    public async Task<IDictionary<string, object>> GetActiveDisplayMetaInformationAsync()
    {
        if (_currentFileDisplay is not { Instance: IMudExFileDisplay fileDisplay })
            return null;
        try
        {
            return await fileDisplay.FileMetaInformationAsync(this);
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            return null;
        }
    }

    /// <summary>
    /// Gathers the data for the inline <see cref="MudExFileMetaView"/> shown when <see cref="ShowFileMeta"/>
    /// is true: the raw file size plus the same extra meta information the info dialog shows.
    /// </summary>
    private async Task RefreshFileMetaViewDataAsync()
    {
        long? size = null;
        if (ContentStream != null)
        {
            try
            {
                if (ContentStream.Length > 0)
                    size = ContentStream.Length;
            }
            catch (NotSupportedException)
            {
                size = (await ContentStream.CopyStreamAsync()).Length;
            }
        }

        _fileMetaSize = size;
        _fileMetaInformation = await GetActiveDisplayMetaInformationAsync();
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // without a native element the browser raises no content error, so ask HandleContentErrorFunc here
        if (NativeBlocked && HandleContentErrorFunc != null && _blockedUrl != Url)
        {
            _blockedUrl = Url;
            await HandleContentError();
        }

        if (!ShowFileMeta && !FileMetaInformationChanged.HasDelegate)
            return;

        // The size is read from the source and can cost a stream copy, so it is only re-read when the source
        // itself changed.
        var key = (Url, ContentStream, _currentFileDisplay?.Instance);
        if (!Equals(_fileMetaSourceKey, key))
        {
            _fileMetaSourceKey = key;
            _metaProbes = 0;
            await RefreshFileMetaViewDataAsync();
            await ReportFileMetaInformationAsync();
            StateHasChanged();
            return;
        }

        // The viewer's own contribution only exists once it has parsed the file - a csv counts its columns, an
        // mp3 reads its tags. Asking again and comparing is what makes those values appear at all.
        var meta = await GetActiveDisplayMetaInformationAsync();
        if (!SameMetaInformation(_fileMetaInformation, meta))
        {
            _fileMetaInformation = meta;
            await ReportFileMetaInformationAsync();
            StateHasChanged();
            return;
        }

        // Still nothing, and a viewer is supposed to be there. Its reference is only assigned after it has
        // rendered, and its own renders do not bring us back here - so without asking again the first, empty
        // answer would stay the last one, and the metadata would only appear once something else triggers a
        // render (pressing info, for instance). Bounded, so a viewer that never reports anything stops it.
        if (meta is not { Count: > 0 } && _componentForFile?.ControlType != null && _metaProbes++ < MetaProbeLimit)
            StateHasChanged();
    }

    // How often to come back for a viewer's metadata before accepting that it has none.
    private const int MetaProbeLimit = 5;

    /// <summary>
    /// Re-reads the active viewer's metadata and publishes it when it changed.
    /// </summary>
    /// <remarks>
    /// A viewer calls this - through <c>FileDisplayInfos.NotifyMetaChangedAsync()</c> - once it has parsed the
    /// file, because that is the only moment it knows its row count, bitrate or page count. Without it the
    /// value would only surface when something else happens to trigger a render here.
    /// </remarks>
    public async Task RefreshMetaInformationAsync()
    {
        if (!ShowFileMeta && !FileMetaInformationChanged.HasDelegate)
            return;

        var meta = await GetActiveDisplayMetaInformationAsync();
        if (SameMetaInformation(_fileMetaInformation, meta))
            return;

        _fileMetaInformation = meta;
        await ReportFileMetaInformationAsync();
        await InvokeAsync(StateHasChanged);
    }

    private async Task ReportFileMetaInformationAsync()
    {
        if (FileMetaInformationChanged.HasDelegate)
            await FileMetaInformationChanged.InvokeAsync(await GetFileFinfosAsync(false));
    }

    private static bool SameMetaInformation(IDictionary<string, object> left, IDictionary<string, object> right)
    {
        if (ReferenceEquals(left, right))
            return true;
        if (left == null || right == null || left.Count != right.Count)
            return false;

        return left.All(entry => right.TryGetValue(entry.Key, out var value) && Equals(entry.Value, value));
    }

    /// <summary>
    /// Shows the info dialog with file information
    /// </summary>
    /// <returns></returns>
    public Task ShowInfoFileInfoAsync() => ShowInfoFileInfoAsync(false);

    /// <summary>
    /// Shows the info dialog with file information
    /// </summary>
    /// <param name="showEmptyValues"></param>
    /// <returns></returns>
    public async Task ShowInfoFileInfoAsync(bool showEmptyValues)
    {
        var dict = await GetFileFinfosAsync(showEmptyValues);

        var infoObject = FileInfo ?? ReflectionHelper.CreateTypeAndDeserialize(dict);
        
        var options = DialogServiceExt.DefaultOptions();
        options.CloseButton = true;
        options.Resizeable = true;
        options.DragMode = MudDialogDragMode.Simple;
        if (_lastInfoDialogLocation.HasValue)
        {
            options.CustomPosition = _lastInfoDialogLocation.Value.Position;
            options.CustomSize = _lastInfoDialogLocation.Value.Dimension;
            options.MaxWidth = MaxWidth.ExtraExtraLarge;
            options.MaxHeight = MaxHeight.ExtraExtraLarge;
        }

        Get<IDialogEventService>()
            .Subscribe<DialogDragEndEvent>(HandleDragged)
            .Subscribe<DialogResizedEvent>(HandleResized);

        await Get<IDialogService>().ShowObjectAsync(infoObject, TryLocalize("Info"), Icons.Material.Filled.Info, options, meta =>
        {
            meta.AllProperties.WrapInMudItem(i => i.xs = 6);
            meta.Property("Url").WrapInMudItem(i => i.xs = 12);
        });

        Get<IDialogEventService>()
            .Unsubscribe<DialogDragEndEvent>(HandleDragged)
            .Unsubscribe<DialogResizedEvent>(HandleResized);
    }


    private Task HandleDragged(DialogDragEndEvent arg)
    {
        return Store(arg.Rect);
    }

    private Task HandleResized(DialogResizedEvent arg)
    {
        return Store(arg.Rect);
    }

    private Task Store(BoundingClientRect argRect)
    { 
        if (argRect is { Left: > 0, Top: > 0, Width: > 0, Height: > 0 })
        {
            _lastInfoDialogLocation = (argRect.ToDimension(CssUnit.Percentage), argRect.ToPosition(CssUnit.Percentage));
        }
        return Task.CompletedTask;
    }
     

    /// <inheritdoc />
    public override async ValueTask DisposeAsync()
    {
        try { _componentCts?.Cancel(); }
        catch { /* token may already be disposed */ }
        _componentCts?.Dispose();
        _componentCts = null;

        await base.DisposeAsync();
        Url = null;
        if (_componentForFile != null)
            _componentForFile.ControlType = null;
        await FileService.DisposeAsync();
    }

    /// <summary>
    /// Shows an error message
    /// </summary>
    public void ShowError(string message, [CallerMemberName] string callerName = "")
    {
        if (ErrorMessage != message)
        {
            _errorClosed = false;
            ErrorMessage = $"{message}";
            StateHasChanged();
        }
    }

    private string ViewerContentStyleStr()
    {
        return MudExStyleBuilder.Default.WithBorderStyle(Border).Style;
    }
}