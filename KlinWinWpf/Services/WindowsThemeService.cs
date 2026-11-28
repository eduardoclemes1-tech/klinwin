using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace KlinWin.Services;

public class FluentThemePalette
{
    public System.Windows.Media.Color Accent { get; init; }
    public System.Windows.Media.Color AccentHover { get; init; }
    public System.Windows.Media.Color HeaderBand { get; init; }
    public System.Windows.Media.Color BodyBand { get; init; }
    public System.Windows.Media.Color CardBg { get; init; }
    public System.Windows.Media.Color PanelBorder { get; init; }
}

public static class WindowsThemeService
{
    private const string DwmKeyPath = @"Software\Microsoft\Windows\DWM";

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public int AccentState;
        public int AccentFlags;
        public uint GradientColor;
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowCompositionAttributeData
    {
        public int Attribute;
        public IntPtr Data;
        public int SizeOfData;
    }

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public static System.Windows.Media.Color GetWindowsAccentColor()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(DwmKeyPath);
            if (key?.GetValue("AccentColor") is int intVal)
            {
                uint u = unchecked((uint)intVal);
                return System.Windows.Media.Color.FromRgb((byte)(u & 0xFF), (byte)((u >> 8) & 0xFF), (byte)((u >> 16) & 0xFF));
            }
        }
        catch { }
        return System.Windows.Media.Color.FromRgb(139, 92, 246);
    }

    private static System.Windows.Media.Color Mix(System.Windows.Media.Color a, System.Windows.Media.Color b, double ratio)
    {
        byte r = (byte)Math.Clamp(Math.Round(a.R * (1 - ratio) + b.R * ratio), 0, 255);
        byte g = (byte)Math.Clamp(Math.Round(a.G * (1 - ratio) + b.G * ratio), 0, 255);
        byte bl = (byte)Math.Clamp(Math.Round(a.B * (1 - ratio) + b.B * ratio), 0, 255);
        return System.Windows.Media.Color.FromRgb(r, g, bl);
    }

    public static FluentThemePalette BuildPalette(System.Windows.Media.Color systemAccent)
    {
        double lum = 0.299 * systemAccent.R + 0.587 * systemAccent.G + 0.114 * systemAccent.B;
        var accent = lum < 95 ? Mix(systemAccent, Colors.White, 0.28) : systemAccent;
        var accentHover = Mix(accent, Colors.White, 0.22);

        var headerBase = Mix(System.Windows.Media.Color.FromRgb(22, 20, 32), accent, 0.28);
        var bodyBase = Mix(System.Windows.Media.Color.FromRgb(16, 15, 22), accent, 0.08);
        var cardBase = Mix(System.Windows.Media.Color.FromRgb(28, 26, 38), accent, 0.10);
        var borderBase = Mix(System.Windows.Media.Color.FromRgb(75, 72, 94), accent, 0.32);

        return new FluentThemePalette
        {
            Accent = accent,
            AccentHover = accentHover,
            HeaderBand = System.Windows.Media.Color.FromArgb(228, headerBase.R, headerBase.G, headerBase.B),
            BodyBand = System.Windows.Media.Color.FromArgb(236, bodyBase.R, bodyBase.G, bodyBase.B),
            CardBg = System.Windows.Media.Color.FromArgb(148, cardBase.R, cardBase.G, cardBase.B),
            PanelBorder = System.Windows.Media.Color.FromArgb(185, borderBase.R, borderBase.G, borderBase.B)
        };
    }

    public static void SetAcrylicBlur(Window window)
    {
        try
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;

            int dark = 1;
            DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));

            int squareCorners = 1;
            DwmSetWindowAttribute(hwnd, 33, ref squareCorners, sizeof(int));

            var accent = new AccentPolicy
            {
                AccentState = 4, // ACCENT_ENABLE_ACRYLICBLURBEHIND
                AccentFlags = 2,
                GradientColor = 0x01101018u
            };
            int size = Marshal.SizeOf(accent);
            IntPtr ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(accent, ptr, false);
                var data = new WindowCompositionAttributeData
                {
                    Attribute = 19,
                    SizeOfData = size,
                    Data = ptr
                };
                SetWindowCompositionAttribute(hwnd, ref data);
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }
        catch { }
    }

    public static ImageSource CreateWindowIconSource()
    {
        using var bmp = new Bitmap(64, 64);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(System.Drawing.Color.Transparent);

            using var bg = new SolidBrush(System.Drawing.Color.FromArgb(245, 22, 20, 34));
            using var ring = new System.Drawing.Pen(System.Drawing.Color.FromArgb(235, 139, 92, 246), 3.6f);
            g.FillEllipse(bg, 4, 4, 56, 56);
            g.DrawEllipse(ring, 4, 4, 56, 56);

            // Escudo / janela limpa (4 quadrantes Fluent)
            using var tileWhite = new SolidBrush(System.Drawing.Color.FromArgb(240, 244, 244, 248));
            using var tileAccent = new SolidBrush(System.Drawing.Color.FromArgb(245, 16, 185, 129));
            g.FillRectangle(tileWhite, 19, 19, 11, 11);
            g.FillRectangle(tileAccent, 34, 19, 11, 11);
            g.FillRectangle(tileWhite, 19, 34, 11, 11);
            g.FillRectangle(tileWhite, 34, 34, 11, 11);
        }

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            var src = Imaging.CreateBitmapSourceFromHIcon(hIcon, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(64, 64));
            src.Freeze();
            return src;
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }
}
