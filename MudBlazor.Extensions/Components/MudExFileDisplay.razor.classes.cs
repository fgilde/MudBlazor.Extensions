using MudBlazor.Extensions.Core;
using Nextended.Core;

namespace MudBlazor.Extensions.Components;

/// <summary>
/// Plugin information for a content type plugin
/// </summary>
public class BrowserContentTypePlugin
{
    /// <summary>
    /// Names of browsers
    /// </summary>
    public static class BrowserNames
    {
        /// <summary>
        /// Chrome
        /// </summary>
        public const string Chrome = nameof(Chrome);

        /// <summary>
        /// Opera
        /// </summary>
        public const string Opera = nameof(Opera);

        /// <summary>
        /// Edge
        /// </summary>
        public const string Edge = nameof(Edge);

        /// <summary>
        /// Safari
        /// </summary>
        public const string Safari = nameof(Safari);

        /// <summary>
        /// Firefox
        /// </summary>
        public const string Firefox = nameof(Firefox);
    }

    /// <summary>
    /// Name of content type plugin
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// By plugin supported browsers
    /// </summary>
    public string[] SupportedBrowsers { get; set; }

    /// <summary>
    /// Supported content types
    /// </summary>
    public string[] SupportedContentTypes { get; set; }

    /// <summary>
    /// Url to get the plugin
    /// </summary>
    public string Url { get; set; }

    /// <summary>
    /// Tries to find a plugin for given browser and content type
    /// </summary>
    public static BrowserContentTypePlugin Find(string browser, string contentType)
        => Available.FirstOrDefault(p => p.SupportedBrowsers.Contains(browser, StringComparer.InvariantCultureIgnoreCase) && MimeType.Matches(contentType, p.SupportedContentTypes));

    /// <summary>
    /// Known available plugins
    /// </summary>
    public static BrowserContentTypePlugin[] Available = {
        new()
        {
            Name = "Office Editor",
            SupportedBrowsers = new [] {BrowserNames.Chrome, BrowserNames.Edge, BrowserNames.Opera},
            SupportedContentTypes = new [] {
                "application/msword",
                "application/vnd.ms-excel",
                "application/vnd.ms-powerpoint*",
                "application/vnd.openxmlformats-officedocument.*"
            },
            Url = "https://chrome.google.com/webstore/detail/office-editing-for-docs-s/gbkeegbaiigmenfmjfclcdgdpimamgkj"
        }
    };
}

/// <summary>
/// Interface to register an own file display component
/// </summary>
public interface IMudExFileDisplay
{
    /// <summary>
    /// Name of component
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// If this is true the component will wrap the display inside a div
    /// </summary>
    public bool WrapInMudExFileDisplayDiv => true;

    /// <summary>
    /// FileDisplayInfos for file. Will be dynamically set
    /// Important. The property for FileDisplayInfos from interface IMudExFileDisplayInfos needs to have the [Parameter] attribute
    /// </summary>
    public IMudExFileDisplayInfos FileDisplayInfos { get; set; }

    /// <summary>
    /// Should return true if this component can handle a file with the given information
    /// </summary>
    Task<bool> CanHandleFileAsync(IMudExFileDisplayInfos fileDisplayInfos, IMudExFileService fileService);

    
    /// <summary>
    /// Determines if the control is active by default upon initialization. 
    /// If true, the control will be used initially; otherwise, it can be selected afterwards.
    /// </summary>
    bool StartsActive => true;

    /// <summary>
    /// Decides which control wins when several can handle the same file, highest first.
    /// </summary>
    /// <remarks>
    /// A specialised viewer says what it is worth here. An electronic invoice is xml, and a plain code view
    /// can show it too - but the one that understands the document belongs in front of the one that only
    /// colours its tags.
    /// </remarks>
    int RenderPriority => 0;

    /// <summary>
    /// This method will be called to get extra meta infos to display in the info dialog
    /// </summary>
    /// <param name="fileDisplayInfos"></param>
    /// <returns></returns>
    Task<IDictionary<string, object>> FileMetaInformationAsync(IMudExFileDisplayInfos fileDisplayInfos);
}

/// <summary>
/// Interface containing infos for a file
/// </summary>
public interface IMudExFileDisplayInfos
{
    /// <summary>
    /// Filename
    /// </summary>
    public string FileName { get; }

    /// <summary>
    /// Url. (Can also be a data uri)
    /// </summary>
    public string Url { get; }

    /// <summary>
    /// Content type of file
    /// </summary>
    public string ContentType { get; }

    /// <summary>
    /// Stream of file if its already loaded or dynamically created on client
    /// Note: This stream should not be closed or disposed.
    /// </summary>
    public Stream ContentStream { get; }
}

