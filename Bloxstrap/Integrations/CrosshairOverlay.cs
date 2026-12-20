using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

using Bloxstrap.UI;

namespace Bloxstrap.Integrations
{
    /// <summary>
    /// Draws the crosshair on a click-through, topmost window centred over the
    /// Roblox client area. The window is only shown while Roblox is the
    /// foreground process so it never sits on top of other applications.
    /// </summary>
    public sealed class CrosshairOverlay : IDisposable
    {
        private const string LOG_IDENT = "CrosshairOverlay";

        private const int TextureSize = 128;
        private const double RuntimeScale = 1.0;

        private const int GWL_EXSTYLE = -20;
        private const long WS_EX_TRANSPARENT = 0x00000020L;
        private const long WS_EX_TOOLWINDOW = 0x00000080L;
        private const long WS_EX_LAYERED = 0x00080000L;
        private const long WS_EX_NOACTIVATE = 0x08000000L;

        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const uint SWP_HIDEWINDOW = 0x0080;

        private static readonly IntPtr HWND_TOPMOST = new(-1);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll")]
        private static extern bool ClientToScreen(IntPtr hWnd, ref POINT point);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hWnd);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr newValue);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

        private readonly int _processId;
        private readonly Window _window;
        private readonly DispatcherTimer _timer;

        private IntPtr _handle;
        private bool _started;
        private bool _shown;
        private bool _disposed;
        private int _lastX;
        private int _lastY;
        private int _lastSize;

        public CrosshairOverlay(int processId)
        {
            _processId = processId;

            var settings = App.Settings.Prop;

            var bitmap = CrosshairRenderer.Render(
                TextureSize,
                RuntimeScale,
                settings.CrosshairShape,
                settings.CrosshairColor,
                settings.CrosshairOutlineColor,
                settings.CrosshairSize,
                settings.CrosshairGap,
                settings.CrosshairThickness,
                settings.CrosshairOpacity,
                settings.CrosshairOutlineThickness);

            var image = new Image
            {
                Source = bitmap,
                Stretch = Stretch.Uniform,
                IsHitTestVisible = false
            };

            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);

            _window = new Window
            {
                Width = TextureSize,
                Height = TextureSize,
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ShowInTaskbar = false,
                Topmost = true,
                ResizeMode = ResizeMode.NoResize,
                IsHitTestVisible = false,
                ShowActivated = false,
                Focusable = false,
                FocusVisualStyle = null,
                Title = "LithstrapCrosshair",
                Left = -32000,
                Top = -32000,
                Content = image
            };

            _timer = new DispatcherTimer(DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(30)
            };

            _timer.Tick += (_, _) =>
            {
                try
                {
                    UpdatePosition();
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, "Crosshair overlay update failed");
                    App.Logger.WriteException(LOG_IDENT, ex);
                }
            };
        }

        public void Start()
        {
            if (_started || _disposed)
                return;

            try
            {
                _window.Show();
                _handle = new WindowInteropHelper(_window).Handle;

                long style = GetWindowLongPtr(_handle, GWL_EXSTYLE).ToInt64();
                style |= WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_LAYERED | WS_EX_NOACTIVATE;
                SetWindowLongPtr(_handle, GWL_EXSTYLE, new IntPtr(style));

                _started = true;
                UpdatePosition();
                _timer.Start();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Could not start crosshair overlay");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private void UpdatePosition()
        {
            if (_disposed || _handle == IntPtr.Zero)
                return;

            IntPtr foreground = GetForegroundWindow();

            if (foreground == IntPtr.Zero)
            {
                Hide();
                return;
            }

            GetWindowThreadProcessId(foreground, out uint processId);

            if (processId != _processId || !IsWindowVisible(foreground) || IsIconic(foreground))
            {
                Hide();
                return;
            }

            if (!GetClientRect(foreground, out RECT client))
            {
                Hide();
                return;
            }

            int width = client.Right - client.Left;
            int height = client.Bottom - client.Top;

            if (width < 32 || height < 32)
            {
                Hide();
                return;
            }

            POINT origin = default;

            if (!ClientToScreen(foreground, ref origin))
            {
                Hide();
                return;
            }

            int centerX = origin.X + width / 2;
            int centerY = origin.Y + height / 2;

            double dpiScale = Math.Max(1.0, GetDpiForWindow(_handle) / 96.0);
            int size = (int)Math.Round(TextureSize * dpiScale);
            int x = centerX - size / 2;
            int y = centerY - size / 2;

            if (_shown && x == _lastX && y == _lastY && size == _lastSize)
                return;

            bool moved = SetWindowPos(
                _handle,
                HWND_TOPMOST,
                x,
                y,
                size,
                size,
                SWP_NOACTIVATE | SWP_SHOWWINDOW);

            _shown = moved;
            _lastX = x;
            _lastY = y;
            _lastSize = size;
        }

        private void Hide()
        {
            if (!_shown)
                return;

            SetWindowPos(_handle, HWND_TOPMOST, 0, 0, 0, 0,
                SWP_NOACTIVATE | SWP_NOMOVE | SWP_NOSIZE | SWP_HIDEWINDOW);
            _shown = false;
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;

            try
            {
                if (_window.Dispatcher.CheckAccess())
                {
                    _timer.Stop();
                    _window.Close();
                }
                else
                {
                    _window.Dispatcher.Invoke(() =>
                    {
                        _timer.Stop();
                        _window.Close();
                    });
                }
            }
            catch
            {
            }

            GC.SuppressFinalize(this);
        }
    }
}
