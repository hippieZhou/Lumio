// Copyright (c) hippieZhou. All rights reserved.

using System.Numerics;
using CommunityToolkit.WinUI.Animations;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media.Animation;

namespace Lumio.WinUI.Controls;

/// <summary>
/// Full-bleed launch landing animation combining <see cref="AnimationBuilder"/> (CommunityToolkit.WinUI.Animations)
/// with native Windows Composition keyframe animations for concentric wave ripples and smooth reveal into the theater.
/// </summary>
public sealed partial class Landing : UserControl
{
    private bool _hasPlayed;
    private bool _isUnloaded;

    public event EventHandler? LandingCompleted;

    public Landing()
    {
        InitializeComponent();

        // Set initial opacity on the Composition Visual layer (NOT XAML UIElement.Opacity),
        // because WinUI 3 multiplies UIElement.Opacity * CompositionVisual.Opacity.
        SetInitialCompositionOpacity(RippleRingOuter, 0f);
        SetInitialCompositionOpacity(RippleRingInner, 0f);
        SetInitialCompositionOpacity(LogoContainer, 0f);
        SetInitialCompositionOpacity(TitleStack, 0f);
        SetInitialCompositionOpacity(SloganText, 0f);
        SetInitialCompositionOpacity(FlowAccentTrack, 0f);

        Loaded += OnLandingLoaded;
        Unloaded += OnLandingUnloaded;
    }

    private static void SetInitialCompositionOpacity(UIElement element, float opacity)
    {
        ElementCompositionPreview.GetElementVisual(element).Opacity = opacity;
    }

    private async void OnLandingLoaded(object sender, RoutedEventArgs e)
    {
        if (_hasPlayed || _isUnloaded)
        {
            return;
        }

        _hasPlayed = true;
        await PlayLandingSequenceAsync();
    }

    private void OnLandingUnloaded(object sender, RoutedEventArgs e)
    {
        _isUnloaded = true;
        Loaded -= OnLandingLoaded;
        Unloaded -= OnLandingUnloaded;
    }

    private async Task PlayLandingSequenceAsync()
    {
        // Enable translation properties and center pivot points on Composition visuals.
        ElementCompositionPreview.SetIsTranslationEnabled(LogoContainer, true);
        ElementCompositionPreview.SetIsTranslationEnabled(TitleStack, true);
        ElementCompositionPreview.SetIsTranslationEnabled(SloganText, true);
        ElementCompositionPreview.SetIsTranslationEnabled(HeroStage, true);

        var logoVisual = ElementCompositionPreview.GetElementVisual(LogoContainer);
        logoVisual.CenterPoint = new Vector3(48f, 48f, 0f);

        // 1. Concentric broadcast wave ripples via native Windows Composition keyframes.
        StartCompositionRipple(RippleRingInner, delayMs: 120, durationMs: 900, maxScale: 1.55f);
        StartCompositionRipple(RippleRingOuter, delayMs: 280, durationMs: 1000, maxScale: 1.78f);

        // 2. Hero logo entrance (scale + rise + fade) via CommunityToolkit.WinUI.Animations.
        AnimationBuilder.Create()
            .Opacity(from: 0, to: 1, duration: TimeSpan.FromMilliseconds(420), easingMode: EasingMode.EaseOut)
            .Scale(
                from: new Vector3(0.72f, 0.72f, 1f),
                to: Vector3.One,
                duration: TimeSpan.FromMilliseconds(560),
                easingType: EasingType.Cubic,
                easingMode: EasingMode.EaseOut)
            .Translation(
                Axis.Y,
                from: 22,
                to: 0,
                duration: TimeSpan.FromMilliseconds(560),
                easingType: EasingType.Cubic,
                easingMode: EasingMode.EaseOut)
            .Start(LogoContainer);

        // 3. Staggered title & slogan reveal.
        AnimationBuilder.Create()
            .Opacity(from: 0, to: 1, delay: TimeSpan.FromMilliseconds(180), duration: TimeSpan.FromMilliseconds(420), easingMode: EasingMode.EaseOut)
            .Translation(
                Axis.Y,
                from: 16,
                to: 0,
                delay: TimeSpan.FromMilliseconds(180),
                duration: TimeSpan.FromMilliseconds(440),
                easingType: EasingType.Cubic,
                easingMode: EasingMode.EaseOut)
            .Start(TitleStack);

        AnimationBuilder.Create()
            .Opacity(from: 0, to: 1, delay: TimeSpan.FromMilliseconds(310), duration: TimeSpan.FromMilliseconds(420), easingMode: EasingMode.EaseOut)
            .Translation(
                Axis.Y,
                from: 12,
                to: 0,
                delay: TimeSpan.FromMilliseconds(310),
                duration: TimeSpan.FromMilliseconds(440),
                easingType: EasingType.Cubic,
                easingMode: EasingMode.EaseOut)
            .Start(SloganText);

        // 4. Luminous flow bar reveal (Composition scale-X from left to right).
        StartFlowBarAnimation();

        // Hold briefly so the brand mark lands cleanly before revealing the theater.
        await Task.Delay(1320);
        if (_isUnloaded)
        {
            return;
        }

        // 5. Smooth exit transition: hero gently lifts & fades while root backdrop dissolves.
        var heroVisual = ElementCompositionPreview.GetElementVisual(HeroStage);
        heroVisual.CenterPoint = new Vector3((float)(HeroStage.ActualWidth / 2.0), (float)(HeroStage.ActualHeight / 2.0), 0f);

        var heroExit = AnimationBuilder.Create()
            .Opacity(from: 1, to: 0, duration: TimeSpan.FromMilliseconds(340), easingMode: EasingMode.EaseIn)
            .Scale(
                from: Vector3.One,
                to: new Vector3(1.05f, 1.05f, 1f),
                duration: TimeSpan.FromMilliseconds(360),
                easingType: EasingType.Cubic,
                easingMode: EasingMode.EaseIn)
            .Translation(
                Axis.Y,
                from: 0,
                to: -10,
                duration: TimeSpan.FromMilliseconds(360),
                easingType: EasingType.Cubic,
                easingMode: EasingMode.EaseIn)
            .StartAsync(HeroStage);

        var backdropExit = AnimationBuilder.Create()
            .Opacity(from: 1, to: 0, delay: TimeSpan.FromMilliseconds(80), duration: TimeSpan.FromMilliseconds(380), easingType: EasingType.Cubic, easingMode: EasingMode.EaseInOut)
            .StartAsync(LandingRootGrid);

        await Task.WhenAll(heroExit, backdropExit);
        if (_isUnloaded)
        {
            return;
        }

        IsHitTestVisible = false;
        Visibility = Visibility.Collapsed;
        LandingCompleted?.Invoke(this, EventArgs.Empty);
    }

