using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace TrueTick.Services;

public enum ScanButtonVisualState
{
    Idle,
    Busy,
    DoneFresh,
    HoverRetry
}

/// <summary>
/// 6 tarama/yenile butonu için ortak süreç -> çizilerek gelen tik -> hover yeniden tara denetleyicisi.
/// Spagetti tekrarını önler; manuel tetikleme ile açılış taramasını net ayırır, dil/mutasyon değişiminde sıfırlar.
/// </summary>
public sealed class ScanButtonFeedbackController
{
    private readonly Button _button;
    private readonly TextBlock _icon;
    private readonly Viewbox _checkBox;
    private readonly Path _checkPath;
    private readonly TextBlock _label;
    private readonly Func<string> _getIdleText;
    private readonly Func<string> _getBusyText;
    private readonly Func<string> _getDoneText;
    private readonly Func<string> _getHoverRetryText;
    private readonly bool _useAccentIdleStyle;

    private bool _manualTriggered;
    private bool _awaitingCompletion;
    private bool _wasScanning;
    private bool _isFresh;
    private bool _hasPlayedCheck;
    private bool _awaitingMouseLeave;
    private bool _focusedViaKeyboard;
    private bool _lastIsScanning;
    private bool _lastIsBusyOther;
    private bool? _lastExternalFresh;
    private AppLanguage _lastLanguage;

    public ScanButtonFeedbackController(
        Button button,
        TextBlock icon,
        Viewbox checkBox,
        Path checkPath,
        TextBlock label,
        Func<string> getIdleText,
        Func<string> getBusyText,
        Func<string> getDoneText,
        Func<string> getHoverRetryText,
        bool useAccentIdleStyle = false)
    {
        _button = button ?? throw new ArgumentNullException(nameof(button));
        _icon = icon ?? throw new ArgumentNullException(nameof(icon));
        _checkBox = checkBox ?? throw new ArgumentNullException(nameof(checkBox));
        _checkPath = checkPath ?? throw new ArgumentNullException(nameof(checkPath));
        _label = label ?? throw new ArgumentNullException(nameof(label));
        _getIdleText = getIdleText ?? throw new ArgumentNullException(nameof(getIdleText));
        _getBusyText = getBusyText ?? throw new ArgumentNullException(nameof(getBusyText));
        _getDoneText = getDoneText ?? throw new ArgumentNullException(nameof(getDoneText));
        _getHoverRetryText = getHoverRetryText ?? throw new ArgumentNullException(nameof(getHoverRetryText));
        _useAccentIdleStyle = useAccentIdleStyle;
        _lastLanguage = LocalizationService.CurrentLanguage;

        _button.MouseEnter += OnMouseEnter;
        _button.MouseLeave += OnMouseLeave;
        _button.GotKeyboardFocus += OnGotKeyboardFocus;
        _button.LostKeyboardFocus += OnLostKeyboardFocus;
    }

    public void NotifyManualStart()
    {
        _manualTriggered = true;
        _awaitingCompletion = true;
        _isFresh = false;
        _hasPlayedCheck = false;
        _awaitingMouseLeave = false;
        _focusedViaKeyboard = false;
        _checkPath.BeginAnimation(Shape.StrokeDashOffsetProperty, null);
        _checkPath.StrokeDashOffset = 10.0;
        UiMotionHelper.AnimateRefreshSpin(_icon);
    }

    public void Invalidate()
    {
        _manualTriggered = false;
        _awaitingCompletion = false;
        _isFresh = false;
        _hasPlayedCheck = false;
        _awaitingMouseLeave = false;
        _focusedViaKeyboard = false;
        ApplyVisual(_lastIsScanning, _lastIsBusyOther);
    }

    public void Sync(bool isScanning, bool isBusyOther, bool? externalFreshOverride = null)
    {
        _lastIsScanning = isScanning;
        _lastIsBusyOther = isBusyOther;
        _lastExternalFresh = externalFreshOverride;

        var curLang = LocalizationService.CurrentLanguage;
        if (curLang != _lastLanguage)
        {
            _lastLanguage = curLang;
            _manualTriggered = false;
            _awaitingCompletion = false;
            _isFresh = false;
            _hasPlayedCheck = false;
            _awaitingMouseLeave = false;
        }

        if (isScanning)
        {
            _hasPlayedCheck = false;
            _awaitingMouseLeave = false;
        }
        else if (externalFreshOverride == false)
        {
            _isFresh = false;
            _manualTriggered = false;
            _awaitingCompletion = false;
        }
        else if (!isBusyOther && (_wasScanning || _awaitingCompletion) && _manualTriggered)
        {
            _isFresh = true;
            _awaitingCompletion = false;
        }
        else if (externalFreshOverride == true && _manualTriggered)
        {
            _isFresh = true;
            _awaitingCompletion = false;
        }

        _wasScanning = isScanning;
        ApplyVisual(isScanning, isBusyOther);
    }

