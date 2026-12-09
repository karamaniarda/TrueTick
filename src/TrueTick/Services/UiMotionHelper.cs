using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace TrueTick.Services;

/// <summary>
/// Mikro sekme geçişi ve yumuşak belirme animasyonları (B6).
/// Yalnızca Opacity ve TranslateTransform.Y kullanır (Margin/boyut animasyonu yasak).
/// Windows sistem animasyonları kapalıysa (ClientAreaAnimation == false) anında devre dışı kalır.
/// </summary>
public static class UiMotionHelper
{
    public const int TabTransitionDurationMs = 135;
    public const double TabTransitionOffsetY = 7.0;
    public const int ContentFadeDurationMs = 150;

    public static bool ShouldAnimate(bool? clientAreaAnimationOverride = null) =>
        clientAreaAnimationOverride ?? SystemParameters.ClientAreaAnimation;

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
