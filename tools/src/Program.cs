using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("Wolfff")]
[assembly: AssemblyProduct("Wolfff")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]
[assembly: AssemblyInformationalVersion("0.1.0")]
[assembly: AssemblyDescription("Wolfff 小狼毫状态栏与配置工具")]

namespace RimeBar
{
    public class Program
    {
        private static Mutex _mutex;

        [STAThread]
        public static void Main(string[] args)
        {
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                AppLog.Write("UnhandledException", e.ExceptionObject as Exception);
            };

            if (args != null && args.Any(delegate(string a) { return a.Equals("--manager-ui", StringComparison.OrdinalIgnoreCase); }))
            {
                ManagerAppHost.Run();
                return;
            }

            RunStatusBarDaemon(args != null && args.Any(delegate(string a) { return a.Equals("--manager", StringComparison.OrdinalIgnoreCase); }));
        }

        // Kept strictly free of WPF types so the resident status-bar daemon never loads PresentationFramework/PresentationCore.
        private static void RunStatusBarDaemon(bool openManagerOnStart)
        {
            bool createdNew;
            _mutex = new Mutex(true, WolfffIpc.SingleInstanceMutex, out createdNew);
            if (!createdNew)
            {
                WolfffIpc.Signal(WolfffIpc.ShowManagerEvent);
                return;
            }

            Forms.Application.EnableVisualStyles();
            Forms.Application.SetCompatibleTextRenderingDefault(false);
            Forms.Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
            {
                AppLog.Write("WinFormsThreadException", e.Exception);
            };

            EventWaitHandle showMgrEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WolfffIpc.ShowManagerEvent);
            EventWaitHandle reloadBarEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WolfffIpc.ReloadBarEvent);
            EventWaitHandle deployBarEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WolfffIpc.DeployBarEvent);
            EventWaitHandle exitAllEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WolfffIpc.ExitAllEvent);
            EventWaitHandle stopEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WolfffIpc.StopPrefix + Process.GetCurrentProcess().Id);
            ManualResetEvent shutdownEvent = new ManualResetEvent(false);

            StatusBarWindow bar = new StatusBarWindow();

            Thread listener = new Thread(new ThreadStart(delegate
            {
                WaitHandle[] handles = new WaitHandle[] { shutdownEvent, showMgrEvent, stopEvent, reloadBarEvent, deployBarEvent, exitAllEvent };
                try
                {
                    int signal;
                    while ((signal = WaitHandle.WaitAny(handles)) != 0)
                    {
                        if (bar.IsDisposed || !bar.IsHandleCreated) break;
                        try
                        {
                            if (signal == 1) bar.BeginInvoke(new Action(bar.OpenManager));
                            else if (signal == 2) bar.BeginInvoke(new Action(bar.TryStopForBuild));
                            else if (signal == 3) bar.BeginInvoke(new Action(bar.HandleReloadBarSignal));
                            else if (signal == 4) bar.BeginInvoke(new Action(bar.DeployWithBalloon));
                            else if (signal == 5) bar.BeginInvoke(new Action(bar.RequestExit));
                        }
                        catch { }
                    }
                }
                catch (ObjectDisposedException) { }
            }));
            listener.IsBackground = true;
            listener.Start();

            bar.StartMonitoring();
            if (openManagerOnStart) bar.OpenManager();

            try
            {
                Forms.Application.Run();
            }
            finally
            {
                bar.Cleanup();
                shutdownEvent.Set();
                listener.Join(500);
                showMgrEvent.Dispose();
                reloadBarEvent.Dispose();
                deployBarEvent.Dispose();
                exitAllEvent.Dispose();
                stopEvent.Dispose();
                shutdownEvent.Dispose();
                bar.Dispose();
                try { _mutex.ReleaseMutex(); } catch { }
                _mutex.Dispose();
                _mutex = null;
            }
        }
    }
}