    private void ApplyVisual(bool isScanning, bool isBusyOther)
    {
        _button.IsEnabled = !isScanning && !isBusyOther;

        ScanButtonVisualState state;
        bool shouldAnimateCheck = false;

        if (isScanning)
        {
            state = ScanButtonVisualState.Busy;
        }
        else if (_isFresh && _manualTriggered)
        {
            if (!_hasPlayedCheck)
            {
                _hasPlayedCheck = true;
                _awaitingMouseLeave = _button.IsMouseOver;
                state = ScanButtonVisualState.DoneFresh;
                shouldAnimateCheck = true;
            }
            else if ((!_awaitingMouseLeave && _button.IsMouseOver) || _focusedViaKeyboard)
            {
                state = ScanButtonVisualState.HoverRetry;
            }
            else
            {
                state = ScanButtonVisualState.DoneFresh;
            }
        }
        else
        {
            _hasPlayedCheck = false;
            _awaitingMouseLeave = false;
            state = ScanButtonVisualState.Idle;
        }

        UiMotionHelper.UpdateScanButtonState(
            _button,
            _icon,
            _checkBox,
            _checkPath,
            _label,
            state,
            _getIdleText(),
            _getBusyText(),
            _getDoneText(),
            _getHoverRetryText(),
            shouldAnimateCheck,
            _useAccentIdleStyle);
    }

    private void OnMouseEnter(object sender, MouseEventArgs e) =>
        ApplyVisual(_lastIsScanning, _lastIsBusyOther);

    private void OnMouseLeave(object sender, MouseEventArgs e)
    {
        _awaitingMouseLeave = false;
        ApplyVisual(_lastIsScanning, _lastIsBusyOther);
    }

    private void OnGotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        _focusedViaKeyboard = !_button.IsMouseOver && Mouse.LeftButton != MouseButtonState.Pressed;
        ApplyVisual(_lastIsScanning, _lastIsBusyOther);
    }

    private void OnLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        _focusedViaKeyboard = false;
        ApplyVisual(_lastIsScanning, _lastIsBusyOther);
    }
}

/// <summary>
/// Yüksek akıcılıklı (120 fps), boşta %0 GPU maliyetli WPF mikro-animasyon yardımcısı.
/// - Yalnızca Opacity, RenderTransform (TranslateTransform/ScaleTransform/RotateTransform), ColorAnimation ve StrokeDashOffset kullanır.
/// - Raster önbellekleme, bulanıklık efektleri, MouseMove Reveal ve sürekli döngülü animasyonlar yasaktır.
/// - Windows sistem animasyonları kapalıysa (ClientAreaAnimation == false) anında devre dışı kalır.
/// </summary>
public static class UiMotionHelper
{
    public const int DesiredFrameRate = 120;
    public const int MinMonitorFrameRate = 60;
    public const int MaxMonitorFrameRate = 240;
    public const int TabTransitionDurationMs = 120;
    public const double TabTransitionOffsetY = 6.0;
    public const int SegmentSlideDurationMs = 100;
    public const double SegmentSlideOffsetY = 4.0;
    public const int ContentFadeDurationMs = 150;
    public const int RailIndicatorDurationMs = 275;
    public const int RailDropletDetachDelayMs = 24;
    public const int RailIconColorDurationMs = 150;
    public const int TabSyncLineDurationMs = 220;
    public const int SegmentPillDurationMs = 240;
    public const int ScanSweepDurationMs = 440;
    public const int CheckmarkDrawDurationMs = 220;
    public const int RefreshIconSpinDurationMs = 420;
    public const int TickStaggerIntervalMs = 35;
    public const int LogoIntroFadeInMs = 260;
    public const int LogoIntroHoldMs = 360;
    public const int LogoIntroFadeOutMs = 280;
    public const int LogoIntroTotalDurationMs = LogoIntroFadeInMs + LogoIntroHoldMs + LogoIntroFadeOutMs;

    private static int _railAnimSeq;
    private static int _activeFrameRate = DesiredFrameRate;

    public static int ActiveFrameRate => Volatile.Read(ref _activeFrameRate);

    public static void SetActiveMonitorFrameRate(int hz)
    {
        int clamped = hz <= 1
            ? DesiredFrameRate
            : Math.Clamp(hz, MinMonitorFrameRate, MaxMonitorFrameRate);
        Volatile.Write(ref _activeFrameRate, clamped);
    }

    public static bool ShouldAnimate(bool? clientAreaAnimationOverride = null) =>
        clientAreaAnimationOverride ?? SystemParameters.ClientAreaAnimation;

    private static T ConfigureTimeline<T>(T timeline) where T : Timeline
    {
        Timeline.SetDesiredFrameRate(timeline, ActiveFrameRate);
        return timeline;
    }

