using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Zachet
{
    public partial class Planner
    {
        [DllImport("dwmapi.dll", ExactSpelling=true)]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("user32.dll", ExactSpelling=true)]
        static extern IntPtr SendMessageW(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", ExactSpelling=true)]
        static extern bool RedrawWindow(IntPtr hwnd, IntPtr rect, IntPtr region, uint flags);

        static void RefreshFrame(Window window, IntPtr handle)
        {
            if (!window.IsVisible || new WindowInteropHelper(window).Handle != handle) return;
            const uint WM_NCACTIVATE = 0x0086;
            const uint RDW_INVALIDATE = 1, RDW_FRAME = 0x400, RDW_UPDATENOW = 0x100;
            // Update only the caption appearance. Keyboard focus stays with the current control.
            if (window.IsActive)
                SendMessageW(handle, WM_NCACTIVATE, IntPtr.Zero, IntPtr.Zero);
            SendMessageW(handle, WM_NCACTIVATE, window.IsActive ? new IntPtr(1) : IntPtr.Zero, IntPtr.Zero);
            RedrawWindow(handle, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_FRAME | RDW_UPDATENOW);
        }

        static int CaptionColor(string token)
        {
            var c=((SolidColorBrush)Paint(token)).Color;
            return c.R | (c.G << 8) | (c.B << 16);
        }

        static void ApplyCaption(Window window)
        {
            var handle=new WindowInteropHelper(window).Handle;
            if(handle==IntPtr.Zero || SystemParameters.HighContrast) return;

            int mode=dark ? 1 : 0;
            // Windows 10 used attribute 19 before build 18985.
            int attr=OperatingSystem.IsWindowsVersionAtLeast(10,0,18985) ? 20 : 19;
            DwmSetWindowAttribute(handle,attr,ref mode,sizeof(int));
            if(OperatingSystem.IsWindowsVersionAtLeast(10,0,22000))
            {
                int background=CaptionColor(White);
                int foreground=CaptionColor(Ink);
                DwmSetWindowAttribute(handle,35,ref background,sizeof(int));
                DwmSetWindowAttribute(handle,36,ref foreground,sizeof(int));
            }
            if(window.IsVisible)
                window.Dispatcher.InvokeAsync(() => RefreshFrame(window,handle),
                    System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }
}
