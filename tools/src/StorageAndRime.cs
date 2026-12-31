using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace RimeBar
{
    public static class AtomicFile
    {
        public static void WriteUtf8NoBom(string path, string content, Action beforeReplace = null, bool flushToDisk = true, bool createOnly = false)
        {
            string dir = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            string tmp = Path.Combine(dir ?? "", Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (FileStream fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (StreamWriter sw = new StreamWriter(fs, RimePaths.Utf8NoBom))
                {
                    sw.Write(content);
                    sw.Flush();
                    if (flushToDisk) fs.Flush(true);
                }

                Exception lastEx = null;
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    if (beforeReplace != null) beforeReplace();
                    try
                    {
                        if (!createOnly && File.Exists(path))
                        {
                            File.Replace(tmp, path, null);
                        }
                        else
                        {
                            File.Move(tmp, path);
                        }
                        lastEx = null;
                        break;
                    }
                    catch (FileNotFoundException ex)
                    {
                        lastEx = ex;
                        if (attempt < 2) Thread.Sleep(50);
                    }
                    catch (IOException ex)
                    {
                        lastEx = ex;
                        if (attempt < 2) Thread.Sleep(60);
                    }
                }
                if (lastEx != null) throw lastEx;
            }
            finally
            {
                if (File.Exists(tmp))
                {
                    try { File.Delete(tmp); } catch { }
                }
            }
        }
    }

    public static class LocalPrefs
    {
        private static readonly object _sync = new object();
        private static Dictionary<string, string> _cache;
        private static DateTime _cacheWriteUtc = DateTime.MinValue;
        private static long _cacheLength = -1;
        private static string _prefsMutexName;

        internal static string GetPrefsPath()
        {
            return System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "rimebar_local.ini");
        }

        private static string GetPrefsMutexName()
        {
            if (_prefsMutexName != null) return _prefsMutexName;
            string p = GetPrefsPath().ToLowerInvariant();
            unchecked
            {
                uint hash = 2166136261u;
                for (int i = 0; i < p.Length; i++)
                {
                    hash ^= p[i];
                    hash *= 16777619u;
                }
                _prefsMutexName = @"Local\Wolfff_RimeBar_Prefs_" + hash.ToString("x8", CultureInfo.InvariantCulture);
            }
            return _prefsMutexName;
        }

        private static Dictionary<string, string> ReadFromDisk(string path, out DateTime writeUtc, out long length)
        {
            writeUtc = DateTime.MinValue;
            length = -1;
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(path))
            {
                try
                {
                    FileInfo fi = new FileInfo(path);
                    writeUtc = fi.LastWriteTimeUtc;
                    length = fi.Length;
                    foreach (string line in File.ReadAllLines(path, RimePaths.Utf8NoBom))
                    {
                        int idx = line.IndexOf('=');
                        if (idx > 0) map[line.Substring(0, idx).Trim()] = line.Substring(idx + 1).Trim();
                    }
                }
                catch (Exception ex) { AppLog.Write("LocalPrefs.ReadAll", ex); }
            }
            return map;
        }

        private static Dictionary<string, string> GetCacheLocked()
        {
            string path = GetPrefsPath();
            if (_cache != null)
            {
                try
                {
                    if (File.Exists(path))
                    {
                        FileInfo fi = new FileInfo(path);
                        if (fi.LastWriteTimeUtc == _cacheWriteUtc && fi.Length == _cacheLength)
                            return _cache;
                    }
                    else if (_cacheLength == -1)
                    {
                        return _cache;
                    }
                }
                catch { }
            }
            _cache = ReadFromDisk(path, out _cacheWriteUtc, out _cacheLength);
            return _cache;
        }

        private static void WriteLocked(Action<Dictionary<string, string>> mutator, bool throwOnError = false)
        {
            if (mutator == null) return;
            Mutex fileMutex = null;
            bool acquired = false;
            try
            {
                try
                {
                    fileMutex = new Mutex(false, GetPrefsMutexName());
                    try { acquired = fileMutex.WaitOne(3000); }
                    catch (AbandonedMutexException) { acquired = true; }
                }
                catch { }

                lock (_sync)
                {
                    string path = GetPrefsPath();
                    DateTime wUtc;
                    long len;
                    Dictionary<string, string> fresh = ReadFromDisk(path, out wUtc, out len);
                    Dictionary<string, string> before = new Dictionary<string, string>(fresh, StringComparer.OrdinalIgnoreCase);
                    mutator(fresh);

                    bool changed = fresh.Count != before.Count;
                    if (!changed)
                    {
                        foreach (KeyValuePair<string, string> kv in fresh)
                        {
                            string prev;
                            if (!before.TryGetValue(kv.Key, out prev) || !string.Equals(prev, kv.Value, StringComparison.Ordinal))
                            {
                                changed = true;
                                break;
                            }
                        }
                    }
                    if (!changed)
                    {
                        _cache = fresh;
                        _cacheWriteUtc = wUtc;
                        _cacheLength = len;
                        return;
                    }

                    try
                    {
                        StringBuilder sb = new StringBuilder();
                        foreach (KeyValuePair<string, string> kv in fresh)
                        {
                            sb.Append(kv.Key).Append('=').AppendLine(kv.Value);
                        }
                        AtomicFile.WriteUtf8NoBom(path, sb.ToString());
                        _cache = fresh;
                        try
                        {
                            FileInfo fi = new FileInfo(path);
                            _cacheWriteUtc = fi.LastWriteTimeUtc;
                            _cacheLength = fi.Length;
                        }
                        catch
                        {
                            _cacheWriteUtc = DateTime.MinValue;
                            _cacheLength = -2;
                        }
                    }
                    catch (Exception ex)
                    {
                        _cache = null;
                        _cacheWriteUtc = DateTime.MinValue;
                        _cacheLength = -1;
                        AppLog.Write("LocalPrefs.Save", ex);
                        if (throwOnError) throw;
                    }
                }
            }
            finally
            {
                if (fileMutex != null)
                {
                    if (acquired) { try { fileMutex.ReleaseMutex(); } catch { } }
                    fileMutex.Dispose();
                }
            }
        }

        public static string ReadPageTheme()
        {
            lock (_sync)
            {
                string value;
                return GetCacheLocked().TryGetValue("page_theme", out value) ? value : "win98";
            }
        }

        public static void SavePageTheme(string value)
        {
            WriteLocked(delegate(Dictionary<string, string> map) { map["page_theme"] = value; });
        }

        public static bool GetFlag(string key, bool fallback)
        {
            lock (_sync)
            {
                string raw;
                bool value;
                return GetCacheLocked().TryGetValue(key, out raw) && bool.TryParse(raw, out value) ? value : fallback;
            }
        }

        public static void SetFlag(string key, bool value)
        {
            string next = value ? "true" : "false";
            WriteLocked(delegate(Dictionary<string, string> map) { map[key] = next; });
        }

        public static string GetString(string key, string fallback = null)
        {
            lock (_sync)
            {
                string value;
                return GetCacheLocked().TryGetValue(key, out value) ? value : fallback;
            }
        }

        public static void UpdateEntries(Action<Dictionary<string, string>> mutator, bool throwOnError = true)
        {
            WriteLocked(mutator, throwOnError);
        }

        public static void InvalidateCache()
        {
            lock (_sync)
            {
                _cache = null;
                _cacheWriteUtc = DateTime.MinValue;
                _cacheLength = -1;
            }
        }

        internal static void ResetCacheForTest()
        {
            InvalidateCache();
        }

        public static bool GetOnlyWhenWeasel() { return GetFlag("only_when_weasel", true); }
        public static void SetOnlyWhenWeasel(bool value) { SetFlag("only_when_weasel", value); }
        public static bool GetHideFloatingBar() { return GetFlag("hide_bar", false); }
        public static void SetHideFloatingBar(bool value) { SetFlag("hide_bar", value); }

        public static bool TryGetPixelPosition(out int x, out int y)
        {
            x = 0; y = 0;
            lock (_sync)
            {
                string v;
                if (GetCacheLocked().TryGetValue("pos_px", out v))
                {
                    string[] parts = v.Split(',');
                    if (parts.Length == 2
                        && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out x)
                        && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out y))
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        public static void SavePixelPosition(int x, int y)
        {
            string position = string.Format(CultureInfo.InvariantCulture, "{0},{1}", x, y);
            WriteLocked(delegate(Dictionary<string, string> map) { map["pos_px"] = position; });
        }

        public static bool TryGetPosition(out double x, out double y)
        {
            x = 0; y = 0;
            lock (_sync)
            {
                string v;
                if (GetCacheLocked().TryGetValue("pos", out v))
                {
                    string[] parts = v.Split(',');
                    if (parts.Length == 2
                        && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x)
                        && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y))
                    {
                        return true;
                    }
                }
                return false;
            }
        }
    }

    internal static class WolfffIpc
    {
        public const string SingleInstanceMutex = @"Local\Wolfff_RimeBar_SingleInstance";
        public const string ManagerInstanceMutex = @"Local\Wolfff_RimeBar_ManagerInstance";
        public const string ShowManagerEvent = @"Local\Wolfff_RimeBar_ShowManager";
        public const string FocusManagerEvent = @"Local\Wolfff_RimeBar_FocusManager";
        public const string SyncManagerEvent = @"Local\Wolfff_RimeBar_SyncManager";
        public const string ReloadBarEvent = @"Local\Wolfff_RimeBar_ReloadBar";
        public const string DeployBarEvent = @"Local\Wolfff_RimeBar_DeployBar";
        public const string ExitAllEvent = @"Local\Wolfff_RimeBar_ExitAll";
        public const string ManagerDirtyEvent = @"Local\Wolfff_RimeBar_ManagerDirty";
        public const string DeployingEvent = @"Local\Wolfff_RimeBar_Deploying";
        public const string StopPrefix = @"Local\Wolfff_RimeBar_Stop_";

        public static bool Signal(string name)
        {
            try
            {
                using (EventWaitHandle ev = EventWaitHandle.OpenExisting(name))
                {
                    ev.Set();
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool IsSignaled(string name)
        {
            try
            {
                using (EventWaitHandle ev = EventWaitHandle.OpenExisting(name))
                {
                    return ev.WaitOne(0);
                }
            }
            catch
            {
                return false;
            }
        }
    }

    public static class RimePaths
    {
        public static readonly Encoding Utf8NoBom = new UTF8Encoding(false);
        private static string _cachedUserDir;
        private static string _cachedWeaselRoot;
        private static bool _deploying;
        private static readonly object _deployLock = new object();
        private static Process _activeDeployProc;
        private static EventWaitHandle _activeDeployEvent;

        public static bool IsDeploying
        {
            get
            {
                lock (_deployLock)
                {
                    if (_deploying) return true;
                    if (_activeDeployProc != null)
                    {
                        try
                        {
                            if (!_activeDeployProc.HasExited) return true;
                        }
                        catch { }
                        _activeDeployProc.Dispose();
                        _activeDeployProc = null;
                        if (_activeDeployEvent != null)
                        {
                            try { _activeDeployEvent.Dispose(); } catch { }
                            _activeDeployEvent = null;
                        }
                    }
                }
                return WolfffIpc.IsSignaled(WolfffIpc.DeployingEvent);
            }
        }

        public static string GetRimeUserDir()
        {
            if (_cachedUserDir != null) return _cachedUserDir;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Rime\Weasel"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("RimeUserDir");
                        if (val != null)
                        {
                            string dir = val.ToString().Trim();
                            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                            {
                                _cachedUserDir = dir;
                                return dir;
                            }
                        }
                    }
                }
            }
            catch { }

            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            DirectoryInfo parent = Directory.GetParent(exeDir.TrimEnd('\\'));
            if (parent != null && File.Exists(System.IO.Path.Combine(parent.FullName, "default.yaml")))
            {
                _cachedUserDir = parent.FullName;
                return _cachedUserDir;
            }
            _cachedUserDir = File.Exists(System.IO.Path.Combine(exeDir, "default.yaml"))
                ? exeDir.TrimEnd('\\')
                : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Rime");
            return _cachedUserDir;
        }

        public static string GetWeaselRoot()
        {
            if (_cachedWeaselRoot != null) return _cachedWeaselRoot;
            RegistryView[] views = new RegistryView[] { RegistryView.Registry32, RegistryView.Registry64 };
            foreach (RegistryView view in views)
            {
                try
                {
                    using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                    using (RegistryKey key = baseKey.OpenSubKey(@"SOFTWARE\Rime\Weasel"))
                    {
                        if (key != null)
                        {
                            object val = key.GetValue("WeaselRoot");
                            if (val != null)
                            {
                                string dir = val.ToString().Trim();
                                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                                {
                                    _cachedWeaselRoot = dir;
                                    return dir;
                                }
                            }
                        }
                    }
                }
                catch { }
            }

            string rimeDir = @"C:\Program Files\Rime";
            if (Directory.Exists(rimeDir))
            {
                string[] dirs = Directory.GetDirectories(rimeDir, "weasel-*");
                if (dirs.Length > 0)
                {
                    Array.Sort(dirs, CompareWeaselDirs);
                    _cachedWeaselRoot = dirs[dirs.Length - 1];
                    return _cachedWeaselRoot;
                }
            }
            _cachedWeaselRoot = @"C:\Program Files\Rime\weasel-0.18.0";
            return _cachedWeaselRoot;
        }

        private static int CompareWeaselDirs(string a, string b)
        {
            string na = System.IO.Path.GetFileName(a).Replace("weasel-", "");
            string nb = System.IO.Path.GetFileName(b).Replace("weasel-", "");
            Version va, vb;
            if (Version.TryParse(na, out va) && Version.TryParse(nb, out vb))
            {
                return va.CompareTo(vb);
            }
            return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
        }

        public static string GetDeployerExe() { return System.IO.Path.Combine(GetWeaselRoot(), "WeaselDeployer.exe"); }
        public static string GetPhrasesFile() { return System.IO.Path.Combine(GetRimeUserDir(), "my_phrases.txt"); }
        public static string GetKaomojiFile() { return System.IO.Path.Combine(GetRimeUserDir(), @"opencc\kaomoji.txt"); }
        public static string GetWeaselCustomFile() { return System.IO.Path.Combine(GetRimeUserDir(), "weasel.custom.yaml"); }

        public static string GetBuiltInWeaselFile()
        {
            // Match Rime's own precedence: user dir base weasel.yaml (e.g. rime-ice, includes nord & purity_of_form_custom)
            // first, then Weasel installation data\weasel.yaml, then compiled build\weasel.yaml.
            string[] candidates = new string[]
            {
                System.IO.Path.Combine(GetRimeUserDir(), "weasel.yaml"),
                System.IO.Path.Combine(GetWeaselRoot(), @"data\weasel.yaml"),
                System.IO.Path.Combine(GetRimeUserDir(), @"build\weasel.yaml")
            };
            foreach (string p in candidates)
            {
                if (!string.IsNullOrEmpty(p) && File.Exists(p)) return p;
            }
            return null;
        }

        // Reserve before queueing so repeated clicks (across daemon and settings processes) cannot start a second deployment.
        public static void QueueDeploy(Action<bool, string> completed)
        {
            EventWaitHandle deployHandle = null;
            lock (_deployLock)
            {
                if (IsDeploying)
                {
                    if (completed != null) completed(false, "正在部署中，请稍候");
                    return;
                }
                try
                {
                    bool created;
                    deployHandle = new EventWaitHandle(true, EventResetMode.ManualReset, WolfffIpc.DeployingEvent, out created);
                    if (!created)
                    {
                        deployHandle.Dispose();
                        if (completed != null) completed(false, "正在部署中，请稍候");
                        return;
                    }
                }
                catch { deployHandle = null; }
                _deploying = true;
            }
            try
            {
                if (ThreadPool.QueueUserWorkItem(delegate
                {
                    string error;
                    bool ok = RunDeploy(deployHandle, out error);
                    if (completed != null) completed(ok, error);
                })) return;
            }
            catch (Exception ex) { AppLog.Write("QueueDeploy", ex); }
            lock (_deployLock) { _deploying = false; }
            if (deployHandle != null) { try { deployHandle.Dispose(); } catch { } }
            if (completed != null) completed(false, "无法启动部署任务");
        }

        // Starts WeaselDeployer.exe /deploy detached (used when exiting Wolfff right after saving).
        internal static bool StartDeployDetached()
        {
            try
            {
                string deployer = GetDeployerExe();
                if (!File.Exists(deployer)) return false;
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = deployer,
                    Arguments = "/deploy",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (Process proc = Process.Start(psi))
                {
                    return proc != null;
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("RimePaths.StartDeployDetached", ex);
                return false;
            }
        }

        private static bool RunDeploy(EventWaitHandle deployHandle, out string error)
        {
            error = null;
            Process proc = null;
            bool stillRunning = false;
            try
            {
                string deployer = GetDeployerExe();
                if (!File.Exists(deployer))
                {
                    error = "未找到 WeaselDeployer.exe：" + deployer;
                    return false;
                }
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = deployer,
                    Arguments = "/deploy",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                proc = Process.Start(psi);
                if (proc == null)
                {
                    error = "无法启动 WeaselDeployer.exe";
                    return false;
                }
                if (!proc.WaitForExit(120000))
                {
                    stillRunning = true;
                    error = "部署超时（超过 120 秒，旧进程仍在后台运行，请勿重复触发）";
                    return false;
                }
                if (proc.ExitCode != 0)
                {
                    error = "部署返回异常代码：" + proc.ExitCode;
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                AppLog.Write("RimePaths.RunDeploy", ex);
                return false;
            }
            finally
            {
                lock (_deployLock)
                {
                    // Only timed-out processes outlive their worker.
                    if (stillRunning)
                    {
                        _activeDeployProc = proc;
                        _activeDeployEvent = deployHandle;
                    }
                    _deploying = false;
                }
                if (!stillRunning)
                {
                    if (proc != null) proc.Dispose();
                    if (deployHandle != null) { try { deployHandle.Dispose(); } catch { } }
                }
            }
        }

        public static void OpenWeaselSettings()
        {
            string deployer = GetDeployerExe();
            if (File.Exists(deployer)) Process.Start(new ProcessStartInfo(deployer) { UseShellExecute = true });
        }

        public static void OpenUserFolder()
        {
            string dir = GetRimeUserDir();
            if (Directory.Exists(dir)) Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true });
        }

        // Explorer owns the shortcut, so it also works when no Wolfff process is running.
        // Use Ctrl+Alt+Shift+W instead of Ctrl+Alt+W to avoid colliding with WeChat's default global hotkey.
        // WScript.Shell can lose Chinese filenames on non-Chinese Windows.
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        internal class ShellLink { }

        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, IntPtr data, uint flags);
            void GetIDList(out IntPtr list);
            void SetIDList(IntPtr list);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int size);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
            void GetHotkey(out ushort key);
            void SetHotkey(ushort key);
            void GetShowCmd(out int cmd);
            void SetShowCmd(int cmd);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
            void Resolve(IntPtr window, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
        }

        internal static void WriteManagerShortcut(string path)
        {
            var link = (IShellLinkW)new ShellLink();
            try
            {
                string exe = Assembly.GetExecutingAssembly().Location;
                if (string.IsNullOrEmpty(exe)) exe = Process.GetCurrentProcess().MainModule.FileName;
                link.SetPath(exe);
                link.SetArguments("--manager");
                link.SetWorkingDirectory(Path.GetDirectoryName(exe));
                const ushort modifiers = 1 | 2 | 4; // Shift, Ctrl, Alt
                link.SetHotkey((ushort)((modifiers << 8) | 'W'));
                ((System.Runtime.InteropServices.ComTypes.IPersistFile)link).Save(path, true);
                if (!File.Exists(path)) throw new IOException("未能写入开始菜单快捷方式。");
            }
            finally { Marshal.FinalReleaseComObject(link); }
        }

        internal static void PreparePhrasePosLua(string userDir, Action<ConfigFile, string> add)
        {
            if (string.IsNullOrEmpty(userDir)) throw new InvalidDataException("找不到小狼毫用户目录。");
            string content;
            using (Stream stream = typeof(RimePaths).Assembly.GetManifestResourceStream("RimeBar.phrase_pos.lua"))
            {
                if (stream == null) throw new InvalidDataException("程序缺少内置的 phrase_pos.lua。");
                using (StreamReader reader = new StreamReader(stream, Utf8NoBom))
                    content = reader.ReadToEnd();
            }
            string path = Path.Combine(Path.Combine(userDir, "lua"), "phrase_pos.lua");
            var script = new ConfigFile(path);
            if (script.Text != null && script.Text.Replace("\r\n", "\n") != content.Replace("\r\n", "\n"))
                throw new InvalidDataException("lua/phrase_pos.lua 与内置脚本不同，已停止保存。请备份并移走原脚本后重试，或取消指定候选位置。");
            // Include even an identical script so a concurrent edit cancels the batch.
            add(script, script.Text ?? content);
        }

        private static readonly string[] BackupRelativeFiles = new string[]
        {
            "default.custom.yaml",
            "rime_ice.custom.yaml",
            "weasel.custom.yaml",
            "my_phrases.txt",
            "custom_phrase.txt",
            "user.yaml",
            @"lua\custom_punct.lua",
            @"lua\phrase_pos.lua",
            @"opencc\kaomoji.json",
            @"opencc\kaomoji.txt"
        };

        internal static int ExportLocalBackupZip(string zipPath, string userDir = null, string prefsPath = null)
        {
            if (string.IsNullOrWhiteSpace(zipPath)) throw new ArgumentException("备份路径不能为空。");
            string dir = string.IsNullOrEmpty(userDir) ? GetRimeUserDir() : userDir;
            string ini = string.IsNullOrEmpty(prefsPath) ? LocalPrefs.GetPrefsPath() : prefsPath;
            string parent = Path.GetDirectoryName(zipPath);
            if (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent))
                Directory.CreateDirectory(parent);

            string tmp = Path.Combine(parent ?? "", Guid.NewGuid().ToString("N") + ".tmp");
            int count = 0;
            try
            {
                using (FileStream fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (ZipArchive archive = new ZipArchive(fs, ZipArchiveMode.Create, false, Encoding.UTF8))
                {
                    foreach (string rel in BackupRelativeFiles)
                    {
                        string src = Path.Combine(dir, rel);
                        if (!File.Exists(src)) continue;
                        string entryName = rel.Replace('\\', '/');
                        ZipArchiveEntry entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
                        using (Stream es = entry.Open())
                        using (FileStream sfs = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        {
                            sfs.CopyTo(es);
                        }
                        count++;
                    }
                    if (!string.IsNullOrEmpty(ini) && File.Exists(ini))
                    {
                        ZipArchiveEntry entry = archive.CreateEntry("tools/rimebar_local.ini", CompressionLevel.Optimal);
                        using (Stream es = entry.Open())
                        using (FileStream sfs = new FileStream(ini, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        {
                            sfs.CopyTo(es);
                        }
                        count++;
                    }
                }
                if (count == 0)
                    throw new FileNotFoundException("未找到可备份的本机配置文件。");
                if (File.Exists(zipPath))
                    File.Replace(tmp, zipPath, null);
                else
                    File.Move(tmp, zipPath);
                return count;
            }
            finally
            {
                if (File.Exists(tmp))
                {
                    try { File.Delete(tmp); } catch { }
                }
            }
        }

        public static bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("RimeBar");
                        return val != null && !string.IsNullOrEmpty(val.ToString());
                    }
                }
            }
            catch { }
            return false;
        }

        public static void SetAutoStart(bool enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
            {
                if (key == null) return;
                if (enabled)
                {
                    string exePath = Assembly.GetExecutingAssembly().Location;
                    if (string.IsNullOrEmpty(exePath)) exePath = Process.GetCurrentProcess().MainModule.FileName;
                    key.SetValue("RimeBar", "\"" + exePath + "\"");
                }
                else if (key.GetValue("RimeBar") != null)
                {
                    key.DeleteValue("RimeBar", false);
                }
            }
        }
    }

    public static class YamlPatch
    {
        private const string QuotedOrScalarPattern = "\"(?:[^\"\\\\]|\\\\.)*\"|'(?:[^']|'')*'|[^#\\r\\n]*?";

        private static bool IsCssHexLiteralAt(string line, int hashIdx)
        {
            int rem = line.Length - hashIdx - 1;
            int len = 0;
            while (len < rem && len < 9)
            {
                char c = line[hashIdx + 1 + len];
                bool isHex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!isHex) break;
                len++;
            }
            if (len != 6 && len != 8) return false;
            int after = hashIdx + 1 + len;
            return after == line.Length || char.IsWhiteSpace(line[after]);
        }

        public static bool IsEscaped(string text, int index)
        {
            int start = index;
            while (start > 0 && text[start - 1] == '\\') start--;
            return (index - start) % 2 != 0;
        }

        public static string StripInlineComment(string line)
        {
            if (string.IsNullOrEmpty(line)) return "";
            bool inSingle = false;
            bool inDouble = false;
            for (int i = 0; i < line.Length; i++)
            {
                char ch = line[i];
                if (ch == '\'' && !inDouble) inSingle = !inSingle;
                else if (ch == '"' && !inSingle && !IsEscaped(line, i)) inDouble = !inDouble;
                else if (ch == '#' && !inSingle && !inDouble)
                {
                    if (i == 0 || char.IsWhiteSpace(line[i - 1]))
                    {
                        if (i > 0 && IsCssHexLiteralAt(line, i)) continue;
                        return line.Substring(0, i);
                    }
                }
            }
            return line;
        }

        public static string Unquote(string raw)
        {
            string s = (raw ?? "").Trim();
            if (s.Length >= 2)
            {
                if (s[0] == '"' && s[s.Length - 1] == '"')
                    return s.Substring(1, s.Length - 2).Replace("\\\"", "\"").Replace("\\\\", "\\");
                if (s[0] == '\'' && s[s.Length - 1] == '\'')
                    return s.Substring(1, s.Length - 2).Replace("''", "'");
            }
            return s;
        }

        public static string Quote(string val)
        {
            string s = (val ?? "")
                .Replace("\r\n", " ")
                .Replace("\r", " ")
                .Replace("\n", " ")
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"");
            return "\"" + s + "\"";
        }

        public static bool HasKey(string text, string keyName)
        {
            if (string.IsNullOrEmpty(text)) return false;
            return Regex.IsMatch(text, "(?m)^[ \\t]+[\"']?" + Regex.Escape(keyName) + "[\"']?[ \\t]*:", RegexOptions.IgnoreCase);
        }

        public static string ReadString(string yamlText, string keyName)
        {
            if (string.IsNullOrEmpty(yamlText)) return null;
            string pattern = "(?m)^[ \\t]+[\"']?" + Regex.Escape(keyName) + "[\"']?[ \\t]*:[ \\t]*([^\\r\\n]+)";
            Match m = Regex.Match(yamlText, pattern, RegexOptions.IgnoreCase);
            return m.Success ? Unquote(StripInlineComment(m.Groups[1].Value)).Trim() : null;
        }

        public static bool ReadBool(string text, string keyName, bool defaultVal)
        {
            if (string.IsNullOrEmpty(text)) return defaultVal;
            string pattern = "(?m)^[ \\t]+[\"']?" + Regex.Escape(keyName) + "[\"']?[ \\t]*:[ \\t]*(true|false|option_list)(?=[ \\t]*(?:#[^\\r\\n]*)?\\r?$)";
            Match m = Regex.Match(text, pattern, RegexOptions.IgnoreCase);
            return m.Success ? !m.Groups[1].Value.Equals("false", StringComparison.OrdinalIgnoreCase) : defaultVal;
        }

        public static int ReadInt(string text, string keyName, int defaultVal, int min, int max)
        {
            if (string.IsNullOrEmpty(text)) return defaultVal;
            string pattern = "(?m)^[ \\t]+[\"']?" + Regex.Escape(keyName) + "[\"']?[ \\t]*:[ \\t]*(-?\\d+)(?=[ \\t]*(?:#[^\\r\\n]*)?\\r?$)";
            Match m = Regex.Match(text, pattern, RegexOptions.IgnoreCase);
            int val;
            if (m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out val))
                return Math.Max(min, Math.Min(max, val));
            return defaultVal;
        }

        public static string PatchScalar(string text, string keyName, string valueLiteral, string valueMatchPattern)
        {
            if (string.IsNullOrEmpty(text)) text = "patch:\n";
            string safeReplacement = (valueLiteral ?? "").Replace("$", "$$");
            string pattern = "(?m)^([ \\t]+[\"']?" + Regex.Escape(keyName) + "[\"']?[ \\t]*:[ \\t]*)(" + valueMatchPattern + ")(?=[ \\t]*(?:#[^\\r\\n]*)?\\r?$)";
            if (Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase))
            {
                return Regex.Replace(text, pattern, "${1}" + safeReplacement, RegexOptions.IgnoreCase);
            }
            if (HasKey(text, keyName))
                throw new InvalidDataException("无法安全修改配置项 " + keyName + "，请检查原值格式。");
            string keyLiteral = keyName.Contains("/") ? ("\"" + keyName + "\"") : keyName;
            Match patchMatch = Regex.Match(text, "(?m)^patch:[^\\r\\n]*");
            if (patchMatch.Success)
            {
                string nl = text.Contains("\r\n") ? "\r\n" : "\n";
                int insertPos = patchMatch.Index + patchMatch.Length;
                return text.Insert(insertPos, nl + "  " + keyLiteral + ": " + valueLiteral);
            }
            return "patch:\n  " + keyLiteral + ": " + valueLiteral + "\n" + text;
        }

        public static string PatchString(string text, string keyName, string value)
        {
            string safeVal = Regex.IsMatch(value ?? "", "^[A-Za-z0-9_.-]+$") ? value : Quote(value);
            return PatchScalar(text, keyName, safeVal, QuotedOrScalarPattern);
        }

        public static string PatchBool(string text, string keyName, bool value)
        {
            return PatchScalar(text, keyName, value ? "true" : "false", "true|false|option_list");
        }

        public static string PatchInt(string text, string keyName, int value, string groupPrefix = null)
        {
            string literal = value.ToString(CultureInfo.InvariantCulture);
            if (!string.IsNullOrEmpty(groupPrefix) && !HasKey(text, keyName))
            {
                MatchCollection matches = Regex.Matches(text ?? "", "(?m)^[ \\t]+[\"']?" + Regex.Escape(groupPrefix) + "[^\\r\\n]+", RegexOptions.IgnoreCase);
                if (matches.Count > 0)
                {
                    Match last = matches[matches.Count - 1];
                    string nl = text.Contains("\r\n") ? "\r\n" : "\n";
                    return text.Insert(last.Index + last.Length, nl + "  \"" + keyName + "\": " + literal);
                }
            }
            return PatchScalar(text, keyName, literal, "-?\\d+");
        }

        public static string RemoveKey(string text, string keyName)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string pattern = "(?m)^[ \\t]+[\"']?" + Regex.Escape(keyName) + "[\"']?[ \\t]*:[^\\r\\n]*(?:\\r?\\n|$)";
            return Regex.Replace(text, pattern, "", RegexOptions.IgnoreCase);
        }
    }

    // Each editor uses the same snapshot for parsing, validation and conflict checks.
    internal sealed class ConfigFile
    {
        private readonly string _path;
        public string Text { get; private set; }

        public ConfigFile(string path)
        {
            _path = path;
            try { Text = Read(); }
            catch (DecoderFallbackException ex)
            {
                throw new InvalidDataException(Path.GetFileName(path) + " 编码无效，请检查 UTF-8 格式。", ex);
            }
        }

        private string Read()
        {
            try { return File.ReadAllText(_path, new UTF8Encoding(false, true)); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        public void CheckUnchanged()
        {
            if (Read() != Text)
                throw new IOException(Path.GetFileName(_path) + " 已被外部修改，请保留当前编辑内容后重新加载。");
        }

        // Revert already-written files on error, without overwriting a concurrent edit.
        public static void SaveAll(List<KeyValuePair<ConfigFile, string>> changes)
        {
            if (changes.Count > 1)
                foreach (var change in changes) change.Key.CheckUnchanged();
            var saved = new Stack<KeyValuePair<ConfigFile, string>>();
            try
            {
                foreach (var change in changes)
                {
                    string original = change.Key.Text;
                    change.Key.Save(change.Value);
                    if (original != change.Value)
                        saved.Push(new KeyValuePair<ConfigFile, string>(change.Key, original));
                }
            }
            catch
            {
                foreach (var old in saved)
                {
                    try
                    {
                        if (old.Value != null) old.Key.Save(old.Value);
                        else
                        {
                            old.Key.CheckUnchanged();
                            File.Delete(old.Key._path);
                            old.Key.Text = null;
                        }
                    }
                    catch (Exception ex) { AppLog.Write("ConfigFile.Rollback", ex); }
                }
                throw;
            }
        }

        public void Save(string updated)
        {
            if (updated == Text)
            {
                CheckUnchanged();
                return;
            }
            AtomicFile.WriteUtf8NoBom(_path, updated, CheckUnchanged, createOnly: Text == null);
            Text = updated;
        }
    }

    public class PhraseItem : INotifyPropertyChanged
    {
        private string _code;
        private string _text;
        private string _group;
        private int _weight, _position;
        public string Group { get { return _group; } set { _group = value; OnPropertyChanged("Group"); } }
        public int Position
        {
            get { return _position; }
            set
            {
                _position = value;
                OnPropertyChanged("Position");
                OnPropertyChanged("CanMoveEarlier");
            }
        }
        public bool CanMoveEarlier { get { return _position > 1; } }

        public string Code { get { return _code; } set { _code = value; OnPropertyChanged("Code"); } }
        public string Text { get { return _text; } set { _text = value; OnPropertyChanged("Text"); } }
        public int Weight { get { return _weight; } set { _weight = value; OnPropertyChanged("Weight"); } }

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged(string name)
        {
            if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs(name));
        }
    }

    public class KaomojiItem : INotifyPropertyChanged
    {
        private string _word;
        private string _faces;

        public string Word { get { return _word; } set { _word = value; OnPropertyChanged("Word"); } }
        public string Faces { get { return _faces; } set { _faces = value; OnPropertyChanged("Faces"); } }

        public event PropertyChangedEventHandler PropertyChanged;
        private void OnPropertyChanged(string name)
        {
            if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs(name));
        }
    }

    public static class DataStore
    {
        private static readonly HashSet<string> ShortKaomojiCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "qaq", "qwq", "awa", "owo", "orz", "tvt"
        };

        private static readonly string DefaultPhrasesHeader =
            "# Rime table\n" +
            "# coding: utf-8\n" +
            "#@/db_name\tmy_phrases.txt\n" +
            "#@/db_type\ttabledb\n" +
            "#\n" +
            "# 个人快捷短语表（独立于雾凇自带的 custom_phrase.txt，更新词库不会被覆盖）\n" +
            "# 格式：上屏内容<Tab键>触发编码<Tab键>权重数字（此行之后不要再写注释）\n";

        private static string GetPhraseGroupKey(string code)
        {
            if (code.Equals("gi", StringComparison.OrdinalIgnoreCase)) return "GIT";
            if (code.Equals("ywz", StringComparison.OrdinalIgnoreCase)) return "YWZ";
            if (ShortKaomojiCodes.Contains(code)) return "KAO";
            return "OTHER";
        }

        public static bool ValidPhrase(string code, string text)
        {
            return !string.IsNullOrWhiteSpace(code) && !code.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)) &&
                !string.IsNullOrWhiteSpace(text) && !text.StartsWith("#") && !text.Any(char.IsControl);
        }

        public static List<PhraseItem> LoadPhrases(string text, out string headerBlock, out string issue)
        {
            issue = null;
            List<PhraseItem> items = new List<PhraseItem>();
            StringBuilder header = new StringBuilder();
            bool inHeader = true;

            int line = 0;
            using (StringReader reader = new StringReader(text ?? ""))
            {
                string rawLine;
                while ((rawLine = reader.ReadLine()) != null)
                {
                    line++;
                    if (inHeader && (rawLine.StartsWith("#") || string.IsNullOrWhiteSpace(rawLine)))
                    {
                        header.Append(rawLine).Append('\n');
                        continue;
                    }
                    inHeader = false;
                    if (string.IsNullOrWhiteSpace(rawLine)) continue;
                    string[] parts = rawLine.Split('\t');
                    int weight = 0;
                    if (rawLine.StartsWith("#") || parts.Length < 2 || parts.Length > 3 ||
                        !ValidPhrase(parts[1].Trim(), parts[0]) ||
                        (parts.Length == 3 && !string.IsNullOrWhiteSpace(parts[2]) && !int.TryParse(parts[2], out weight)))
                    {
                        if (issue == null) issue = "my_phrases.txt 第 " + line + " 行无法无损保存，请检查格式并重新加载。";
                        continue;
                    }
                    items.Add(new PhraseItem { Text = parts[0], Code = parts[1].Trim(), Weight = weight });
                }
            }

            headerBlock = header.Length > 0 ? header.ToString() : DefaultPhrasesHeader;
            return items;
        }

        public static string FormatPhrases(IEnumerable<PhraseItem> items, string headerBlock)
        {
            StringBuilder sb = new StringBuilder();
            string hdr = string.IsNullOrWhiteSpace(headerBlock)
                ? DefaultPhrasesHeader
                : headerBlock.Replace("\r\n", "\n").TrimEnd('\n') + "\n";
            sb.Append(hdr).Append('\n');

            string prevGroup = null;
            foreach (PhraseItem item in items)
            {
                if (!ValidPhrase(item.Code, item.Text))
                    throw new InvalidDataException("快捷词汇内容或编码无效。");
                string group = GetPhraseGroupKey(item.Code);
                if (prevGroup != null && group != prevGroup)
                {
                    sb.Append('\n');
                }
                prevGroup = group;
                sb.Append(item.Text).Append('\t').Append(item.Code).Append('\t').Append(item.Weight).Append('\n');
            }
            return sb.ToString();
        }

        public static List<KaomojiItem> LoadKaomoji(string text, out string issue)
        {
            issue = null;
            List<KaomojiItem> items = new List<KaomojiItem>();
            int line = 0;
            using (StringReader reader = new StringReader(text ?? ""))
            {
                string rawLine;
                while ((rawLine = reader.ReadLine()) != null)
                {
                    line++;
                    if (string.IsNullOrWhiteSpace(rawLine)) continue;
                    string[] parts = rawLine.Split('\t');
                    if (parts.Length != 2 || string.IsNullOrWhiteSpace(parts[0]))
                    {
                        if (issue == null) issue = "kaomoji.txt 第 " + line + " 行无法无损保存，请检查格式并重新加载。";
                        continue;
                    }

                    string word = parts[0].Trim();
                    string right = parts[1].Trim();
                    if (right.StartsWith(word + " ", StringComparison.Ordinal)) right = right.Substring(word.Length + 1).Trim();
                    else if (string.Equals(right, word, StringComparison.Ordinal)) right = "";
                    items.Add(new KaomojiItem { Word = word, Faces = right });
                }
            }
            return items;
        }

        public static string FormatKaomoji(IEnumerable<KaomojiItem> items)
        {
            StringBuilder sb = new StringBuilder();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (KaomojiItem item in items)
            {
                string word = (item.Word ?? "").Trim().Replace("\t", "");
                string faces = Regex.Replace((item.Faces ?? "").Trim().Replace("\t", " "), "\\s+", " ");
                if (string.IsNullOrEmpty(word) || string.IsNullOrEmpty(faces) || word.Contains("\n") || word.Contains("\r"))
                    throw new InvalidDataException("触发词或颜文字无效：" + word);
                if (!seen.Add(word)) throw new InvalidDataException("颜文字触发词重复：" + word);
                sb.Append(word).Append('\t').Append(word).Append(' ').Append(faces).Append('\n');
            }
            return sb.ToString();
        }
    }
}
