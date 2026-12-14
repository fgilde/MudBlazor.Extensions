using System.ComponentModel;

namespace MudBlazor.Extensions.Options
{
    /// <summary>
    /// Animation Type enum specifies all supported animations
    /// </summary>
    public enum AnimationType
    {
        /// <summary>
        /// Default animation
        /// </summary>
        Default,

        /// <summary>
        /// Slide in animation
        /// </summary>
        [Description("kf-mud-dialog-slide-{pos}")] SlideIn,

        /// <summary>
        /// Fade in animation
        /// </summary>
        [Description("kf-mud-dialog-fade")] FadeIn,

        /// <summary>
        /// Scale animation
        /// </summary>
        [Description("scale{InOut}")] Scale,

        /// <summary>
        /// Slide animation
        /// </summary>
        [Description("slide{InOut}{Pos}")] Slide,

        /// <summary>
        /// Fade animation
        /// </summary>        
        [Description("fade{InOut}{Pos?}")] Fade,

        /// <summary>
        /// 3D Perspective animation
        /// </summary>        
        [Description("perspective3d{InOut}{Pos?}")] Perspective3d,

        /// <summary>
        /// Light speed animation
        /// </summary>        
        [Description("lightSpeed{InOut}{Pos?}")] LightSpeed,
        
        /// <summary>
        /// Zoom animation
        /// </summary>
        [Description("zoom{InOut}{Pos?}")] Zoom,

        /// <summary>
        /// Roll animation
        /// </summary>        
        /// <summary>
        /// Jack in the box animation
        /// </summary>
        [Description("jackInTheBox")] JackInTheBox,

        /// <summary>
        /// Hinge animation
        /// </summary>
        [Description("hinge")] Hinge,

        /// <summary>
        /// Rotate animation
        /// </summary>
        [Description("rotate{InOut}{Pos?}")] Rotate,

        /// <summary>
        /// Bounce animation
        /// </summary>
        [Description("bounce{InOut?}{Pos?}")] Bounce,

        /// <summary>
        /// Back animation
        /// </summary>
        [Description("back{InOut}{Pos}")] Back,

        /// <summary>
        /// Jello animation
        /// </summary>
        [Description("jello")] Jello,

        /// <summary>
        /// Wobble animation
        /// </summary>
        [Description("wobble")] Wobble,

        /// <summary>
        /// Tada animation
        /// </summary>
        [Description("tada")] Tada,

        /// <summary>
        /// Swing animation
        /// </summary>
        [Description("swing")] Swing,

        /// <summary>
        /// Head shake animation
        /// </summary>
        [Description("headShake")] HeadShake,

        /// <summary>
        /// Shake animation
        /// </summary>
        [Description("shake")] Shake,

        /// <summary>
        /// Rubber band animation
        /// </summary>
        [Description("rubberBand")] RubberBand,

        /// <summary>
        /// Pulse animation
        /// </summary>
        [Description("pulse")] Pulse,

        /// <summary>
        /// Flip animation
        /// </summary>
        [Description("flip")] Flip,

        /// <summary>
        /// Flip in X axis animation
        /// </summary>
        [Description("flip{InOut}X")] FlipX,

        /// <summary>
        /// Flip in Y axis animation
        /// </summary>
        [Description("flip{InOut}Y")] FlipY,

        /// <summary>
        /// Comes into focus out of a blur
        /// </summary>
        [Description("mudExBlur{InOut}")] Blur,

        /// <summary>
        /// Opens as a thin line that widens and then unfolds to full height
        /// </summary>
        [Description("mudExUnfold{InOut}")] Unfold,

        /// <summary>
        /// Spins in while growing
        /// </summary>
        [Description("mudExSwirl{InOut}")] Swirl,

        /// <summary>
        /// Falls from above, tilted, and settles with a squash
        /// </summary>
        [Description("mudExDrop{InOut}")] Drop,

        /// <summary>
        /// Digital glitch: skewed, sliced flicker that snaps into place
        /// </summary>
        [Description("mudExGlitch{InOut}")] Glitch,

        /// <summary>
        /// Swings open like a door hinged on the left edge
        /// </summary>
        [Description("mudExDoor{InOut}")] Door,

        /// <summary>
        /// Stretches in horizontally and springs back like elastic
        /// </summary>
        [Description("mudExElastic{InOut}")] Elastic,

        /// <summary>
        /// Opens from the middle like a curtain. Clips instead of moving, so it combines with every movement
        /// </summary>
        [Description("mudExCurtain{InOut}")] Curtain,

        /// <summary>
        /// Reveals in a growing circle from the center. Clips instead of moving, so it combines with every movement
        /// </summary>
        [Description("mudExCircleReveal{InOut}")] CircleReveal,

        /// <summary>
        /// Flickers on like a neon tube
        /// </summary>
        [Description("mudExFlicker{InOut}")] Flicker,

        /// <summary>
        /// Wipes in from top to bottom. Clips instead of moving, so it combines with every movement
        /// </summary>
        [Description("mudExWipe{InOut}")] Wipe,

        /// <summary>
        /// Reveals in a growing diamond from the center. Clips instead of moving, so it combines with every movement
        /// </summary>
        [Description("mudExDiamond{InOut}")] Diamond,

        /// <summary>
        /// Rushes in from the side, skewed and blurred, and snaps upright
        /// </summary>
        [Description("mudExWhoosh{InOut}")] Whoosh,

        /// <summary>
        /// Pops up from nothing with a springy overshoot
        /// </summary>
        [Description("mudExPop{InOut}")] Pop,

        /// <summary>
        /// Swings down like a sign hung on its top edge
        /// </summary>
        [Description("mudExHang{InOut}")] Hang,

    }


    /// <summary>
    /// Direction of animation
    /// </summary>
    public enum AnimationDirection
    {
        /// <summary>
        /// Animation direction inwards
        /// </summary>
        In,

        /// <summary>
        /// Animation direction outwards
        /// </summary>
        Out
    }
    
}
