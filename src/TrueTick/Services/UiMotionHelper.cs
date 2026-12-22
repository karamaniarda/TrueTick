using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace TrueTick.Services;

/// <summary>
/// Yüksek akıcılıklı (120 fps), boşta %0 GPU maliyetli WPF mikro-animasyon yardımcısı.
/// - Yalnızca Opacity, RenderTransform (TranslateTransform/ScaleTransform/RotateTransform) ve ColorAnimation kullanır.
/// - Raster önbellekleme, MouseMove Reveal ve sürekli döngülü animasyonlar yasaktır.
/// - Windows sistem animasyonları kapalıysa (ClientAreaAnimation == false) anında devre dışı kalır.
/// </summary>
public static class UiMotionHelper
{
    public const int DesiredFrameRate = 120;
    public const int TabTransitionDurationMs = 135;
    public const double TabTransitionOffsetY = 8.0;
    public const int ContentFadeDurationMs = 150;
    public const int RailIndicatorDurationMs = 190;
    public const int RailIconColorDurationMs = 150;
    public const int TickStaggerIntervalMs = 35;

    public static bool ShouldAnimate(bool? clientAreaAnimationOverride = null) =>
        clientAreaAnimationOverride ?? SystemParameters.ClientAreaAnimation;

    private static T ConfigureTimeline<T>(T timeline) where T : Timeline
    {
        Timeline.SetDesiredFrameRate(timeline, DesiredFrameRate);
        return timeline;
    }

    /// <summary>
    /// Yönlü sekme geçiş hazırlığı: direction >= 0 ise +8 px (aşağı iniş -> yukarı süzülme),
    /// direction &lt; 0 ise -8 px (yukarı çıkış -> aşağı süzülme).
    /// </summary>
    public static void PrepareTabEntrance(
        UIElement target,
        int direction = 1,
        bool? clientAreaAnimationOverride = null)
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

        double startOffset = direction >= 0 ? TabTransitionOffsetY : -TabTransitionOffsetY;
        target.BeginAnimation(UIElement.OpacityProperty, null);
        target.Opacity = 0.0;