    /// <summary>
    /// Sıfır offscreen Opacity maliyetli yönlü sekme geçiş hazırlığı:
    /// direction >= 0 ise +6 px (aşağı iniş -> yukarı süzülme), direction &lt; 0 ise -6 px (yukarı çıkış -> aşağı süzülme).
    /// </summary>
    public static void PrepareTabEntrance(
        UIElement target,
        int direction = 1,
        bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(target);

        target.BeginAnimation(UIElement.OpacityProperty, null);
        target.Opacity = 1.0;

        if (!ShouldAnimate(clientAreaAnimationOverride))
        {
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

        target.BeginAnimation(UIElement.OpacityProperty, null);
        target.Opacity = 1.0;

        if (!ShouldAnimate(clientAreaAnimationOverride))
        {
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
        var slide = ConfigureTimeline(new DoubleAnimation(startOffset, 0.0, duration) { EasingFunction = easing });
        transform.BeginAnimation(TranslateTransform.YProperty, slide, HandoffBehavior.SnapshotAndReplace);
    }

    /// <summary>
    /// Segment panelleri için sıfır offscreen Opacity maliyetli saf GPU dikey kayma (Y: 4 -> 0 px, 100 ms).
    /// </summary>
    public static void AnimatePanelSlide(
        UIElement target,
        double offsetY = SegmentSlideOffsetY,
        int durationMs = SegmentSlideDurationMs,
        bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(target);

        target.BeginAnimation(UIElement.OpacityProperty, null);
        target.Opacity = 1.0;

        if (!ShouldAnimate(clientAreaAnimationOverride))
        {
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
            transform = new TranslateTransform(0, offsetY);
            target.RenderTransform = transform;
        }
        else
        {
            transform.BeginAnimation(TranslateTransform.YProperty, null);
            transform.Y = offsetY;
        }

        var slide = ConfigureTimeline(new DoubleAnimation(offsetY, 0.0, new Duration(TimeSpan.FromMilliseconds(durationMs)))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        transform.BeginAnimation(TranslateTransform.YProperty, slide, HandoffBehavior.SnapshotAndReplace);
    }

    /// <summary>
    /// Preset C 2 Parçalı Akışkan Damla (275 ms, mesafe-orantılı ScaleY 1.65–2.65x, 24 ms kopma, 0.82 oturma, 120 fps):
    /// Hızlı ardışık tıklama, DPI ve WindowState değişimlerinde _railAnimSeq ile sıfır artık görsel garantisi sağlar.
    /// </summary>
    public static void AnimateRailIndicator(
        Border indicator,
        double targetY,
        Color targetColor,
        Border? trail1 = null,
        Border? trail2 = null,
        bool animate = true,
        bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(indicator);

        int seq = Interlocked.Increment(ref _railAnimSeq);
        var (scale, translate) = EnsureLiquidTransformGroup(indicator);
        var brush = indicator.Background as SolidColorBrush;
        if (brush is null || brush.IsFrozen)
        {
            Color startColor = brush?.Color ?? targetColor;
            brush = new SolidColorBrush(startColor);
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

            ResetTrailDroplet(trail1);
            ResetTrailDroplet(trail2);
            return;
        }

        indicator.Visibility = Visibility.Visible;
        double currentY = translate.Y;
        double distance = Math.Abs(targetY - currentY);

        if (distance < 2.0)
        {
            ResetTrailDroplet(trail1);
            ResetTrailDroplet(trail2);
            translate.BeginAnimation(TranslateTransform.YProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            translate.Y = targetY;
            scale.ScaleY = 1.0;
            var quickColor = ConfigureTimeline(new ColorAnimation(targetColor, new Duration(TimeSpan.FromMilliseconds(RailIconColorDurationMs)))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
            brush.BeginAnimation(SolidColorBrush.ColorProperty, quickColor, HandoffBehavior.SnapshotAndReplace);
            return;
        }

        double stretchPeak;
        double trail1Height;
        bool useTrail2;
        double trail2Height;

        if (distance <= 45.0)
        {
            stretchPeak = 1.65;
            trail1Height = 5.0;
            useTrail2 = false;
            trail2Height = 0.0;
        }
        else if (distance <= 130.0)
        {
            stretchPeak = 2.15;
            trail1Height = 6.5;
            useTrail2 = true;
            trail2Height = 3.5;
        }
        else
        {
            stretchPeak = 2.65;
            trail1Height = 7.5;
            useTrail2 = true;
            trail2Height = 4.0;
        }

        var totalDur = TimeSpan.FromMilliseconds(RailIndicatorDurationMs);
        var moveEase = new CubicEase { EasingMode = EasingMode.EaseInOut };
        var outEase = new CubicEase { EasingMode = EasingMode.EaseOut };

        // Hedef varış taşması (Overshoot): yön-duyarlı 3–5.5 px esnek taşma (%74) -> hedefe oturma (%100)
        double direction = Math.Sign(targetY - currentY);
        double overshoot = Math.Clamp(distance * 0.045, 3.0, 5.5);
        double overshootY = targetY + (direction * overshoot);

        var moveAnim = ConfigureTimeline(new DoubleAnimationUsingKeyFrames());
        moveAnim.KeyFrames.Add(new EasingDoubleKeyFrame(
            overshootY,
            KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(RailIndicatorDurationMs * 0.74)),
            outEase));
        moveAnim.KeyFrames.Add(new EasingDoubleKeyFrame(
            targetY,
            KeyTime.FromTimeSpan(totalDur),
            moveEase));
        moveAnim.Completed += (_, _) =>
        {
            if (Volatile.Read(ref _railAnimSeq) != seq)
                return;
            translate.BeginAnimation(TranslateTransform.YProperty, null);
            translate.Y = targetY;
        };

        // Uzama (1.65-2.65x) -> varış sıkışması (0.82) -> sakin oturma (1.0)
        var stretchAnim = ConfigureTimeline(new DoubleAnimationUsingKeyFrames());
        stretchAnim.KeyFrames.Add(new EasingDoubleKeyFrame(
            stretchPeak,
            KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(RailIndicatorDurationMs * 0.38)),
            outEase));
        stretchAnim.KeyFrames.Add(new EasingDoubleKeyFrame(
            0.82,
            KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(RailIndicatorDurationMs * 0.80)),
            moveEase));
        stretchAnim.KeyFrames.Add(new EasingDoubleKeyFrame(
            1.0,
            KeyTime.FromTimeSpan(totalDur),
            outEase));
        stretchAnim.Completed += (_, _) =>
        {
            if (Volatile.Read(ref _railAnimSeq) != seq)
                return;
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            scale.ScaleY = 1.0;
        };

        var colorAnim = ConfigureTimeline(new ColorAnimation(
            targetColor,
            new Duration(TimeSpan.FromMilliseconds(TabSyncLineDurationMs)))
        {
            EasingFunction = outEase
        });

        translate.BeginAnimation(TranslateTransform.YProperty, moveAnim, HandoffBehavior.SnapshotAndReplace);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, stretchAnim, HandoffBehavior.SnapshotAndReplace);
        brush.BeginAnimation(SolidColorBrush.ColorProperty, colorAnim, HandoffBehavior.SnapshotAndReplace);

        // Kopan parça 1 (24 ms gecikme)
        if (trail1 is not null)
        {
            LaunchTrailDroplet(
                trail1,
                seq,
                startY: currentY + Math.Max(0, (indicator.Height - trail1Height) / 2.0),
                endY: targetY + Math.Max(0, (indicator.Height - trail1Height) / 2.0),
                height: trail1Height,
                color: targetColor,
                delayMs: RailDropletDetachDelayMs,
                travelMs: RailIndicatorDurationMs - RailDropletDetachDelayMs - 10,
                peakOpacity: 0.90,
                startScaleY: 1.25,
                endScaleY: 0.42);
        }

        // Kopan parça 2 (yalnız orta/uzak mesafede, 46 ms gecikme)
        if (trail2 is not null)
        {
            if (useTrail2)
            {
                LaunchTrailDroplet(
                    trail2,
                    seq,
                    startY: currentY + Math.Max(0, (indicator.Height - trail2Height) / 2.0),
                    endY: targetY + Math.Max(0, (indicator.Height - trail2Height) / 2.0),
                    height: trail2Height,
                    color: targetColor,
                    delayMs: RailDropletDetachDelayMs + 22,
                    travelMs: RailIndicatorDurationMs - RailDropletDetachDelayMs - 30,
                    peakOpacity: 0.72,
                    startScaleY: 1.18,
                    endScaleY: 0.35);
            }
            else
            {
                ResetTrailDroplet(trail2);
            }
        }
    }

    private static void LaunchTrailDroplet(
        Border droplet,
        int seq,
        double startY,
        double endY,
        double height,
        Color color,
        int delayMs,
        int travelMs,
        double peakOpacity,
        double startScaleY,
        double endScaleY)
    {
        var (scale, translate) = EnsureLiquidTransformGroup(droplet);
        var brush = droplet.Background as SolidColorBrush;
        if (brush is null || brush.IsFrozen)
        {
            brush = new SolidColorBrush(color);
            droplet.Background = brush;
        }
        else
        {
            brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
            brush.Color = color;
        }

        droplet.Height = height;
        droplet.Visibility = Visibility.Visible;

        translate.BeginAnimation(TranslateTransform.YProperty, null);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        droplet.BeginAnimation(UIElement.OpacityProperty, null);

        translate.Y = startY;
        scale.ScaleY = startScaleY;
        droplet.Opacity = 0.0;

        var beginTime = TimeSpan.FromMilliseconds(delayMs);
        var dur = TimeSpan.FromMilliseconds(Math.Max(90, travelMs));
        var chaseEase = new CubicEase { EasingMode = EasingMode.EaseInOut };

        var moveAnim = ConfigureTimeline(new DoubleAnimation(startY, endY, new Duration(dur))
        {
            BeginTime = beginTime,
            EasingFunction = chaseEase
        });

        var scaleAnim = ConfigureTimeline(new DoubleAnimation(startScaleY, endScaleY, new Duration(dur))
        {
            BeginTime = beginTime,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        });

        var opacityAnim = ConfigureTimeline(new DoubleAnimationUsingKeyFrames());
        opacityAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        opacityAnim.KeyFrames.Add(new LinearDoubleKeyFrame(peakOpacity, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delayMs + 16))));
        opacityAnim.KeyFrames.Add(new LinearDoubleKeyFrame(peakOpacity * 0.78, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delayMs + travelMs * 0.58))));
        opacityAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delayMs + travelMs)), new CubicEase { EasingMode = EasingMode.EaseIn }));
        opacityAnim.Completed += (_, _) =>
        {
            if (Volatile.Read(ref _railAnimSeq) != seq)
                return;
            ResetTrailDroplet(droplet);
        };

        translate.BeginAnimation(TranslateTransform.YProperty, moveAnim, HandoffBehavior.SnapshotAndReplace);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim, HandoffBehavior.SnapshotAndReplace);
        droplet.BeginAnimation(UIElement.OpacityProperty, opacityAnim, HandoffBehavior.SnapshotAndReplace);
    }

    private static void ResetTrailDroplet(Border? droplet)
    {
        if (droplet is null)
            return;

        droplet.BeginAnimation(UIElement.OpacityProperty, null);
        droplet.Opacity = 0.0;
        droplet.Visibility = Visibility.Collapsed;

        if (droplet.RenderTransform is TransformGroup group && !group.IsFrozen)
        {
            foreach (var child in group.Children)
            {
                if (child is ScaleTransform s && !s.IsFrozen)
                {
                    s.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                    s.ScaleY = 1.0;
                }
                else if (child is TranslateTransform t && !t.IsFrozen)
                {
                    t.BeginAnimation(TranslateTransform.YProperty, null);
                }
            }
        }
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
    /// T-birleşimi 1 px çizgileri için unfrozen GradientStop renk geçişi (220 ms, boşta %0 GPU).
    /// </summary>
    public static void AnimateGradientStopColor(
        GradientStop stop,
        Color targetColor,
        int durationMs = TabSyncLineDurationMs,
        bool animate = true,
        bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(stop);
        if (stop.IsFrozen)
            return;

        if (!animate || !ShouldAnimate(clientAreaAnimationOverride))
        {
            stop.BeginAnimation(GradientStop.ColorProperty, null);
            stop.Color = targetColor;
            return;
        }

        var anim = ConfigureTimeline(new ColorAnimation(
            targetColor,
            new Duration(TimeSpan.FromMilliseconds(durationMs)))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        stop.BeginAnimation(GradientStop.ColorProperty, anim, HandoffBehavior.SnapshotAndReplace);
    }

    /// <summary>
    /// TR/EN ve 3'lü segment barları için 240 ms kayan nötr hap animasyonu.
    /// </summary>
    public static void AnimateSlidingPill(
        Border pill,
        double targetX,
        double targetWidth = 0,
        bool animate = true,
        int durationMs = SegmentPillDurationMs,
        bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(pill);

        var translate = pill.RenderTransform as TranslateTransform;
        if (translate is null || translate.IsFrozen)
        {
            translate = new TranslateTransform(targetX, 0);
            pill.RenderTransform = translate;
            if (targetWidth > 0)
                pill.Width = targetWidth;
            return;
        }

        if (!animate || !ShouldAnimate(clientAreaAnimationOverride))
        {
            translate.BeginAnimation(TranslateTransform.XProperty, null);
            translate.X = targetX;
            if (targetWidth > 0)
            {
                pill.BeginAnimation(FrameworkElement.WidthProperty, null);
                pill.Width = targetWidth;
            }
            return;
        }

        var dur = new Duration(TimeSpan.FromMilliseconds(durationMs));
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        var moveX = ConfigureTimeline(new DoubleAnimation(targetX, dur) { EasingFunction = ease });
        translate.BeginAnimation(TranslateTransform.XProperty, moveX, HandoffBehavior.SnapshotAndReplace);

        if (targetWidth > 0)
        {
            double currentW = double.IsNaN(pill.Width) || pill.Width <= 0 ? (pill.ActualWidth > 0 ? pill.ActualWidth : targetWidth) : pill.Width;
            var widthAnim = ConfigureTimeline(new DoubleAnimation(currentW, targetWidth, dur) { EasingFunction = ease });
            pill.BeginAnimation(FrameworkElement.WidthProperty, widthAnim, HandoffBehavior.SnapshotAndReplace);
        }
    }

    /// <summary>
    /// Çalışma alanı üst kenarında tek seferlik 2 px aktif sekme rengi tarama ışığı (440 ms, boşta %0 GPU).
    /// </summary>
    public static void AnimateScanSweep(
        Border sweepBar,
        Color accentColor,
        bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(sweepBar);

        if (!ShouldAnimate(clientAreaAnimationOverride))
        {
            sweepBar.Visibility = Visibility.Collapsed;
            return;
        }

        TranslateTransform tx;
        if (sweepBar.Background is LinearGradientBrush existingBrush
            && !existingBrush.IsFrozen
            && existingBrush.GradientStops.Count == 3
            && existingBrush.RelativeTransform is TranslateTransform existingTx
            && !existingTx.IsFrozen)
        {
            tx = existingTx;
            tx.BeginAnimation(TranslateTransform.XProperty, null);
            tx.X = -1.0;
            existingBrush.GradientStops[0].Color = Color.FromArgb(0x00, accentColor.R, accentColor.G, accentColor.B);
            existingBrush.GradientStops[1].Color = Color.FromArgb(0xE6, accentColor.R, accentColor.G, accentColor.B);
            existingBrush.GradientStops[2].Color = Color.FromArgb(0x00, accentColor.R, accentColor.G, accentColor.B);
        }
        else
        {
            tx = new TranslateTransform(-1.0, 0.0);
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0.5),
                EndPoint = new Point(1, 0.5),
                RelativeTransform = tx
            };
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, accentColor.R, accentColor.G, accentColor.B), 0.0));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xE6, accentColor.R, accentColor.G, accentColor.B), 0.5));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, accentColor.R, accentColor.G, accentColor.B), 1.0));
            sweepBar.Background = brush;
        }

        sweepBar.Visibility = Visibility.Visible;
        sweepBar.Opacity = 1.0;

        var dur = TimeSpan.FromMilliseconds(ScanSweepDurationMs);
        var moveAnim = ConfigureTimeline(new DoubleAnimation(-1.0, 1.25, new Duration(dur))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
        });

        var fadeAnim = ConfigureTimeline(new DoubleAnimationUsingKeyFrames());
        fadeAnim.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ScanSweepDurationMs * 0.72))));
        fadeAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(dur), new CubicEase { EasingMode = EasingMode.EaseOut }));
        fadeAnim.Completed += (_, _) =>
        {
            sweepBar.BeginAnimation(UIElement.OpacityProperty, null);
            sweepBar.Opacity = 0.0;
            sweepBar.Visibility = Visibility.Collapsed;
        };

        tx.BeginAnimation(TranslateTransform.XProperty, moveAnim, HandoffBehavior.SnapshotAndReplace);
        sweepBar.BeginAnimation(UIElement.OpacityProperty, fadeAnim, HandoffBehavior.SnapshotAndReplace);
    }

    /// <summary>
    /// Yenile/Tara ikonu için tek seferlik 360° dönüş (420 ms, Forever yok).
    /// </summary>
    public static void AnimateRefreshSpin(
        UIElement icon,
        bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(icon);
        if (!ShouldAnimate(clientAreaAnimationOverride))
            return;

        icon.RenderTransformOrigin = new Point(0.5, 0.5);
        var rotate = icon.RenderTransform as RotateTransform;
        if (rotate is null || rotate.IsFrozen)
        {
            rotate = new RotateTransform(0.0);
            icon.RenderTransform = rotate;
        }

        var anim = ConfigureTimeline(new DoubleAnimation(0.0, 360.0, new Duration(TimeSpan.FromMilliseconds(RefreshIconSpinDurationMs)))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        anim.Completed += (_, _) =>
        {
            rotate.BeginAnimation(RotateTransform.AngleProperty, null);
            rotate.Angle = 0.0;
        };
        rotate.BeginAnimation(RotateTransform.AngleProperty, anim, HandoffBehavior.SnapshotAndReplace);
    }

    /// <summary>
    /// Sabit 12x12 Viewbox içindeki tik Path'ini StrokeDashOffset 10 -> 0 ile çizerek getirir (220 ms, DPI-güvenli).
    /// </summary>
    public static void AnimateDrawCheckmark(
        System.Windows.Shapes.Path checkmarkPath,
        bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(checkmarkPath);

        checkmarkPath.Visibility = Visibility.Visible;
        if (!ShouldAnimate(clientAreaAnimationOverride))
        {
            checkmarkPath.BeginAnimation(Shape.StrokeDashOffsetProperty, null);
            checkmarkPath.StrokeDashOffset = 0.0;
            return;
        }

        checkmarkPath.BeginAnimation(Shape.StrokeDashOffsetProperty, null);
        checkmarkPath.StrokeDashOffset = 10.0;
        var anim = ConfigureTimeline(new DoubleAnimation(10.0, 0.0, new Duration(TimeSpan.FromMilliseconds(CheckmarkDrawDurationMs)))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        checkmarkPath.BeginAnimation(Shape.StrokeDashOffsetProperty, anim, HandoffBehavior.SnapshotAndReplace);
    }

    /// <summary>
    /// 6 tarama/yenile butonu için ortak görsel durum güncelleyici (Idle / Busy / DoneFresh / HoverRetry).
    /// </summary>
    public static void UpdateScanButtonState(
        Button button,
        TextBlock icon,
        Viewbox checkBox,
        Path checkPath,
        TextBlock label,
        ScanButtonVisualState state,
        string idleText,
        string busyText,
        string doneText,
        string hoverRetryText,
        bool animateCheck = false,
        bool useAccentIdleStyle = false)
    {
        ArgumentNullException.ThrowIfNull(button);
        ArgumentNullException.ThrowIfNull(icon);
        ArgumentNullException.ThrowIfNull(checkBox);
        ArgumentNullException.ThrowIfNull(checkPath);
        ArgumentNullException.ThrowIfNull(label);

        Brush Resolve(string key) => (Brush)button.FindResource(key);

        switch (state)
        {
            case ScanButtonVisualState.Busy:
                checkPath.BeginAnimation(Shape.StrokeDashOffsetProperty, null);
                checkPath.StrokeDashOffset = 10.0;
                checkBox.Visibility = Visibility.Collapsed;
                icon.Visibility = Visibility.Visible;
                icon.Foreground = Resolve("TextSecondary");
                label.Text = busyText;
                label.Foreground = Resolve("TextSecondary");
                button.BorderBrush = Resolve("BorderStrong");
                break;

            case ScanButtonVisualState.DoneFresh:
                icon.Visibility = Visibility.Collapsed;
                checkBox.Visibility = Visibility.Visible;
                label.Text = doneText;
                label.Foreground = Resolve("EmeraldAccent");
                button.BorderBrush = Resolve("AccentSubtleBorder");
                if (animateCheck)
                    AnimateDrawCheckmark(checkPath);
                break;

            case ScanButtonVisualState.HoverRetry:
                checkBox.Visibility = Visibility.Collapsed;
                icon.Visibility = Visibility.Visible;
                icon.Foreground = Resolve("TextPrimary");
                label.Text = hoverRetryText;
                label.Foreground = Resolve("TextPrimary");
                button.BorderBrush = Resolve("BorderHover");
                break;

            default:
                checkPath.BeginAnimation(Shape.StrokeDashOffsetProperty, null);
                checkPath.StrokeDashOffset = 10.0;
                checkBox.Visibility = Visibility.Collapsed;
                icon.Visibility = Visibility.Visible;
                icon.Foreground = Resolve(useAccentIdleStyle ? "EmeraldAccent" : "TextPrimary");
                label.Text = idleText;
                label.Foreground = Resolve(useAccentIdleStyle ? "EmeraldAccent" : "TextPrimary");
                button.BorderBrush = Resolve(useAccentIdleStyle ? "AccentSubtleBorder" : "BorderStrong");
                break;
        }
    }

    /// <summary>
    /// Modallar için düz arka plan fade (130 ms) + iç kartta sıfır offscreen Opacity (Scale 0.97 -> 1.0, Y: 4 -> 0, 150 ms).
    /// </summary>
    public static void AnimateModalOpen(
        UIElement overlay,
        UIElement card,
        bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(overlay);
        ArgumentNullException.ThrowIfNull(card);

        card.BeginAnimation(UIElement.OpacityProperty, null);
        card.Opacity = 1.0;

        if (!ShouldAnimate(clientAreaAnimationOverride))
        {
            overlay.BeginAnimation(UIElement.OpacityProperty, null);
            overlay.Opacity = 1.0;
            if (card.RenderTransform is TransformGroup existingGroup && !existingGroup.IsFrozen)
            {
                foreach (var child in existingGroup.Children)
                {
                    if (child is ScaleTransform sc && !sc.IsFrozen)
                    {
                        sc.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                        sc.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                        sc.ScaleX = 1.0;
                        sc.ScaleY = 1.0;
                    }
                    else if (child is TranslateTransform tr && !tr.IsFrozen)
                    {
                        tr.BeginAnimation(TranslateTransform.YProperty, null);
                        tr.Y = 0.0;
                    }
                }
            }
            return;
        }

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var overlayFade = ConfigureTimeline(new DoubleAnimation(0.0, 1.0, new Duration(TimeSpan.FromMilliseconds(130))) { EasingFunction = ease });
        overlay.BeginAnimation(UIElement.OpacityProperty, overlayFade, HandoffBehavior.SnapshotAndReplace);

        card.RenderTransformOrigin = new Point(0.5, 0.5);
        ScaleTransform scale;
        TranslateTransform translate;
        if (card.RenderTransform is TransformGroup existing
            && !existing.IsFrozen
            && existing.Children.Count == 2
            && existing.Children[0] is ScaleTransform s && !s.IsFrozen
            && existing.Children[1] is TranslateTransform t && !t.IsFrozen)
        {
            scale = s;
            translate = t;
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            translate.BeginAnimation(TranslateTransform.YProperty, null);
            scale.ScaleX = 0.97;
            scale.ScaleY = 0.97;
            translate.Y = 4.0;
        }
        else
        {
            scale = new ScaleTransform(0.97, 0.97);
            translate = new TranslateTransform(0.0, 4.0);
            var group = new TransformGroup();
            group.Children.Add(scale);
            group.Children.Add(translate);
            card.RenderTransform = group;
        }

        var cardDur = new Duration(TimeSpan.FromMilliseconds(150));
        var scaleX = ConfigureTimeline(new DoubleAnimation(0.97, 1.0, cardDur) { EasingFunction = ease });
        var scaleY = ConfigureTimeline(new DoubleAnimation(0.97, 1.0, cardDur) { EasingFunction = ease });
        var slideY = ConfigureTimeline(new DoubleAnimation(4.0, 0.0, cardDur) { EasingFunction = ease });

        scale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleX, HandoffBehavior.SnapshotAndReplace);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleY, HandoffBehavior.SnapshotAndReplace);
        translate.BeginAnimation(TranslateTransform.YProperty, slideY, HandoffBehavior.SnapshotAndReplace);
    }

    /// <summary>
    /// Toast ve işlem sonrası şerit için 160 ms fade + 6 px yukarı süzülme.
    /// </summary>
    public static void AnimateSlideUpFadeIn(
        UIElement target,
        int durationMs = 160,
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

        var translate = target.RenderTransform as TranslateTransform;
        if (translate is null || translate.IsFrozen)
        {
            translate = new TranslateTransform(0, 6.0);
            target.RenderTransform = translate;
        }

        var dur = new Duration(TimeSpan.FromMilliseconds(durationMs));
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var fade = ConfigureTimeline(new DoubleAnimation(0.0, 1.0, dur) { EasingFunction = ease });
        var slide = ConfigureTimeline(new DoubleAnimation(6.0, 0.0, dur) { EasingFunction = ease });

        target.BeginAnimation(UIElement.OpacityProperty, fade, HandoffBehavior.SnapshotAndReplace);
        translate.BeginAnimation(TranslateTransform.YProperty, slide, HandoffBehavior.SnapshotAndReplace);
    }

    /// <summary>
    /// Tarama bitiminde Son Tarama satırında kısa renk vurgusu (650 ms -> normal renge sönüm).
    /// </summary>
    public static void AnimateTextHighlightPulse(
        TextBlock target,
        Color highlightColor,
        Color restColor,
        bool? clientAreaAnimationOverride = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (!ShouldAnimate(clientAreaAnimationOverride))
            return;

        var brush = new SolidColorBrush(highlightColor);
        target.Foreground = brush;

        var anim = ConfigureTimeline(new ColorAnimation(highlightColor, restColor, new Duration(TimeSpan.FromMilliseconds(650)))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
        brush.BeginAnimation(SolidColorBrush.ColorProperty, anim, HandoffBehavior.SnapshotAndReplace);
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

    /// <summary>
    /// Açılış taramasına tam paralel (900 ms toplam, 0 ms yapay bekleme, 120 fps) vektör logo giriş ve silikleşme efekti.
    /// Aşama 1: 260 ms fade-in + Scale 0.92 -> 1.0, 360 ms tutma.
    /// Aşama 2: 280 ms fade-out (Opacity 1.0 -> 0.0) + Scale 1.0 -> 1.03, bitince Visibility.Collapsed.
    /// </summary>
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

        overlay.Visibility = Visibility.Visible;
        overlay.Opacity = 1.0;
        overlay.IsHitTestVisible = false;

        logoElement.RenderTransformOrigin = new Point(0.5, 0.5);
        var scale = new ScaleTransform(0.92, 0.92);
        logoElement.RenderTransform = scale;
        logoElement.Opacity = 0.0;

        var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
        var easeInOut = new CubicEase { EasingMode = EasingMode.EaseInOut };

        var fadeInAndHold = ConfigureTimeline(new DoubleAnimationUsingKeyFrames());
        fadeInAndHold.KeyFrames.Add(new EasingDoubleKeyFrame(
            1.0,
            KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(LogoIntroFadeInMs)),
            easeOut));
        fadeInAndHold.KeyFrames.Add(new DiscreteDoubleKeyFrame(
            1.0,
            KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(LogoIntroFadeInMs + LogoIntroHoldMs))));

        var scaleInDur = new Duration(TimeSpan.FromMilliseconds(LogoIntroFadeInMs));
        var scaleInX = ConfigureTimeline(new DoubleAnimation(0.92, 1.0, scaleInDur) { EasingFunction = easeOut });
        var scaleInY = ConfigureTimeline(new DoubleAnimation(0.92, 1.0, scaleInDur) { EasingFunction = easeOut });

        fadeInAndHold.Completed += (_, _) =>
        {
            overlay.IsHitTestVisible = false;
            var fadeOutDur = new Duration(TimeSpan.FromMilliseconds(LogoIntroFadeOutMs));
            var overlayFadeOut = ConfigureTimeline(new DoubleAnimation(1.0, 0.0, fadeOutDur) { EasingFunction = easeInOut });
            var scaleOutX = ConfigureTimeline(new DoubleAnimation(1.0, 1.03, fadeOutDur) { EasingFunction = easeOut });
            var scaleOutY = ConfigureTimeline(new DoubleAnimation(1.0, 1.03, fadeOutDur) { EasingFunction = easeOut });

            overlayFadeOut.Completed += (_, _) =>
            {
                overlay.BeginAnimation(UIElement.OpacityProperty, null);
                overlay.Opacity = 0.0;
                overlay.Visibility = Visibility.Collapsed;
                logoElement.BeginAnimation(UIElement.OpacityProperty, null);
                logoElement.Opacity = 0.0;
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                scale.ScaleX = 1.0;
                scale.ScaleY = 1.0;
                onCompleted?.Invoke();
            };

            scale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleOutX, HandoffBehavior.SnapshotAndReplace);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleOutY, HandoffBehavior.SnapshotAndReplace);
            overlay.BeginAnimation(UIElement.OpacityProperty, overlayFadeOut, HandoffBehavior.SnapshotAndReplace);
        };

        scale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleInX, HandoffBehavior.SnapshotAndReplace);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleInY, HandoffBehavior.SnapshotAndReplace);
        logoElement.BeginAnimation(UIElement.OpacityProperty, fadeInAndHold, HandoffBehavior.SnapshotAndReplace);
    }
}
