using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace SaturationPanel
{
    internal static class Program
    {
        private const string DaemonMutexName = "Local\\SaturationPanel_Daemon";
        private const string GuiMutexName = "Local\\SaturationPanel_Gui";
        private const string ShowGuiEventName = "Local\\SaturationPanel_ShowGui";

        [STAThread]
        private static void Main(string[] args)
        {
            bool daemon = false;
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (string.Equals(a, "--daemon", StringComparison.OrdinalIgnoreCase)) daemon = true;
                }
            }
            if (daemon) RunDaemon();
            else RunGui();
        }

        private static void RunDaemon()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, DaemonMutexName, out createdNew))
            {
                if (!createdNew) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new DaemonForm());
                try { mutex.ReleaseMutex(); } catch { }
            }
        }

        private static void RunGui()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, GuiMutexName, out createdNew))
            {
                if (!createdNew)
                {
                    try
                    {
                        using (EventWaitHandle ev = EventWaitHandle.OpenExisting(ShowGuiEventName)) ev.Set();
                    }
                    catch { }
                    return;
                }

                using (EventWaitHandle showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowGuiEventName))
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    NativeMethods.SetProcessDPIAware();
                    try
                    {
                        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) { Ui.Scale = g.DpiX / 96f; }
                    }
                    catch { Ui.Scale = 1f; }

                    string exePath = Application.ExecutablePath;
                    if (!Ipc.EnsureDaemon(exePath))
                    {
                        MessageBox.Show("Не удалось запустить фоновый модуль насыщенности.", "Насыщенность",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    int lv; bool au;
                    ParseStatus(Ipc.Send("STATUS", 600), out lv, out au);
                    MainForm form = new MainForm(lv, au);

                    Thread listener = new Thread(delegate()
                    {
                        try
                        {
                            while (true)
                            {
                                if (showEvent.WaitOne(500))
                                {
                                    if (form.IsDisposed) break;
                                    try
                                    {
                                        form.BeginInvoke((MethodInvoker)delegate
                                        {
                                            if (!form.Visible) form.Show();
                                            if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
                                            form.Activate();
                                            form.BringToFront();
                                        });
                                    }
                                    catch { break; }
                                }
                            }
                        }
                        catch { }
                    });
                    listener.IsBackground = true;
                    listener.Start();

                    Application.Run(form);
                }
                try { mutex.ReleaseMutex(); } catch { }
            }
        }

        private static void ParseStatus(string resp, out int lv, out bool au)
        {
            lv = 100;
            au = true;
            if (string.IsNullOrEmpty(resp)) return;
            string[] p = resp.Trim().Split(' ');
            if (p.Length < 3 || p[0] != "OK") return;
            int parsed;
            if (int.TryParse(p[1], out parsed)) lv = Math.Max(0, Math.Min(200, parsed));
            au = (p[2] == "1");
        }
    }
}
