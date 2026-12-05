using System;
using System.Windows;

namespace MiniTimer.Views;

internal static class ScreenUtil
{
    /// <summary>保存位置が現在の画面外（モニタ取り外し等）なら主モニタ内に戻す。</summary>
    public static (double left, double top) Clamp(double? left, double? top, double width, double height)
    {
        var wa = SystemParameters.WorkArea;
        if (left is not double l || top is not double t || double.IsNaN(l) || double.IsNaN(t))
            return (wa.Left + 80, wa.Top + 80);

        var vs = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        var r = new Rect(l, t, Math.Max(1, width), Math.Max(1, height));
        var inter = Rect.Intersect(vs, r);
        if (inter.IsEmpty || inter.Width < 40 || inter.Height < 20)
            return (wa.Left + 80, wa.Top + 80);
        return (l, t);
    }
}
