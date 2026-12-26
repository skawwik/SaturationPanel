using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SaturationPanel
{
    internal sealed class PipeServer
    {
        private readonly Func<string, string> handler;
        private volatile bool running;
        private Thread thread;

        public PipeServer(Func<string, string> handler)
        {
            this.handler = handler;
        }

        public void Start()
        {
            running = true;
            thread = new Thread(Loop);
            thread.IsBackground = true;
            thread.Start();
        }

        public void Stop()
        {
            running = false;
        }

        private void Loop()
        {
            while (running)
            {
                try
                {
                    using (NamedPipeServerStream server = new NamedPipeServerStream(Ipc.PipeName, PipeDirection.InOut, 4, PipeTransmissionMode.Byte, PipeOptions.None))
                    {
                        server.WaitForConnection();
                        MemoryStream ms = new MemoryStream();
                        byte[] buf = new byte[256];
                        while (ms.Length < 4096)
                        {
                            int n = server.Read(buf, 0, buf.Length);
                            if (n <= 0) break;
                            ms.Write(buf, 0, n);
                            if (Array.IndexOf(buf, (byte)'\n', 0, n) >= 0) break;
                        }
                        string cmd = Encoding.UTF8.GetString(ms.ToArray()).Trim();
                        string resp;
                        try { resp = handler(cmd); }
                        catch { resp = "ERR"; }
                        if (resp == null) resp = "ERR";
                        byte[] outb = Encoding.UTF8.GetBytes(resp + "\n");
                        server.Write(outb, 0, outb.Length);
                        server.Flush();
                    }
                }
                catch
                {
                    if (running) Thread.Sleep(30);
                }
            }
        }
    }

    // Invisible background process: owns the Magnification colour effect and the saved settings.
    // It has no window and no tray icon; the settings UI talks to it over a named pipe.
    internal sealed class DaemonForm : Form
    {
        private readonly AppSettings settings;
        private readonly string exePath;
        private int level;
        private bool initialized;
        private bool exiting;
        private PipeServer pipe;

        public DaemonForm()
        {
            settings = AppSettings.Load();
            level = settings.Level;
            exePath = Application.ExecutablePath;
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.None;
            NativeMethods.InitMagnification();
        }

        // Never show any window; just keep a message loop alive for the colour effect and IPC.
        protected override void SetVisibleCore(bool value)
        {
            if (!IsHandleCreated) CreateHandle();
            base.SetVisibleCore(false);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (initialized) return;
            initialized = true;

            AppSettings.SyncAutoStart(settings.AutoStart, exePath);
            NativeMethods.ApplySaturation(level);
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            pipe = new PipeServer(HandleCommand);
            pipe.Start();
        }

        private void SetLevel(int v)
        {
            v = Math.Max(0, Math.Min(200, v));
            level = v;
            NativeMethods.ApplySaturation(level);
            settings.Level = level;
            settings.Save();
        }

        private void SetAutoStart(bool enabled)
        {
            settings.AutoStart = enabled;
            settings.Save();
            AppSettings.SyncAutoStart(settings.AutoStart, exePath);
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (exiting || !IsHandleCreated) return;
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (!exiting) NativeMethods.ApplySaturation(level);
                });
            }
            catch { }
        }

        private string HandleCommand(string cmd)
        {
            if (string.IsNullOrEmpty(cmd)) return "ERR";
            if (InvokeRequired)
            {
                try { return (string)Invoke(new Func<string, string>(HandleCommand), new object[] { cmd }); }
                catch { return "ERR"; }
            }
            string[] parts = cmd.Trim().Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "ERR";
            string c = parts[0].ToUpperInvariant();
            if (c == "PING") return "PONG";
            if (c == "STATUS") return "OK " + level + " " + (settings.AutoStart ? "1" : "0");
            if (c == "SET" && parts.Length >= 2)
            {
                int v;
                if (!int.TryParse(parts[1], out v)) return "ERR";
                SetLevel(v);
                return "OK " + level;
            }
            if (c == "AUTOSTART" && parts.Length >= 2)
            {
                string arg = parts[1].ToLowerInvariant();
                SetAutoStart(arg == "1" || arg == "true");
                return "OK " + (settings.AutoStart ? "1" : "0");
            }
            if (c == "EXIT")
            {
                SetLevel(100);
                ThreadPool.QueueUserWorkItem(delegate
                {
                    Thread.Sleep(250);
                    try
                    {
                        if (IsHandleCreated && !IsDisposed) BeginInvoke((MethodInvoker)ExitDaemon);
                    }
                    catch { }
                });
                return "OK";
            }
            return "ERR";
        }

        private void ExitDaemon()
        {
            if (exiting) return;
            exiting = true;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            exiting = true;
            try { SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged; } catch { }
            if (pipe != null) pipe.Stop();
            try { NativeMethods.ApplySaturation(100); } catch { }
            NativeMethods.ShutdownMagnification();
            base.OnFormClosing(e);
        }
    }
}