    private static void StartCompositionRipple(UIElement target, int delayMs, int durationMs, float maxScale)
    {
        var visual = ElementCompositionPreview.GetElementVisual(target);
        var compositor = visual.Compositor;

        if (target is FrameworkElement fe)
        {
            visual.CenterPoint = new Vector3((float)(fe.Width / 2.0), (float)(fe.Height / 2.0), 0f);
        }

        var easeOut = compositor.CreateCubicBezierEasingFunction(
            new Vector2(0.16f, 1f),
            new Vector2(0.3f, 1f));

        var scaleAnim = compositor.CreateVector3KeyFrameAnimation();
        scaleAnim.DelayTime = TimeSpan.FromMilliseconds(delayMs);
        scaleAnim.Duration = TimeSpan.FromMilliseconds(durationMs);
        scaleAnim.InsertKeyFrame(0f, new Vector3(0.75f, 0.75f, 1f));
        scaleAnim.InsertKeyFrame(1f, new Vector3(maxScale, maxScale, 1f), easeOut);

        var opacityAnim = compositor.CreateScalarKeyFrameAnimation();
        opacityAnim.DelayTime = TimeSpan.FromMilliseconds(delayMs);
        opacityAnim.Duration = TimeSpan.FromMilliseconds(durationMs);
        opacityAnim.InsertKeyFrame(0f, 0f);
        opacityAnim.InsertKeyFrame(0.22f, 0.42f, easeOut);
        opacityAnim.InsertKeyFrame(1f, 0f, easeOut);

        visual.StartAnimation(nameof(Visual.Scale), scaleAnim);
        visual.StartAnimation(nameof(Visual.Opacity), opacityAnim);
    }

    private void StartFlowBarAnimation()
    {
        AnimationBuilder.Create()
            .Opacity(from: 0, to: 1, delay: TimeSpan.FromMilliseconds(380), duration: TimeSpan.FromMilliseconds(260))
            .Start(FlowAccentTrack);

        var barVisual = ElementCompositionPreview.GetElementVisual(FlowAccentBar);
        var compositor = barVisual.Compositor;
        barVisual.CenterPoint = Vector3.Zero;

        var easeOut = compositor.CreateCubicBezierEasingFunction(
            new Vector2(0.22f, 1f),
            new Vector2(0.36f, 1f));

        var scaleX = compositor.CreateVector3KeyFrameAnimation();
        scaleX.DelayTime = TimeSpan.FromMilliseconds(400);
        scaleX.Duration = TimeSpan.FromMilliseconds(720);
        scaleX.InsertKeyFrame(0f, new Vector3(0.05f, 1f, 1f));
        scaleX.InsertKeyFrame(1f, Vector3.One, easeOut);

        barVisual.StartAnimation(nameof(Visual.Scale), scaleX);
    }
}
