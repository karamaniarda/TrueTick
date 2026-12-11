using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace TrueTick.Services;

public sealed record StartupOverlayPlan(
    bool ShowLogoIntro,
    bool ShowWelcomeImmediately,
    bool DeferWelcomeUntilIntroComplete
);

/// <summary>
/// Mikro sekme geçişi, açılış logo katmanı ve yumuşak belirme animasyonları.
/// Yalnızca Opacity, TranslateTransform.Y ve ScaleTransform kullanır (Margin/boyut animasyonu yasak).
/// Windows sistem animasyonları kapalıysa (ClientAreaAnimation == false) anında devre dışı kalır.
/// </summary>
public static class UiMotionHelper
{
    public const int TabTransitionDurationMs = 135;
    public const double TabTransitionOffsetY = 7.0;
    public const int ContentFadeDurationMs = 150;
    public const int LogoIntroFadeInMs = 180;
    public const int LogoIntroHoldMs = 120;
    public const int LogoIntroFadeOutMs = 180;
    public const int LogoIntroTotalDurationMs = LogoIntroFadeInMs + LogoIntroHoldMs + LogoIntroFadeOutMs;

    public static bool ShouldAnimate(bool? clientAreaAnimationOverride = null) =>
        clientAreaAnimationOverride ?? SystemParameters.ClientAreaAnimation;

    public static StartupOverlayPlan PlanStartupOverlaySequence(
        bool shouldShowWelcome,
        bool? clientAreaAnimationOverride = null)
    {
        bool animate = ShouldAnimate(clientAreaAnimationOverride);
        if (!animate)
        {
            return new StartupOverlayPlan(
                ShowLogoIntro: false,
                ShowWelcomeImmediately: shouldShowWelcome,
                DeferWelcomeUntilIntroComplete: false);
        }

        return new StartupOverlayPlan(
            ShowLogoIntro: true,
            ShowWelcomeImmediately: false,
            DeferWelcomeUntilIntroComplete: shouldShowWelcome);
    }

    public static void PrepareTabEntrance(UIElement target, bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (!ShouldAnimate(clientAreaAnimationOverride))
        {
            target.BeginAnimation(UIElement.OpacityProperty, null);
            target.Opacity = 1.0;
            if (target.RenderTransform is TranslateTransform existing)
            {
                existing.BeginAnimation(TranslateTransform.YProperty, null);
                existing.Y = 0;
            }
            return;
        }

        target.BeginAnimation(UIElement.OpacityProperty, null);
        target.Opacity = 0.0;

        var transform = target.RenderTransform as TranslateTransform;
        if (transform is null || transform.IsFrozen)
        {
            transform = new TranslateTransform(0, TabTransitionOffsetY);
            target.RenderTransform = transform;
        }
        else
        {
            transform.BeginAnimation(TranslateTransform.YProperty, null);
            transform.Y = TabTransitionOffsetY;
        }
    }

    public static void AnimateTabEntrance(UIElement target, bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (!ShouldAnimate(clientAreaAnimationOverride))
        {
            target.BeginAnimation(UIElement.OpacityProperty, null);
            target.Opacity = 1.0;
            if (target.RenderTransform is TranslateTransform existing)
            {
                existing.BeginAnimation(TranslateTransform.YProperty, null);
                existing.Y = 0;
            }
            return;
        }

        var transform = target.RenderTransform as TranslateTransform;
        if (transform is null || transform.IsFrozen)
        {
            transform = new TranslateTransform(0, TabTransitionOffsetY);
            target.RenderTransform = transform;
        }

        var duration = new Duration(TimeSpan.FromMilliseconds(TabTransitionDurationMs));
        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };

        var fade = new DoubleAnimation(0.0, 1.0, duration) { EasingFunction = easing };
        var slide = new DoubleAnimation(TabTransitionOffsetY, 0.0, duration) { EasingFunction = easing };

