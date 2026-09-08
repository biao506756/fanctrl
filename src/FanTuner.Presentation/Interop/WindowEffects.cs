using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace FanTuner.Presentation.Interop;

/// <summary>
/// 窗口视觉效果 P/Invoke 封装。
/// 仅做视觉层（DWM/accent policy），不涉及任何硬件访问。
/// </summary>
internal static class WindowEffects
{
    private const int WCA_ACCENT_POLICY = 19;
    private const uint ACCENT_ENABLE_ACRYLICBLURBEHIND = 4;

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public uint AccentState;
        public uint AccentFlags;
        public uint GradientColor;
        public uint AnimationId;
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

    /// <summary>
    /// 为窗口启用背景亚克力模糊（Win10 1803+ / Win11）。
    /// 适用于 AllowsTransparency 的无框窗口（DWMWA_SYSTEMBACKDROP_TYPE 对分层窗口无效）。
    /// 失败时静默返回 false，调用方保持原有半透明背景即可正常显示。
    /// </summary>
    /// <param name="window">已创建 HWND 的窗口。</param>
    /// <param name="tintArgb">模糊层着色，AARRGGBB。</param>
    public static bool TryEnableAcrylicBlur(Window window, uint tintArgb)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero)
            {
                return false;
            }

            var accent = new AccentPolicy
            {
                AccentState = ACCENT_ENABLE_ACRYLICBLURBEHIND,
                GradientColor = tintArgb
            };

            var data = new WindowCompositionAttributeData
            {
                Attribute = WCA_ACCENT_POLICY,
                Data = Marshal.AllocHGlobal(Marshal.SizeOf<AccentPolicy>()),
                SizeOfData = Marshal.SizeOf<AccentPolicy>()
            };

            try
            {
                Marshal.StructureToPtr(accent, data.Data, false);
                return SetWindowCompositionAttribute(hwnd, ref data) == 0;
            }
            finally
            {
                Marshal.FreeHGlobal(data.Data);
            }
        }
        catch
        {
            return false;
        }
    }
}
