using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace DesktopAssistant.Services;

public static class IconService
{
    public static System.Drawing.Icon CreateAppIcon()
    {
        int size = 32;
        using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        // 背景圆角矩形 - 暖橙色
        using var bgBrush = new SolidBrush(Color.FromArgb(255, 80, 50));
        var rect = new Rectangle(2, 2, size - 4, size - 4);
        g.FillEllipse(bgBrush, rect);

        // 白色文件夹符号
        using var pen = new Pen(Color.White, 2f);
        // 文件夹顶部
        g.DrawLine(pen, 8, 10, 14, 10);
        g.DrawLine(pen, 14, 10, 14, 16);
        g.DrawLine(pen, 14, 16, 8, 16);
        g.DrawLine(pen, 8, 16, 8, 10);
        // 文件夹身体
        g.DrawLine(pen, 8, 16, 8, 22);
        g.DrawLine(pen, 8, 22, 24, 22);
        g.DrawLine(pen, 24, 22, 24, 12);
        g.DrawLine(pen, 24, 12, 16, 12);
        g.DrawLine(pen, 16, 12, 14, 10);

        IntPtr hIcon = bmp.GetHicon();
        return System.Drawing.Icon.FromHandle(hIcon);
    }

    public static System.Drawing.Icon GetDefaultIcon()
    {
        try
        {
            return CreateAppIcon();
        }
        catch
        {
            // fallback to system icon
            return System.Drawing.SystemIcons.Application;
        }
    }
}
