using Microsoft.AspNetCore.Components;
using MudBlazor.Extensions.Core;
using MudBlazor.Extensions.Services;
using Nextended.Core;
using Nextended.Core.Extensions;

using MudBlazor.Extensions.Helper.Internal;

namespace MudBlazor.Extensions.Components;

/// <summary>
/// Simple component to display markdown files with MudExFileDisplay
/// </summary>
public partial class MudExFileDisplayFont: IMudExFileDisplay
{
    private readonly int _minFontSize = 8;
    private readonly int _maxFontSize = 28;
    private readonly string[] _classes = { "bold", "italic", "underline" };
    private List<string> _combinations;

    // the data url lands in a <style> of the page, so its type is one of these and never text of the file
    private static readonly Dictionary<string, string> FontTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".ttf"] = "font/ttf", [".otf"] = "font/otf", [".woff"] = "font/woff", [".woff2"] = "font/woff2",
        [".ttc"] = "font/collection", [".eot"] = "application/vnd.ms-fontobject"
    };

    [Inject] private MudExFileService FileService { get; set; }

    /// <summary>
    /// Sample text to display the font
    /// </summary>
    [Parameter] public string SampleText { get; set; } = "The quick brown fox jumps over the lazy dog 0123456789";

    /// <summary>
    /// Header color
    /// </summary>
    [Parameter] public MudExColor HeaderColor { get; set; } = MudExColor.Primary;
    
    /// <summary>
    /// Divider color
    /// </summary>

    [Parameter] public MudExColor DividerColor { get; set; } = MudExColor.Primary;
    
    /// <summary>
    /// Url to the font file
    /// </summary>
    [Parameter] public string Url { get; set; }

    /// <summary>
    /// The name of the component
    /// </summary>
    public string Name => nameof(MudExFileDisplayFont);

    /// <summary>
    /// The Current markdown string provided from file
    /// </summary>
    public string Value { get; private set; }

  
    /// <summary>
    /// The file display infos
    /// </summary>
    [Parameter] public IMudExFileDisplayInfos FileDisplayInfos { get; set; }

    /// <summary>
    /// Reference to the parent MudExFileDisplay if the component is used inside a MudExFileDisplay
    /// </summary>
    [CascadingParameter] public MudExFileDisplay MudExFileDisplay { get; set; }

    /// <summary>
    /// Returns true if it's a font file and we can handle it
    /// </summary>
    public Task<bool> CanHandleFileAsync(IMudExFileDisplayInfos fileDisplayInfos, IMudExFileService fileService) => Task.FromResult(MimeType.Matches(fileDisplayInfos.ContentType, "application/font-*", "font/*", "application/vnd.ms-fontobject"));

    /// <inheritdoc />
    public override async Task SetParametersAsync(ParameterView parameters)
    {
        var updateRequired = (parameters.TryGetValue<IMudExFileDisplayInfos>(nameof(FileDisplayInfos), out var fileDisplayInfos) && FileDisplayInfos != fileDisplayInfos);
        await base.SetParametersAsync(parameters);
        if (updateRequired || Value == null)
        {
            try
            {
                Url = CssSafe(fileDisplayInfos?.Url);
                if (fileDisplayInfos != null && string.IsNullOrEmpty(Url) && fileDisplayInfos.ContentStream != null && FontType(fileDisplayInfos) is { } type)
                {
                    Url = await FileService.CreateDataUrlAsync(fileDisplayInfos.ContentStream.ToByteArray(), type, false);
                }
            }
            catch (Exception e)
            {
                MudExFileDisplay?.ShowError(e.Message);
                Value = string.Empty;
            }
            StateHasChanged();
        }
    }

    private static string FontType(IMudExFileDisplayInfos infos)
        => FontTypes.GetValueOrDefault(Path.GetExtension(infos.FileName ?? string.Empty))
           ?? FontTypes.Values.FirstOrDefault(type => type == SafeContentType.TryNormalize(infos.ContentType));

    // the url stands between quotes inside url(...): nothing in it may end or escape that string or the style element.
    // Line breaks (form feed included) and other control characters are dropped, as a browser does in a url.
    private static string CssSafe(string url)
        => url == null ? null : new string(url.Where(c => !char.IsControl(c)).ToArray())
            .Replace("\\", "%5C").Replace("'", "%27").Replace("\"", "%22").Replace("<", "%3C");

    public Task<IDictionary<string, object>> FileMetaInformationAsync(IMudExFileDisplayInfos fileDisplayInfos) => Task.FromResult<IDictionary<string, object>>(null);
}