/// <summary>
/// Represents a result of a file display error in the MudEx framework.
/// This class provides several static methods to create different types of error results.
/// Implements the <see cref="IMudExFileDisplayInfos"/> interface.
/// </summary>
public sealed class MudExFileDisplayContentErrorResult : IMudExFileDisplayInfos
{
    /// <summary>
    /// Returns a new instance of MudExFileDisplayContentErrorResult with IsHandled set to false.
    /// </summary>
    public static MudExFileDisplayContentErrorResult Unhandled => new() { IsHandled = false };

    /// <summary>
    /// Returns a new instance of MudExFileDisplayContentErrorResult with IsHandled set to true.
    /// </summary>
    public static MudExFileDisplayContentErrorResult Handled => new() { IsHandled = true };

    /// <summary>
    /// Returns a new instance of MudExFileDisplayContentErrorResult with a specified message.
    /// </summary>
    /// <param name="message">The error message.</param>
    public static MudExFileDisplayContentErrorResult DisplayMessage(string message) => new MudExFileDisplayContentErrorResult().WithMessage(message);

    /// <summary>
    /// Returns a new instance of MudExFileDisplayContentErrorResult with a redirection to a specific URL and content type.
    /// </summary>
    /// <param name="url">The redirection URL.</param>
    /// <param name="contentType">The content type of the redirection.</param>
    public static MudExFileDisplayContentErrorResult RedirectTo(string url, string contentType = "") => new() { IsHandled = true, ContentType = contentType, Url = url };

    /// <summary>
    /// Returns a new instance of MudExFileDisplayContentErrorResult with a redirection to a stream and content type.
    /// </summary>
    /// <param name="stream">The stream to redirect to.</param>
    /// <param name="contentType">The content type of the stream.</param>
    public static MudExFileDisplayContentErrorResult RedirectTo(Stream stream, string contentType = "") => new() { IsHandled = true, ContentType = contentType, ContentStream = stream };

    /// <summary>
    /// Sets the Message property and returns the current MudExFileDisplayContentErrorResult instance.
    /// </summary>
    /// <param name="message">The error message.</param>
    public MudExFileDisplayContentErrorResult WithMessage(string message)
    {
        IsHandled = false;
        Message = message;
        return this;
    }

    /// <summary>
    /// Gets or sets a value indicating whether the error is handled.
    /// </summary>
    public bool IsHandled { get; set; }

    /// <summary>
    /// Gets or sets the name of the file.
    /// </summary>
    public string FileName { get; set; }

    /// <summary>
    /// Gets or sets the redirection URL.
    /// </summary>
    public string Url { get; set; }

    /// <summary>
    /// Gets or sets the content type.
    /// </summary>
    public string ContentType { get; set; }

    /// <summary>
    /// Gets or sets the error message.
    /// </summary>
    public string Message { get; set; }

    /// <summary>
    /// Gets or sets the content stream for redirection.
    /// Note: This stream should not be closed or disposed.
    /// </summary>
    public Stream ContentStream { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to fall back in iframe.
    /// </summary>
    public bool? FallBackInIframe { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to sandbox iframes.
    /// </summary>
    public bool? SandBoxIframes { get; set; }
}

/// <summary>
/// An extra entry in the menu of <see cref="MudExFileDisplay"/>, e.g. "Open in another app" for some content types.
/// Pass actions to <see cref="MudExFileDisplay.FileActions"/> for one display, or register them in DI
/// (<c>services.AddScoped(sp => new MudExFileAction { ... })</c>) to show them in every file display of the app.
/// </summary>
public class MudExFileAction
{
    /// <summary>
    /// Text of the menu entry
    /// </summary>
    public string Label { get; set; }

    /// <summary>
    /// Icon of the menu entry
    /// </summary>
    public string Icon { get; set; }

    /// <summary>
    /// Decides whether the action is shown for a file. Null shows it for every file.
    /// </summary>
    public Func<IMudExFileDisplayInfos, bool> Condition { get; set; }

    /// <summary>
    /// Called when the entry is clicked. <see cref="IMudExFileDisplayInfos.Url"/> is set, also for files shown from a stream.
    /// </summary>
    public Func<IMudExFileDisplayInfos, Task> OnClick { get; set; }

    /// <summary>
    /// A <see cref="Condition"/> that matches content types, wildcards allowed (e.g. "application/pdf", "image/*")
    /// </summary>
    public static Func<IMudExFileDisplayInfos, bool> ForContentTypes(params string[] contentTypes)
        => file => !string.IsNullOrEmpty(file?.ContentType) && MimeType.Matches(file.ContentType, contentTypes);

    internal bool IsVisibleFor(IMudExFileDisplayInfos file) => OnClick != null && (Condition == null || Condition(file));
}

/// <summary>
/// Determines how to handle the stream url creation
/// </summary>
public enum StreamUrlHandling
{
    /// <summary>
    /// Use simple base64 encoded data url for the stream. Can be used for small files, for large files we recommend use BlobUrl
    /// </summary>
    DataUrl,
    
    /// <summary>
    /// Automatically use blob url for the stream. The blob url will be revoked after the file is closed
    /// </summary>
    BlobUrl
}