using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SpongeDynamicWallpaper
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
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

    internal sealed class WallpaperApplication : ApplicationContext
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "海绵动态壁纸2.0";
        private readonly string _configDirectory;
        private readonly string _configPath;
        private readonly WallpaperWindow _window;
        private readonly NotifyIcon _tray;
        private readonly ToolStripMenuItem _pauseItem;
        private readonly ToolStripMenuItem _startupItem;
        private bool _paused;

        public WallpaperApplication()
        {
            _configDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "海绵动态壁纸2.0");
            _configPath = Path.Combine(_configDirectory, "wallpaper.txt");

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

            var menu = new ContextMenuStrip();
            menu.Items.Add(new ToolStripMenuItem("选择动态壁纸…", null, delegate
            {
                ChooseWallpaper();
            }));
            menu.Items.Add(_pauseItem);
            menu.Items.Add(_startupItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("退出", null, delegate
            {
                ExitThread();
            }));

            _tray = new NotifyIcon
            {
                Text = "海绵动态壁纸2.0",
                Icon = SystemIcons.Application,
                ContextMenuStrip = menu,
                Visible = true
            };

            LoadInitialWallpaper();
            if (!File.Exists(_configPath))
            {
                _window.BeginInvoke((MethodInvoker)ChooseWallpaper);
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
                dialog.Filter = "动态壁纸|*.mp4;*.wmv;*.avi;*.mov;*.gif;*.jpg;*.jpeg;*.png|视频|*.mp4;*.wmv;*.avi;*.mov|GIF 动画|*.gif|图片|*.jpg;*.jpeg;*.png";
                dialog.CheckFileExists = true;
                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                _window.SetWallpaper(dialog.FileName);
                Directory.CreateDirectory(_configDirectory);
                File.WriteAllText(_configPath, dialog.FileName);
                _paused = false;
                _pauseItem.Text = "暂停播放";
            }
        }

        protected override void ExitThreadCore()
        {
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

        public void SetWallpaper(string path)
        {
            CloseMedia();
            if (!File.Exists(path))
            {
                return;
            }

            var extension = Path.GetExtension(path);
            if (IsImage(extension))
            {
                try
                {
                    _picture.Visible = true;
                    _picture.Image = Image.FromFile(path);
                    Refresh();
                }
                catch
                {
                    _picture.Visible = false;
                    _picture.Image = null;
                    MessageBox.Show("无法读取所选壁纸文件。\n" + path, "海绵动态壁纸2.0",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                return;
            }

            _picture.Visible = false;
            _videoAlias = "sponge_wallpaper_" + Guid.NewGuid().ToString("N");
            NativeMethods.MciSendString(
                "open \"" + path.Replace("\"", "\"\"") + "\" alias " + _videoAlias +
                " style child parent " + Handle.ToInt32(),
                null,
                0,
                IntPtr.Zero);
            NativeMethods.MciSendString(
                "put " + _videoAlias + " window at 0 0 " +
                Bounds.Width + " " + Bounds.Height,
                null,
                0,
                IntPtr.Zero);
            NativeMethods.MciSendString("play " + _videoAlias + " repeat", null, 0, IntPtr.Zero);
        }

        public void SetPaused(bool paused)
        {
            if (String.IsNullOrEmpty(_videoAlias))
            {
                return;
            }

            NativeMethods.MciSendString(
                paused ? "pause " + _videoAlias : "resume " + _videoAlias,
                null,
                0,
                IntPtr.Zero);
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
            if (!String.IsNullOrEmpty(_videoAlias))
            {
                NativeMethods.MciSendString("close " + _videoAlias, null, 0, IntPtr.Zero);
                _videoAlias = null;
            }

            if (_picture.Image != null)
            {
                _picture.Image.Dispose();
                _picture.Image = null;
            }
        }
    }

    internal static class NativeMethods
    {
        private const uint SpawnWorkerW = 0x052C;
        private const uint SmtoNormal = 0x0000;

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

        public static void AttachToDesktop(IntPtr window)
        {
            var progman = FindWindow("Progman", null);
            IntPtr result;
            SendMessageTimeout(progman, SpawnWorkerW, IntPtr.Zero, IntPtr.Zero, SmtoNormal, 1000, out result);

            IntPtr workerW = IntPtr.Zero;
            EnumWindows(delegate(IntPtr topHandle, IntPtr lParam)
            {
                var shellView = FindWindowEx(topHandle, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (shellView != IntPtr.Zero)
                {
                    workerW = GetParent(shellView);
                    if (workerW == IntPtr.Zero)
                    {
                        workerW = FindWindowEx(IntPtr.Zero, topHandle, "WorkerW", null);
                    }
                }
                return true;
            }, IntPtr.Zero);

            SetParent(window, workerW == IntPtr.Zero ? progman : workerW);
            SetWindowPos(window, IntPtr.Zero, 0, 0, 0, 0,
                SwpNomove | SwpNosize | SwpNozorder | SwpShowwindow);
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
        private static extern IntPtr GetParent(IntPtr child);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(
            IntPtr hWnd,
            IntPtr hWndInsertAfter,
            int x,
            int y,
            int width,
            int height,
            uint flags);

        private const uint SwpNomove = 0x0002;
        private const uint SwpNosize = 0x0001;
        private const uint SwpNozorder = 0x0004;
        private const uint SwpShowwindow = 0x0040;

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
