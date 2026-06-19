using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace DesktopAssistant.Helpers;

public static class MagnetSnap
{
    private const int SnapDistance = 12;
    private const int GapBetweenWindows = 8;
    private static readonly List<WeakReference<Window>> _snapTargets = new();

    public static void RegisterWindow(Window window)
    {
        if (!_snapTargets.Any(w => w.TryGetTarget(out var t) && t == window))
            _snapTargets.Add(new WeakReference<Window>(window));
    }

    public static void UnregisterWindow(Window window)
    {
        _snapTargets.RemoveAll(w => !w.TryGetTarget(out var t) || t == window);
    }

    private static IEnumerable<Window> GetOthers(Window self)
    {
        foreach (var wr in _snapTargets)
            if (wr.TryGetTarget(out var w) && w != self && w.IsVisible)
                yield return w;
    }

    public static IEnumerable<Window> GetOtherWindows(Window self)
    {
        return GetOthers(self);
    }

    /// <summary>两阶段磁吸：先水平后垂直，确保水平和垂直可同时生效。</summary>
    public static (double Left, double Top) SnapTo(Window self, double currentLeft, double currentTop)
    {
        double left = currentLeft;
        double top = currentTop;
        double w = self.Width;
        double h = self.Height;
        double right = left + w;
        double bottom = top + h;

        var screenL = SystemParameters.WorkArea.Left;
        var screenT = SystemParameters.WorkArea.Top;
        var screenW = SystemParameters.WorkArea.Width;
        var screenH = SystemParameters.WorkArea.Height;
        double screenR = screenL + screenW;
        double screenB = screenT + screenH;

        // ── 第一阶段：水平（左/右）吸附 ──
        if (Abs(left - screenL) < SnapDistance) left = screenL;
        else if (Abs(right - screenR) < SnapDistance) left = screenR - w;

        foreach (var o in GetOthers(self))
        {
            double oL = o.Left;
            double oR = oL + o.Width;
            if (Abs(left - oR) < SnapDistance) left = oR + GapBetweenWindows;
            else if (Abs(right - oL) < SnapDistance) left = oL - w - GapBetweenWindows;
        }

        // 重新计算 right
        right = left + w;

        // ── 第二阶段：垂直（上/下）吸附 ──
        if (Abs(top - screenT) < SnapDistance) top = screenT;
        else if (Abs(bottom - screenB) < SnapDistance) top = screenB - h;

        foreach (var o in GetOthers(self))
        {
            double oT = o.Top;
            double oB = oT + o.Height;
            if (Abs(top - oB) < SnapDistance) top = oB + GapBetweenWindows;
            else if (Abs(bottom - oT) < SnapDistance) top = oT - h - GapBetweenWindows;
        }

        return (left, top);
    }

    private static double Abs(double value) => value < 0 ? -value : value;
}
