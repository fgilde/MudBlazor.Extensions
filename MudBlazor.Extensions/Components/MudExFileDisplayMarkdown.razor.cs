using Markdig;
using Microsoft.AspNetCore.Components;
using MudBlazor.Extensions.Core;
using MudBlazor.Extensions.Services;

namespace MudBlazor.Extensions.Components;

/// <summary>
/// Simple component to display markdown files with MudExFileDisplay
/// </summary>
public partial class MudExFileDisplayMarkdown: IMudExFileDisplay
{
    private RenderFragment Inherited() => builder => base.BuildRenderTree(builder);
    
    [Inject] private MudExFileService FileService { get; set; }
    
    /// <summary>
    /// Renders raw HTML and every link address of the file as written. Only set this for files you trust, because their
    /// content can then run script in the page of whoever opens them.
    /// Inside a MudExFileDisplay set it with <see cref="MudExFileDisplay.ParametersForSubControls"/>.
    /// </summary>
    [Parameter]
    public bool AllowHtml { get; set; }

    /// <summary>
    /// The pipeline for markdown written by others: the extensions MudMarkdown uses by default, without raw HTML
    /// </summary>
    internal static readonly MarkdownPipeline UntrustedPipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().DisableHtml().Build();

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // MudMarkdown's fallback pipeline; a MarkdownPipeline parameter set by the developer still wins
        Pipeline = AllowHtml ? null : UntrustedPipeline;
        UntrustedContent = !AllowHtml;
        base.OnParametersSet();
    }

    /// <summary>
    /// The name of the component
    /// </summary>
    public string Name => nameof(MudExFileDisplayMarkdown);


    /// <summary>
    /// The file display infos
    /// </summary>
    [Parameter]
    public IMudExFileDisplayInfos FileDisplayInfos { get; set; }

    /// <summary>
    /// Reference to the parent MudExFileDisplay if the component is used inside a MudExFileDisplay
    /// </summary>
    [CascadingParameter] public MudExFileDisplay MudExFileDisplay { get; set; }

    /// <summary>
    /// Returns true if its a markdown file and we can handle it
    /// </summary>
    public virtual Task<bool> CanHandleFileAsync(IMudExFileDisplayInfos fileDisplayInfos, IMudExFileService fileService) 
        => Task.FromResult(fileDisplayInfos?.FileName?.EndsWith(".md") == true || fileDisplayInfos?.FileName?.EndsWith(".markdown") == true || fileDisplayInfos?.ContentType == "text/markdown" || fileDisplayInfos?.ContentType == "text/x-markdown");

    /// <inheritdoc />
    public override async Task SetParametersAsync(ParameterView parameters)
    {
        var updateRequired = (parameters.TryGetValue<IMudExFileDisplayInfos>(nameof(FileDisplayInfos), out var fileDisplayInfos) && FileDisplayInfos != fileDisplayInfos);
        await base.SetParametersAsync(parameters);
        if (updateRequired || Value == null)
        {
            try
            {
                Value = await FileService.ReadAsStringFromFileDisplayInfosAsync(FileDisplayInfos);
            }
            catch (Exception e)
            {                
                MudExFileDisplay?.ShowError(e.Message);
                Value = string.Empty;
            }
            StateHasChanged();
        }
    }
    
    public Task<IDictionary<string, object>> FileMetaInformationAsync(IMudExFileDisplayInfos fileDisplayInfos) => Task.FromResult<IDictionary<string, object>>(null);

}