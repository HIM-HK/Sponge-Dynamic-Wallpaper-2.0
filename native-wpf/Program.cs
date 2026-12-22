using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SpongeDynamicWallpaper
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            // Stay DPI-unaware: on Windows 11 24H2 a layered Progman child loses its
            // MCI video child when the process is DPI-aware.
            bool created;
            using (var mutex = new System.Threading.Mutex(true, "SpongeDynamicWallpaper2.0", out created))
            {
                if (!created)
                {
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new WallpaperApplication());
            }
        }
    }

    internal enum WallpaperFillMode
    {
        Zoom,
        Fill,
        Stretch,
        Center
    }

    internal sealed class WallpaperApplication : ApplicationContext
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "海绵动态壁纸2.0";
        private readonly string _configDirectory;
        private readonly string _configPath;
        private readonly string _fillPath;
        private readonly WallpaperWindow _window;
        private readonly NotifyIcon _tray;
        private readonly ToolStripMenuItem _pauseItem;
        private readonly ToolStripMenuItem _startupItem;
        private readonly ToolStripMenuItem _fillItem;
        private readonly ContextMenuStrip _menu;
        private LowLevelMouseHook _desktopRightClickHook;
        private bool _paused;

        public WallpaperApplication()
        {
            _configDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "海绵动态壁纸2.0");
            _configPath = Path.Combine(_configDirectory, "wallpaper.txt");
            _fillPath = Path.Combine(_configDirectory, "fill.txt");

            _window = new WallpaperWindow();
            _window.Show();
            _pauseItem = new ToolStripMenuItem("暂停播放", null, delegate
            {
                _paused = !_paused;
                _pauseItem.Text = _paused ? "继续播放" : "暂停播放";
                _window.SetPaused(_paused);
            });

            _startupItem = new ToolStripMenuItem("开机启动")
            {
                CheckOnClick = true,
                Checked = StartupEnabled()
            };
            _startupItem.CheckedChanged += delegate
            {
                SetStartup(_startupItem.Checked);
            };

            _fillItem = new ToolStripMenuItem("视频填充");
            AddFillOption("缩放适应", WallpaperFillMode.Zoom, false);
            AddFillOption("裁剪填充", WallpaperFillMode.Fill, false);
            AddFillOption("拉伸填充", WallpaperFillMode.Stretch, false);
            AddFillOption("居中原始", WallpaperFillMode.Center, false);

            var initialFill = LoadFillMode();
            _window.SetFill(initialFill);
            foreach (ToolStripMenuItem item in _fillItem.DropDownItems)
            {
                item.Checked = String.Equals(item.Text, GetFillName(initialFill), StringComparison.Ordinal);
            }

            var menu = new ContextMenuStrip();
            menu.Items.Add(new ToolStripMenuItem("选择动态壁纸…", null, delegate
            {
                ChooseWallpaper();
            }));
            menu.Items.Add(_pauseItem);
            menu.Items.Add(_fillItem);
            menu.Items.Add(_startupItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("退出", null, delegate
            {
                ExitThread();
            }));
            _menu = menu;

            _tray = new NotifyIcon
            {
                Text = "海绵动态壁纸2.0",
                Icon = SystemIcons.Application,
                ContextMenuStrip = menu,
                Visible = true
            };

            _desktopRightClickHook = new LowLevelMouseHook(delegate
            {
                if (NativeMethods.IsDesktopPoint(NativeMethods.GetCursorPosition()))
                {
                    _menu.BeginInvoke((MethodInvoker)delegate
                    {
                        var position = NativeMethods.GetCursorPosition();
                        _menu.Show(position.X, position.Y);
                    });
                    return true;
                }
                return false;
            });
            _desktopRightClickHook.Start();

            LoadInitialWallpaper();
            if (!File.Exists(_configPath))
            {
                _window.BeginInvoke((MethodInvoker)ChooseWallpaper);
            }
        }

        private void AddFillOption(string text, WallpaperFillMode mode, bool checkedState)
        {
            var item = new ToolStripMenuItem(text)
            {
                CheckOnClick = true,
                Checked = checkedState
            };
            item.Click += delegate
            {
                foreach (ToolStripMenuItem sibling in _fillItem.DropDownItems)
                {
                    sibling.Checked = ReferenceEquals(sibling, item);
                }
                _window.SetFill(mode);
                SaveFillMode(mode);
            };
            _fillItem.DropDownItems.Add(item);
        }

        private WallpaperFillMode LoadFillMode()
        {
            if (!File.Exists(_fillPath))
            {
                return WallpaperFillMode.Fill;
            }

            WallpaperFillMode mode;
            var value = File.ReadAllText(_fillPath).Trim();
            if (Enum.TryParse(value, true, out mode))
            {
                return mode;
            }
            return WallpaperFillMode.Fill;
        }

        private void SaveFillMode(WallpaperFillMode mode)
        {
            Directory.CreateDirectory(_configDirectory);
            File.WriteAllText(_fillPath, mode.ToString());
        }

        private static string GetFillName(WallpaperFillMode mode)
        {
            switch (mode)
            {
                case WallpaperFillMode.Zoom:
                    return "缩放适应";
                case WallpaperFillMode.Stretch:
                    return "拉伸填充";
                case WallpaperFillMode.Center:
                    return "居中原始";
                default:
                    return "裁剪填充";
            }
        }

        private void LoadInitialWallpaper()
        {
            if (!File.Exists(_configPath))
            {
                return;
            }

            var path = File.ReadAllText(_configPath).Trim();
            if (File.Exists(path))
            {
                _window.SetWallpaper(path);
            }
        }

        private void ChooseWallpaper()
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "选择动态壁纸";
                dialog.Filter = "动态壁纸|*.mp4;*.wmv;*.avi;*.mov;*.gif;*.bmp;*.jpg;*.jpeg;*.png|视频|*.mp4;*.wmv;*.avi;*.mov|GIF 动画|*.gif|图片|*.bmp;*.jpg;*.jpeg;*.png";
                dialog.CheckFileExists = true;
                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                var loaded = _window.SetWallpaper(dialog.FileName);
                _paused = false;
                _pauseItem.Text = "暂停播放";
                if (!loaded)
                {
                    return;
                }

                Directory.CreateDirectory(_configDirectory);
                File.WriteAllText(_configPath, dialog.FileName);
            }
        }

        protected override void ExitThreadCore()
        {
            if (_desktopRightClickHook != null)
            {
                _desktopRightClickHook.Dispose();
                _desktopRightClickHook = null;
            }
            _window.Close();
            _tray.Visible = false;
            _tray.Dispose();
            base.ExitThreadCore();
        }

        private static bool StartupEnabled()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
            {
                return key != null && key.GetValue(RunValueName) != null;
            }
        }

        private static void SetStartup(bool enabled)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
            {
                if (enabled)
                {
                    var executable = System.Reflection.Assembly.GetExecutingAssembly().Location;
                    key.SetValue(RunValueName, "\"" + executable + "\"");
                }
                else
                {
                    key.DeleteValue(RunValueName, false);
                }
            }
        }
    }

    internal sealed class WallpaperWindow : Form
    {
        private readonly PictureBox _picture;
        private string _videoAlias;
        private string _activeVideoPath;
        private bool _imageAnimating;
        private bool _paused;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle = (cp.ExStyle & ~NativeMethods.WsExAppWindow)
                    | NativeMethods.WsExToolWindow
                    | NativeMethods.WsExNoActivate
                    | NativeMethods.WsExLayered;
                return cp;
            }
        }

        public WallpaperWindow()
        {
            Text = "海绵动态壁纸2.0";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Bounds = SystemInformation.VirtualScreen;
            BackColor = Color.Black;
            TopMost = false;

            _picture = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Black
            };
            Controls.Add(_picture);
            Load += delegate
            {
                NativeMethods.AttachToDesktop(Handle);
            };
            FormClosed += delegate
            {
                CloseMedia();
            };
        }

        public void SetFill(WallpaperFillMode mode)
        {
            switch (mode)
            {
                case WallpaperFillMode.Zoom:
                    _picture.SizeMode = PictureBoxSizeMode.Zoom;
                    break;
                case WallpaperFillMode.Fill:
                    _picture.SizeMode = PictureBoxSizeMode.StretchImage;
                    break;
                case WallpaperFillMode.Stretch:
                    _picture.SizeMode = PictureBoxSizeMode.StretchImage;
                    break;
                case WallpaperFillMode.Center:
                    _picture.SizeMode = PictureBoxSizeMode.CenterImage;
                    break;
            }
            if (_picture.Image != null)
            {
                Refresh();
            }
        }

        public bool SetWallpaper(string path)
        {
            CloseMedia();
            if (!File.Exists(path))
            {
                return false;
            }

            var extension = Path.GetExtension(path);
            if (IsImage(extension))
            {
                try
                {
                    _picture.Visible = true;
                    _picture.Image = Image.FromFile(path);
                    StartImageAnimation();
                    Refresh();
                    return true;
                }
                catch
                {
                    StopImageAnimation();
                    _picture.Visible = false;
                    if (_picture.Image != null)
                    {
                        _picture.Image.Dispose();
                        _picture.Image = null;
                    }
                    MessageBox.Show("无法读取所选壁纸文件。\n" + path, "海绵动态壁纸2.0",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            }

            _picture.Visible = false;
            var playbackPath = PrepareVideoForWallpaper(path);
            if (!File.Exists(playbackPath))
            {
                return false;
            }

            var alias = "sponge_wallpaper_" + Guid.NewGuid().ToString("N");
            int errorCode;
            if (!MciSend(
                    "open \"" + playbackPath.Replace("\"", "\"\"") + "\" alias " + alias +
                    " style child parent " + Handle.ToInt32(),
                    out errorCode)
                || !MciSend(
                    "put " + alias + " window at 0 0 " +
                    NativeMethods.DesktopWidth + " " + NativeMethods.DesktopHeight,
                    out errorCode)
                || !MciSend("play " + alias + " repeat", out errorCode))
            {
                NativeMethods.MciSendString("close " + alias, null, 0, IntPtr.Zero);
                MessageBox.Show("无法播放所选壁纸文件。\n" + path + "\n\n" + MciErrorText(errorCode),
                    "海绵动态壁纸2.0", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            _videoAlias = alias;
            _activeVideoPath = playbackPath;
            return true;
        }

        public void SetPaused(bool paused)
        {
            _paused = paused;
            if (!String.IsNullOrEmpty(_videoAlias))
            {
                int errorCode;
                MciSend((paused ? "pause " : "resume ") + _videoAlias, out errorCode);
                return;
            }

            if (_picture.Image == null)
            {
                return;
            }

            if (paused)
            {
                StopImageAnimation();
            }
            else
            {
                StartImageAnimation();
            }
        }

        private static bool MciSend(string command, out int errorCode)
        {
            errorCode = NativeMethods.MciSendString(command, null, 0, IntPtr.Zero);
            return errorCode == 0;
        }

        private static string PrepareVideoForWallpaper(string sourcePath)
        {
            if (String.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            {
                return sourcePath;
            }

            var cacheDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "海绵动态壁纸2.0",
                "optimized");

            try
            {
                Directory.CreateDirectory(cacheDirectory);
                var sourceInfo = new FileInfo(sourcePath);
                var fingerprint = sourcePath + "|" + sourceInfo.Length + "|" +
                    sourceInfo.LastWriteTimeUtc.Ticks;
                string hash;
                using (var sha256 = System.Security.Cryptography.SHA256.Create())
                {
                    var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(fingerprint));
                    var builder = new StringBuilder(32);
                    foreach (var value in bytes)
                    {
                        builder.Append(value.ToString("x2"));
                    }
                    hash = builder.ToString();
                }
                var optimizedPath = Path.Combine(cacheDirectory, hash.Substring(0, 16) + ".mp4");
                if (File.Exists(optimizedPath))
                {
                    return optimizedPath;
                }

                var ffmpeg = FindFfmpeg();
                if (String.IsNullOrEmpty(ffmpeg))
                {
                    return sourcePath;
                }

                var start = new ProcessStartInfo
                {
                    FileName = ffmpeg,
                    Arguments =
                        "-y -i \"" + sourcePath.Replace("\"", "\"\"") +
                        "\" -vf \"fps=30,scale=w='min(iw,1920)':h='min(ih,1080)':force_original_aspect_ratio=decrease\" " +
                        "-c:v libx264 -preset ultrafast -crf 26 -pix_fmt yuv420p -an \"" +
                        optimizedPath.Replace("\"", "\"\"") + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (var process = Process.Start(start))
                {
                    if (process != null)
                    {
                        process.WaitForExit();
                        if (process.ExitCode == 0 && File.Exists(optimizedPath))
                        {
                            return optimizedPath;
                        }
                    }
                }
            }
            catch
            {
            }

            return sourcePath;
        }

        private static string FindFfmpeg()
        {
            foreach (var candidate in new[]
            {
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe")
            })
            {
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            try
            {
                var path = Environment.GetEnvironmentVariable("PATH");
                if (!String.IsNullOrEmpty(path))
                {
                    foreach (var directory in path.Split(';'))
                    {
                        var candidate = Path.Combine(directory.Trim(), "ffmpeg.exe");
                        if (File.Exists(candidate))
                        {
                            return candidate;
                        }
                    }
                }
            }
            catch
            {
            }

            return null;
        }

        private static string MciErrorText(int errorCode)
        {
            var buffer = new StringBuilder(256);
            if (NativeMethods.MciGetErrorString(errorCode, buffer, buffer.Capacity))
            {
                return buffer.ToString();
            }
            return "错误代码 " + errorCode;
        }

        private void StartImageAnimation()
        {
            if (_paused || _imageAnimating || _picture.Image == null)
            {
                return;
            }
            if (!ImageAnimator.CanAnimate(_picture.Image))
            {
                return;
            }
            _imageAnimating = true;
            ImageAnimator.Animate(_picture.Image, OnImageFrameChanged);
        }

        private void StopImageAnimation()
        {
            if (_picture.Image != null && _imageAnimating)
            {
                ImageAnimator.StopAnimate(_picture.Image, OnImageFrameChanged);
            }
            _imageAnimating = false;
        }

        private void OnImageFrameChanged(object sender, EventArgs e)
        {
            if (!IsHandleCreated || IsDisposed)
            {
                return;
            }
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (!IsDisposed)
                    {
                        _picture.Invalidate();
                    }
                });
            }
            catch (InvalidOperationException)
            {
            }
        }

        private static bool IsImage(string extension)
        {
            return String.Equals(extension, ".gif", StringComparison.OrdinalIgnoreCase)
                || String.Equals(extension, ".jpg", StringComparison.OrdinalIgnoreCase)
                || String.Equals(extension, ".jpeg", StringComparison.OrdinalIgnoreCase)
                || String.Equals(extension, ".png", StringComparison.OrdinalIgnoreCase)
                || String.Equals(extension, ".bmp", StringComparison.OrdinalIgnoreCase);
        }

        private void CloseMedia()
        {
            _paused = false;
            if (!String.IsNullOrEmpty(_videoAlias))
            {
                NativeMethods.MciSendString("close " + _videoAlias, null, 0, IntPtr.Zero);
                _videoAlias = null;
            }

            StopImageAnimation();
            if (_picture.Image != null)
            {
                _picture.Image.Dispose();
                _picture.Image = null;
            }
        }
    }

    internal sealed class LowLevelMouseHook : IDisposable
    {
        private const int WhMouseLl = 14;
        private const int WmRButtonDown = 0x0204;
        private readonly Func<bool> _onDesktopRightClick;
        private readonly HookProc _proc;
        private IntPtr _handle;

        private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

        public LowLevelMouseHook(Func<bool> onDesktopRightClick)
        {
            _onDesktopRightClick = onDesktopRightClick;
            _proc = HookCallback;
        }

        public void Start()
        {
            if (_handle != IntPtr.Zero)
            {
                return;
            }
            _handle = SetWindowsHookEx(WhMouseLl, _proc, IntPtr.Zero, 0);
        }

        private IntPtr HookCallback(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0 && wParam.ToInt32() == WmRButtonDown && _onDesktopRightClick())
            {
                return new IntPtr(1);
            }
            return CallNextHookEx(_handle, code, wParam, lParam);
        }

        public void Dispose()
        {
            if (_handle != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_handle);
                _handle = IntPtr.Zero;
            }
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);
    }

    internal static class NativeMethods
    {
        public static int DesktopWidth = 1920;
        public static int DesktopHeight = 1080;

        public const int WsExToolWindow = 0x00000080;
        public const int WsExAppWindow = 0x00040000;
        public const int WsExNoActivate = 0x08000000;
        public const int WsExLayered = 0x00080000;

        private const uint LwaAlpha = 0x00000002;

        private const int GwlStyle = -16;
        private const int GwlExStyle = -20;

        private const long WsChild = 0x40000000L;
        private const long WsVisible = 0x10000000L;
        private const long WsClipSiblings = 0x04000000L;
        private const long WsClipChildren = 0x02000000L;
        private const long WsPopup = 0x80000000L;
        private const long WsCaption = 0x00C00000L;
        private const long WsThickFrame = 0x00040000L;
        private const long WsMinimizeBox = 0x00020000L;
        private const long WsMaximizeBox = 0x00010000L;
        private const long WsSysMenu = 0x00080000L;

        private const uint SpawnWorkerW = 0x052C;
        private const uint SmtoNormal = 0x0000;

        private const uint SwpNoSize = 0x0001;
        private const uint SwpNoMove = 0x0002;
        private const uint SwpNoActivate = 0x0010;
        private const uint SwpFrameChanged = 0x0020;
        private const uint SwpShowWindow = 0x0040;

        private static readonly IntPtr HwndBottom = new IntPtr(1);

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        public static extern int mciSendString(
            string command,
            string returnString,
            int returnLength,
            IntPtr callback);

        public static int MciSendString(string command, string returnString, int returnLength, IntPtr callback)
        {
            return mciSendString(command, returnString, returnLength, callback);
        }

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        public static extern bool MciGetErrorString(
            int errorCode,
            StringBuilder errorText,
            int errorTextSize);

        public static Point GetCursorPosition()
        {
            POINT point;
            GetCursorPos(out point);
            return new Point(point.X, point.Y);
        }

        public static bool IsDesktopPoint(Point point)
        {
            var nativePoint = new POINT { X = point.X, Y = point.Y };
            var handle = WindowFromPoint(nativePoint);
            if (handle == IntPtr.Zero)
            {
                return true;
            }

            var name = new StringBuilder(256);
            GetClassName(handle, name, name.Capacity);
            var className = name.ToString();
            if (className == "Progman" || className == "WorkerW" || className == "SHELLDLL_DefView")
            {
                return true;
            }

            var parent = GetParent(handle);
            if (parent != IntPtr.Zero)
            {
                name = new StringBuilder(256);
                GetClassName(parent, name, name.Capacity);
                className = name.ToString();
                if (className == "Progman" || className == "WorkerW")
                {
                    return true;
                }
            }
            return false;
        }

        public static bool AttachToDesktop(IntPtr window)
        {
            var progman = FindWindow("Progman", null);
            if (progman == IntPtr.Zero)
            {
                return false;
            }

            IntPtr result;
            SendMessageTimeout(progman, SpawnWorkerW, new IntPtr(0xD), new IntPtr(0x1), SmtoNormal, 1000, out result);
            SendMessageTimeout(progman, SpawnWorkerW, IntPtr.Zero, IntPtr.Zero, SmtoNormal, 1000, out result);

            // Windows 11 24H2+ moved the wallpaper WorkerW into Progman and composites
            // Progman without a redirection bitmap. In that layout the wallpaper window
            // has to be layered and parented to Progman, directly below SHELLDLL_DefView.
            var shellView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            var workerW = FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
            if (shellView != IntPtr.Zero && workerW != IntPtr.Zero)
            {
                return AttachToProgman(window, progman, shellView, workerW);
            }

            // Classic layouts: the wallpaper lives in a top-level WorkerW behind the
            // window that hosts SHELLDLL_DefView.
            var classicWorkerW = FindClassicWorkerW();
            if (classicWorkerW != IntPtr.Zero)
            {
                return AttachToHost(window, classicWorkerW, IntPtr.Zero, false);
            }

            if (shellView == IntPtr.Zero)
            {
                EnumWindows(delegate(IntPtr topHandle, IntPtr lParam)
                {
                    shellView = FindWindowEx(topHandle, IntPtr.Zero, "SHELLDLL_DefView", null);
                    return shellView == IntPtr.Zero;
                }, IntPtr.Zero);
            }

            if (shellView != IntPtr.Zero && GetParent(shellView) == progman)
            {
                return AttachToProgman(window, progman, shellView, IntPtr.Zero);
            }

            return AttachToHost(window, progman, HwndBottom, false);
        }

        private static IntPtr FindClassicWorkerW()
        {
            IntPtr workerW = IntPtr.Zero;
            EnumWindows(delegate(IntPtr topHandle, IntPtr lParam)
            {
                if (FindWindowEx(topHandle, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
                {
                    workerW = FindWindowEx(IntPtr.Zero, topHandle, "WorkerW", null);
                    if (workerW != IntPtr.Zero)
                    {
                        return false;
                    }
                }
                return true;
            }, IntPtr.Zero);
            return workerW;
        }

        private static bool AttachToProgman(IntPtr window, IntPtr progman, IntPtr shellView, IntPtr workerW)
        {
            SetWallpaperStyles(window, true);
            SetLayeredWindowAttributes(window, 0, 255, LwaAlpha);

            SetParent(window, progman);

            RECT hostRect;
            if (!GetClientRect(progman, out hostRect))
            {
                return false;
            }

            DesktopWidth = hostRect.Right - hostRect.Left;
            DesktopHeight = hostRect.Bottom - hostRect.Top;

            SetWindowPos(window, shellView, 0, 0,
                DesktopWidth, DesktopHeight,
                SwpNoActivate | SwpFrameChanged | SwpShowWindow);

            if (workerW != IntPtr.Zero)
            {
                // Keep the static wallpaper WorkerW underneath the live wallpaper.
                SetWindowPos(workerW, HwndBottom, 0, 0, 0, 0,
                    SwpNoMove | SwpNoSize | SwpNoActivate);
            }

            return GetParent(window) == progman;
        }

        private static bool AttachToHost(IntPtr window, IntPtr host, IntPtr insertAfter, bool layered)
        {
            SetWallpaperStyles(window, layered);

            SetParent(window, host);

            RECT hostRect;
            if (!GetClientRect(host, out hostRect))
            {
                return false;
            }

            DesktopWidth = hostRect.Right - hostRect.Left;
            DesktopHeight = hostRect.Bottom - hostRect.Top;

            SetWindowPos(window, insertAfter, 0, 0,
                DesktopWidth, DesktopHeight,
                SwpNoActivate | SwpFrameChanged | SwpShowWindow);

            return GetParent(window) == host;
        }

        private static void SetWallpaperStyles(IntPtr window, bool layered)
        {
            var style = GetWindowLongPtr(window, GwlStyle).ToInt64();
            style &= ~(WsPopup | WsCaption | WsThickFrame | WsMinimizeBox | WsMaximizeBox | WsSysMenu);
            style |= WsChild | WsVisible | WsClipSiblings | WsClipChildren;
            SetWindowLongPtr(window, GwlStyle, new IntPtr(style));

            var exStyle = GetWindowLongPtr(window, GwlExStyle).ToInt64();
            exStyle = (exStyle & ~WsExAppWindow) | WsExToolWindow | WsExNoActivate;
            if (layered)
            {
                exStyle |= WsExLayered;
            }
            else
            {
                exStyle &= ~WsExLayered;
            }
            SetWindowLongPtr(window, GwlExStyle, new IntPtr(exStyle));
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr childAfter, string className, string windowTitle);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr SetParent(IntPtr child, IntPtr parent);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT point);

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(POINT point);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetParent(IntPtr child);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
        private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll")]
        private static extern bool SetLayeredWindowAttributes(
            IntPtr hWnd,
            uint colorKey,
            byte alpha,
            uint flags);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(
            IntPtr hWnd,
            IntPtr hWndInsertAfter,
            int x,
            int y,
            int width,
            int height,
            uint flags);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr window,
            uint message,
            IntPtr wParam,
            IntPtr lParam,
            uint flags,
            uint timeout,
            out IntPtr result);
    }
}
