namespace MudBlazor.Extensions.Options;

/// <summary>
/// One animation on the timeline of a dialog: what plays, when it starts and how long it takes.
/// Steps that overlap in time are combined, so a slide and a zoom can run at once.
/// </summary>
public record AnimationStep
{
    /// <summary>
    /// Creates an empty step.
    /// </summary>
    public AnimationStep() { }

    /// <summary>
    /// Creates a step for <paramref name="type"/>.
    /// </summary>
    public AnimationStep(AnimationType type, TimeSpan? duration = null, TimeSpan delay = default, AnimationTimingFunction timingFunction = null)
    {
        Type = type;
        Duration = duration;
        Delay = delay;
        TimingFunction = timingFunction;
    }

    /// <summary>
    /// The animation to play.
    /// </summary>
    public AnimationType Type { get; set; }

    /// <summary>
    /// How long the step takes. Null uses the duration of the dialog options.
    /// </summary>
    public TimeSpan? Duration { get; set; }

    /// <summary>
    /// The time to wait before the step starts.
    /// </summary>
    public TimeSpan Delay { get; set; }

    /// <summary>
    /// The easing of the step. Null uses the timing function of the dialog options.
    /// </summary>
    public AnimationTimingFunction TimingFunction { get; set; }

    /// <summary>
    /// A step that plays <paramref name="type"/> with the defaults of the dialog options.
    /// </summary>
    public static implicit operator AnimationStep(AnimationType type) => new(type);
}
