using System;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace OpenSpritpreise.CustomControls;

/// <summary>
/// Drives the loading ring: rotates a fixed-size container around its own
/// center (RenderTransformOrigin 50%/50% in XAML) on a DispatcherTimer.
/// Background: rotating the dashed Ellipse itself never worked reliably in
/// this collapsed-to-visible overlay — the Shape stayed unarranged (Bounds
/// 0,0,0,0, measured 2026-12-10) and revolved around an off-center pivot on
/// desktop and Android. The container Border is arranged normally, so rotating
/// it keeps the ring in place. Avalonia 12.2.1 ships no ProgressRing control.
/// </summary>
public static class SpinnerRing
{
    /// <summary>Rotation period in milliseconds.</summary>
    public const double RotationPeriodMs = 1200.0;

    private const double TickIntervalMs = 33.0;

    /// <summary>
    /// Starts rotating <paramref name="box"/> while it is visible; stops when
    /// it leaves the visual tree. Call once from the view constructor.
    /// </summary>
    public static void Attach(Border box)
    {
        var stopwatch = new Stopwatch();
        var rotate = new RotateTransform();
        box.RenderTransform = rotate;

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(TickIntervalMs) };
        timer.Tick += (_, _) =>
        {
            // While the ring is hidden (parent collapsed) the tick is skipped;
            // the phase of an indeterminate spinner does not matter.
            if (!box.IsVisible) return;

            rotate.Angle = stopwatch.Elapsed.TotalMilliseconds % RotationPeriodMs
                           / RotationPeriodMs * 360.0;
        };

        box.Loaded += (_, _) =>
        {
            stopwatch.Restart();
            timer.Start();
        };
        box.Unloaded += (_, _) =>
        {
            timer.Stop();
            stopwatch.Reset();
        };
    }
}