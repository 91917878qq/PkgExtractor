using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace PkgExtractor;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // Brushes are created in code (see ApplyTheme) so they stay mutable —
        // a brush declared in XAML with Color="{StaticResource ...}" is frozen
        // by the parser and can never be recoloured at runtime.
        ApplyTheme(ThemeStore.Load());

        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
                ShowFatal(ex);
        };
    }

    /// <summary>
    /// Recolours every themed brush in place. The brushes are created here (not in
    /// XAML) and are shared instances referenced with DynamicResource, so mutating
    /// .Color repaints the whole application without rebuilding any window.
    /// </summary>
    public static void ApplyTheme(bool dark)
    {
        var c = dark
            ? new Palette(
                Bg: "#FF000000", Surface: "#FF1C1C1E", Surface2: "#FF2C2C2E",
                Border: "#54848488", Accent: "#FF0A84FF", Accent2: "#FF30D158",
                Text: "#FFFFFFFF", TextDim: "#99EBEBF5", TextFaint: "#5CEBEBF5",
                Danger: "#FFFF453A", Ok: "#FF30D158",
                Fill: "#2E787880", Hairline: "#3D545458",
                OnAccent: "#FFFFFFFF", CapHover: "#14FFFFFF", RowHover: "#14FFFFFF",
                RowSelect: "#330A84FF", Thumb: "#40FFFFFF")
            : new Palette(
                Bg: "#FFF2F2F7", Surface: "#FFFFFFFF", Surface2: "#FFF7F7FA",
                Border: "#4D3C3C43", Accent: "#FF007AFF", Accent2: "#FF34C759",
                Text: "#FF000000", TextDim: "#993C3C43", TextFaint: "#663C3C43",
                Danger: "#FFFF3B30", Ok: "#FF34C759",
                Fill: "#1F787880", Hairline: "#293C3C43",
                OnAccent: "#FFFFFFFF", CapHover: "#0F000000", RowHover: "#0F000000",
                RowSelect: "#1F007AFF", Thumb: "#33000000");

        Set("B.Bg", c.Bg); Set("B.Surface", c.Surface); Set("B.Surface2", c.Surface2);
        Set("B.Border", c.Border); Set("B.Accent", c.Accent); Set("B.AccentGrad", c.Accent);
        Set("B.Accent2", c.Accent2); Set("B.Text", c.Text); Set("B.TextDim", c.TextDim);
        Set("B.TextFaint", c.TextFaint); Set("B.Danger", c.Danger); Set("B.Ok", c.Ok);
        Set("B.Fill", c.Fill); Set("B.Hairline", c.Hairline);
        Set("B.OnAccent", c.OnAccent); Set("B.CapHover", c.CapHover);
        Set("B.CapCloseHover", "#FFE5484D");
        Set("B.RowHover", c.RowHover); Set("B.RowSelect", c.RowSelect);
        Set("B.Thumb", c.Thumb);

        IsDark = dark;
    }

    public static bool IsDark { get; private set; }

    private static void Set(string key, string hex)
    {
        var res = Current?.Resources;
        if (res is null) return;

        var color = (Color)ColorConverter.ConvertFromString(hex);

        if (res[key] is SolidColorBrush brush && !brush.IsFrozen)
        {
            brush.Color = color;
            return;
        }

        // First run (or a frozen leftover): install a fresh mutable brush.
        // DynamicResource lookups pick it up immediately.
        res[key] = new SolidColorBrush(color);
    }

    private readonly record struct Palette(
        string Bg, string Surface, string Surface2, string Border, string Accent,
        string Accent2, string Text, string TextDim, string TextFaint, string Danger,
        string Ok, string Fill, string Hairline, string OnAccent, string CapHover,
        string RowHover, string RowSelect, string Thumb);

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        ShowFatal(e.Exception);
        e.Handled = true;
    }

    private static void ShowFatal(Exception ex)
    {
        try
        {
            var log = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "PkgExtractor-crash.log");
            System.IO.File.AppendAllText(log, $"[{DateTime.Now:O}] {ex}\r\n\r\n");
        }
        catch
        {
            // logging is best-effort
        }

        MessageBox.Show(
            ex.ToString(),
            "PKG Extractor — 未处理的异常",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }
}

/// <summary>Remembers the light/dark choice across runs.</summary>
internal static class ThemeStore
{
    private static string Path =>
        System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "PkgExtractor", "theme.txt");

    /// <summary>Reads the saved preference, or follows the OS when unset.</summary>
    public static bool Load()
    {
        try
        {
            if (System.IO.File.Exists(Path))
            {
                var text = System.IO.File.ReadAllText(Path).Trim();
                if (text.Equals("dark", StringComparison.OrdinalIgnoreCase)) return true;
                if (text.Equals("light", StringComparison.OrdinalIgnoreCase)) return false;
            }
        }
        catch
        {
            // fall through to the OS default
        }

        return SystemUsesDarkMode();
    }

    public static void Save(bool dark)
    {
        try
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            System.IO.File.WriteAllText(Path, dark ? "dark" : "light");
        }
        catch
        {
            // preference is best-effort
        }
    }

    private static bool SystemUsesDarkMode()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        catch
        {
            return false;
        }
    }
}
