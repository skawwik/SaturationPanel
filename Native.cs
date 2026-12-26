using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace SaturationPanel
{
    internal static class Ui
    {
        public static float Scale = 1f;
        public static int P(float v) { return (int)Math.Round(v * Scale); }
        public static float F(float v) { return v * Scale; }
    }

    internal static class NativeMethods
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct MAGCOLOREFFECT
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 25)]
            public float[] transform;
        }

        [DllImport("Magnification.dll", SetLastError = true, EntryPoint = "MagInitialize")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MagInitializeNative();

        [DllImport("Magnification.dll", SetLastError = true, EntryPoint = "MagUninitialize")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MagUninitializeNative();

        [DllImport("Magnification.dll", SetLastError = true, EntryPoint = "MagSetFullscreenColorEffect")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MagSetFullscreenColorEffectNative(ref MAGCOLOREFFECT pEffect);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        private static bool magReady;

        public static bool InitMagnification()
        {
            try { magReady = MagInitializeNative(); }
            catch { magReady = false; }
            return magReady;
        }

        public static void ShutdownMagnification()
        {
            if (!magReady) return;
            try { MagUninitializeNative(); } catch { }
            magReady = false;
        }

        // Applies saturation (0..200 %) to the whole desktop using the Windows
        // Magnification API colour matrix. Rows are output channels, columns are input channels.
        public static bool ApplySaturation(int percent)
        {
            if (!magReady) return false;
            float s = Math.Max(0, Math.Min(200, percent)) / 100f;
            const float lr = 0.2126f, lg = 0.7152f, lb = 0.0722f;
            float inv = 1f - s;

            float[,] a = new float[5, 5];
            a[0, 0] = lr * inv + s; a[0, 1] = lg * inv;       a[0, 2] = lb * inv;
            a[1, 0] = lr * inv;     a[1, 1] = lg * inv + s;   a[1, 2] = lb * inv;
            a[2, 0] = lr * inv;     a[2, 1] = lg * inv;       a[2, 2] = lb * inv + s;
            a[3, 3] = 1f;
            a[4, 4] = 1f;

            MAGCOLOREFFECT effect = new MAGCOLOREFFECT();
            effect.transform = new float[25];
            // The API expects the transposed matrix (column-major-ish layout).
            for (int outCh = 0; outCh < 5; outCh++)
                for (int inCh = 0; inCh < 5; inCh++)
                    effect.transform[inCh * 5 + outCh] = a[outCh, inCh];

            try { return MagSetFullscreenColorEffectNative(ref effect); }
            catch { return false; }
        }

        public static void EnableRoundedCorners(IntPtr hwnd)
        {
            try
            {
                int pref = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(hwnd, 33, ref pref, 4);
            }
            catch { }
        }

        public static void BeginWindowDrag(IntPtr hwnd)
        {
            ReleaseCapture();
            SendMessage(hwnd, 0xA1, 2, 0); // WM_NCLBUTTONDOWN, HTCAPTION
        }
    }

    internal sealed class AppSettings
    {
        private const string RegPath = @"Software\SaturationPanel";
        private const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValue = "SaturationPanel";

        public int Level = 100;
        public bool AutoStart = true;

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RegPath))
                {
                    if (k != null)
                    {
                        object lv = k.GetValue("Level");
                        if (lv != null) s.Level = Math.Max(0, Math.Min(200, Convert.ToInt32(lv)));
                        object au = k.GetValue("AutoStart");
                        if (au != null) s.AutoStart = Convert.ToInt32(au) != 0;
                    }
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RegPath))
                {
                    if (k != null)
                    {
                        k.SetValue("Level", Level, RegistryValueKind.DWord);
                        k.SetValue("AutoStart", AutoStart ? 1 : 0, RegistryValueKind.DWord);
                    }
                }
            }
            catch { }
        }

        public static void SyncAutoStart(bool enabled, string exePath)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunPath))
                {
                    if (k == null) return;
                    if (enabled) k.SetValue(RunValue, "\"" + exePath + "\" --daemon");
                    else k.DeleteValue(RunValue, false);
                }
            }
            catch { }
        }
    }

    internal static class Ipc
    {
        public const string PipeName = "SaturationPanelPipe";

        public static string Send(string cmd, int timeoutMs)
        {
            try
            {
                using (NamedPipeClientStream pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.None))
                {
                    pipe.Connect(timeoutMs);
                    byte[] req = Encoding.UTF8.GetBytes(cmd + "\n");
                    pipe.Write(req, 0, req.Length);
                    pipe.Flush();

                    MemoryStream ms = new MemoryStream();
                    byte[] buf = new byte[128];
                    while (ms.Length < 4096)
                    {
                        int n = pipe.Read(buf, 0, buf.Length);
                        if (n <= 0) break;
                        ms.Write(buf, 0, n);
                        if (Array.IndexOf(buf, (byte)'\n', 0, n) >= 0) break;
                    }
                    return Encoding.UTF8.GetString(ms.ToArray()).Trim();
                }
            }
            catch { return null; }
        }

        public static bool EnsureDaemon(string exePath)
        {
            string pong = Send("PING", 200);
            if (pong == "PONG") return true;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exePath, "--daemon");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                System.Diagnostics.Process.Start(psi);
            }
            catch { return false; }
            for (int i = 0; i < 40; i++)
            {
                Thread.Sleep(100);
                if (Send("PING", 150) == "PONG") return true;
            }
            return false;
        }
    }
}