        var transform = target.RenderTransform as TranslateTransform;
        if (transform is null || transform.IsFrozen)
        {
            transform = new TranslateTransform(0, startOffset);
            target.RenderTransform = transform;
        }
        else
        {
            transform.BeginAnimation(TranslateTransform.YProperty, null);
            transform.Y = startOffset;
        }
    }

    public static void AnimateTabEntrance(
        UIElement target,
        int direction = 1,
        bool? clientAreaAnimationOverride = null)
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

        double startOffset = direction >= 0 ? TabTransitionOffsetY : -TabTransitionOffsetY;
        var transform = target.RenderTransform as TranslateTransform;
        if (transform is null || transform.IsFrozen)
        {
            transform = new TranslateTransform(0, startOffset);
            target.RenderTransform = transform;
        }

        var duration = new Duration(TimeSpan.FromMilliseconds(TabTransitionDurationMs));
        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };

        var fade = ConfigureTimeline(new DoubleAnimation(0.0, 1.0, duration) { EasingFunction = easing });
        var slide = ConfigureTimeline(new DoubleAnimation(startOffset, 0.0, duration) { EasingFunction = easing });

        target.BeginAnimation(UIElement.OpacityProperty, fade, HandoffBehavior.SnapshotAndReplace);
        transform.BeginAnimation(TranslateTransform.YProperty, slide, HandoffBehavior.SnapshotAndReplace);
    }

    /// <summary>
    /// Aday B Tek Kayan Damla (WinUI 3 liquid pill):
    /// 3 px göstergesini DPI-güvenli hedef Y konumuna TranslateY + hafif ScaleY uzaması + ColorAnimation ile kaydırır.
    /// </summary>
    public static void AnimateRailIndicator(
        Border indicator,
        double targetY,
        Color targetColor,
        bool animate = true,
        bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(indicator);

        var (scale, translate) = EnsureLiquidTransformGroup(indicator);
        var brush = indicator.Background as SolidColorBrush;
        if (brush is null || brush.IsFrozen)
        {
            brush = new SolidColorBrush(targetColor);
            indicator.Background = brush;
        }

        if (!animate || !ShouldAnimate(clientAreaAnimationOverride))
        {
            translate.BeginAnimation(TranslateTransform.YProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
            translate.Y = targetY;
            scale.ScaleY = 1.0;
            brush.Color = targetColor;
            indicator.Visibility = Visibility.Visible;
            return;
        }

        indicator.Visibility = Visibility.Visible;
        double currentY = translate.Y;
        double distance = Math.Abs(targetY - currentY);
        double stretchPeak = distance < 2.0 ? 1.0 : Math.Clamp(1.0 + (distance / 150.0) * 0.55, 1.18, 1.62);

        var dur = TimeSpan.FromMilliseconds(RailIndicatorDurationMs);
        var moveEase = new CubicEase { EasingMode = EasingMode.EaseInOut };

        var moveAnim = ConfigureTimeline(new DoubleAnimation(targetY, new Duration(dur)) { EasingFunction = moveEase });
        moveAnim.Completed += (_, _) =>
        {
            translate.BeginAnimation(TranslateTransform.YProperty, null);
            translate.Y = targetY;
        };

        var stretchAnim = ConfigureTimeline(new DoubleAnimationUsingKeyFrames());
        stretchAnim.KeyFrames.Add(new EasingDoubleKeyFrame(
            stretchPeak,
            KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(RailIndicatorDurationMs * 0.42)),
            new CubicEase { EasingMode = EasingMode.EaseOut }));
        stretchAnim.KeyFrames.Add(new EasingDoubleKeyFrame(
            1.0,
            KeyTime.FromTimeSpan(dur),
            new CubicEase { EasingMode = EasingMode.EaseInOut }));

        var colorAnim = ConfigureTimeline(new ColorAnimation(
            targetColor,
            new Duration(TimeSpan.FromMilliseconds(RailIndicatorDurationMs - 10)))
        {
            EasingFunction = moveEase
        });

        translate.BeginAnimation(TranslateTransform.YProperty, moveAnim, HandoffBehavior.SnapshotAndReplace);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, stretchAnim, HandoffBehavior.SnapshotAndReplace);
        brush.BeginAnimation(SolidColorBrush.ColorProperty, colorAnim, HandoffBehavior.SnapshotAndReplace);
    }

    private static (ScaleTransform Scale, TranslateTransform Translate) EnsureLiquidTransformGroup(Border indicator)
    {
        indicator.RenderTransformOrigin = new Point(0.5, 0.5);
        if (indicator.RenderTransform is TransformGroup group
            && !group.IsFrozen
            && group.Children.Count == 2
            && group.Children[0] is ScaleTransform s && !s.IsFrozen
            && group.Children[1] is TranslateTransform t && !t.IsFrozen)
        {
            return (s, t);
        }

        var scale = new ScaleTransform(1.0, 1.0);
        var translate = new TranslateTransform(0.0, 0.0);
        var newGroup = new TransformGroup();
        newGroup.Children.Add(scale);
        newGroup.Children.Add(translate);
        indicator.RenderTransform = newGroup;
        return (scale, translate);
    }

    /// <summary>
    /// Aktif sekme ikon rengini yalnızca 150 ms ColorAnimation ile geçirir (döndürme/ölçekleme YOK).
    /// </summary>
    public static void AnimateIconForeground(
        TextBlock icon,
        Color targetColor,
        bool animate = true,
        bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(icon);

        var brush = icon.Foreground as SolidColorBrush;
        if (brush is null || brush.IsFrozen)
        {
            Color startColor = brush?.Color ?? targetColor;
            brush = new SolidColorBrush(startColor);
            icon.Foreground = brush;
        }

        if (!animate || !ShouldAnimate(clientAreaAnimationOverride))
        {
            brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
            brush.Color = targetColor;
            return;
        }

        var anim = ConfigureTimeline(new ColorAnimation(
            targetColor,
            new Duration(TimeSpan.FromMilliseconds(RailIconColorDurationMs)))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        brush.BeginAnimation(SolidColorBrush.ColorProperty, anim, HandoffBehavior.SnapshotAndReplace);
    }

    public static void AnimateChevronRotation(
        UIElement chevron,
        bool expanded,
        bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(chevron);

        double targetAngle = expanded ? 180.0 : 0.0;
        chevron.RenderTransformOrigin = new Point(0.5, 0.5);
        var rotate = chevron.RenderTransform as RotateTransform;
        if (rotate is null || rotate.IsFrozen)
        {
            rotate = new RotateTransform(targetAngle);
            chevron.RenderTransform = rotate;
            return;
        }

        if (!ShouldAnimate(clientAreaAnimationOverride))
        {
            rotate.BeginAnimation(RotateTransform.AngleProperty, null);
            rotate.Angle = targetAngle;
            return;
        }

        var anim = ConfigureTimeline(new DoubleAnimation(
            targetAngle,
            new Duration(TimeSpan.FromMilliseconds(150)))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        rotate.BeginAnimation(RotateTransform.AngleProperty, anim, HandoffBehavior.SnapshotAndReplace);
    }

    /// <summary>
    /// Özet'teki 10 çentikli Temel Ayarlar çubuğunu 35 ms kademeli renk geçişiyle doldurur.
    /// </summary>
    public static void AnimateStaggeredTicks(
        IReadOnlyList<Border> ticks,
        int activeCount,
        Color activeColor,
        Color inactiveColor,
        bool animate,
        bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(ticks);

        bool doAnim = animate && ShouldAnimate(clientAreaAnimationOverride);
        int delayStep = 0;

        for (int i = 0; i < ticks.Count; i++)
        {
            var tick = ticks[i];
            Color target = i < activeCount ? activeColor : inactiveColor;
            var brush = tick.Background as SolidColorBrush;
            if (brush is null || brush.IsFrozen)
            {
                Color initial = brush?.Color ?? inactiveColor;
                brush = new SolidColorBrush(initial);
                tick.Background = brush;
            }

            if (!doAnim)
            {
                brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
                brush.Color = target;
                continue;
            }

            if (brush.Color == target)
                continue;

            var anim = ConfigureTimeline(new ColorAnimation(
                target,
                new Duration(TimeSpan.FromMilliseconds(140)))
            {
                BeginTime = TimeSpan.FromMilliseconds(delayStep * TickStaggerIntervalMs),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
            brush.BeginAnimation(SolidColorBrush.ColorProperty, anim, HandoffBehavior.SnapshotAndReplace);
            delayStep++;
        }
    }

    /// <summary>
    /// Sayaç güncellemesinde kısa 4 px dikey geçiş (ör. 7/10 -> 10/10).
    /// </summary>
    public static void AnimateCounterBump(
        UIElement target,
        bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (!ShouldAnimate(clientAreaAnimationOverride))
            return;

        var transform = target.RenderTransform as TranslateTransform;
        if (transform is null || transform.IsFrozen)
        {
            transform = new TranslateTransform(0, 0);
            target.RenderTransform = transform;
        }

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var slide = ConfigureTimeline(new DoubleAnimation(4.0, 0.0, new Duration(TimeSpan.FromMilliseconds(130))) { EasingFunction = ease });
        var fade = ConfigureTimeline(new DoubleAnimation(0.55, 1.0, new Duration(TimeSpan.FromMilliseconds(130))) { EasingFunction = ease });

        transform.BeginAnimation(TranslateTransform.YProperty, slide, HandoffBehavior.SnapshotAndReplace);
        target.BeginAnimation(UIElement.OpacityProperty, fade, HandoffBehavior.SnapshotAndReplace);
    }

    public static void AnimateFadeIn(
        UIElement target,
        int durationMs = ContentFadeDurationMs,
        bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (!ShouldAnimate(clientAreaAnimationOverride))
        {
            target.BeginAnimation(UIElement.OpacityProperty, null);
            target.Opacity = 1.0;
            return;
        }

        var fade = ConfigureTimeline(new DoubleAnimation(0.0, 1.0, new Duration(TimeSpan.FromMilliseconds(durationMs)))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        target.BeginAnimation(UIElement.OpacityProperty, fade, HandoffBehavior.SnapshotAndReplace);
    }
}