        target.BeginAnimation(UIElement.OpacityProperty, fade);
        transform.BeginAnimation(TranslateTransform.YProperty, slide);
    }

    public static void AnimateLogoIntro(
        UIElement overlay,
        FrameworkElement logoElement,
        Action? onCompleted = null,
        bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(overlay);
        ArgumentNullException.ThrowIfNull(logoElement);

        if (!ShouldAnimate(clientAreaAnimationOverride))
        {
            overlay.BeginAnimation(UIElement.OpacityProperty, null);
            overlay.Opacity = 0.0;
            overlay.IsHitTestVisible = false;
            overlay.Visibility = Visibility.Collapsed;
            onCompleted?.Invoke();
            return;
        }

        overlay.BeginAnimation(UIElement.OpacityProperty, null);
        overlay.Opacity = 1.0;
        overlay.IsHitTestVisible = true;
        overlay.Visibility = Visibility.Visible;

        var scale = logoElement.RenderTransform as ScaleTransform;
        if (scale is null || scale.IsFrozen)
        {
            scale = new ScaleTransform(0.90, 0.90);
            logoElement.RenderTransform = scale;
        }
        logoElement.RenderTransformOrigin = new Point(0.5, 0.5);
        logoElement.BeginAnimation(UIElement.OpacityProperty, null);
        logoElement.Opacity = 0.0;

        var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
        var easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };

        // Aşama 1: Belirme (180 ms) + kısa duraklama (120 ms) = 300 ms
        var logoFadeInAndHold = new DoubleAnimationUsingKeyFrames();
        logoFadeInAndHold.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(LogoIntroFadeInMs)), easeOut));
        logoFadeInAndHold.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(LogoIntroFadeInMs + LogoIntroHoldMs))));

        var scaleInDuration = new Duration(TimeSpan.FromMilliseconds(LogoIntroFadeInMs));
        var scaleInX = new DoubleAnimation(0.90, 1.0, scaleInDuration) { EasingFunction = easeOut };
        var scaleInY = new DoubleAnimation(0.90, 1.0, scaleInDuration) { EasingFunction = easeOut };

        logoFadeInAndHold.Completed += (_, _) =>
        {
            // Aşama 2: Çıkış başlarken etkileşim hemen serbest bırakılır (180 ms)
            overlay.IsHitTestVisible = false;

            var fadeOutDuration = new Duration(TimeSpan.FromMilliseconds(LogoIntroFadeOutMs));
            var overlayFadeOut = new DoubleAnimation(1.0, 0.0, fadeOutDuration) { EasingFunction = easeIn };
            var scaleOutX = new DoubleAnimation(1.0, 1.03, fadeOutDuration) { EasingFunction = easeIn };
            var scaleOutY = new DoubleAnimation(1.0, 1.03, fadeOutDuration) { EasingFunction = easeIn };

            overlayFadeOut.Completed += (_, _) =>
            {
                overlay.Visibility = Visibility.Collapsed;
                overlay.BeginAnimation(UIElement.OpacityProperty, null);
                overlay.Opacity = 0.0;
                onCompleted?.Invoke();
            };

            scale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleOutX);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleOutY);
            overlay.BeginAnimation(UIElement.OpacityProperty, overlayFadeOut);
        };

        scale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleInX);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleInY);
        logoElement.BeginAnimation(UIElement.OpacityProperty, logoFadeInAndHold);
    }

    public static void AnimateFadeIn(UIElement target, int durationMs = ContentFadeDurationMs, bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (!ShouldAnimate(clientAreaAnimationOverride))
        {
            target.BeginAnimation(UIElement.OpacityProperty, null);
            target.Opacity = 1.0;
            return;
        }

        var fade = new DoubleAnimation(0.0, 1.0, new Duration(TimeSpan.FromMilliseconds(durationMs)))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        target.BeginAnimation(UIElement.OpacityProperty, fade);
    }
}
