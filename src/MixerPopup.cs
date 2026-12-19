using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MicDotMixer
{
    public static class DwmRound
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

        public static void Apply(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int pref = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(hwnd, 33, ref pref, sizeof(int));
            }
            catch { }
        }
    }

    // Minimal WASAPI COM interop for real per-app volume control
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    internal class MMDeviceEnumeratorCom { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IMMDeviceCollection ppDevices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceCollection
    {
        int GetCount(out uint pcDevices);
        int Item(uint nDevice, out IMMDevice ppDevice);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDevice
    {
        int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        int OpenPropertyStore(int stgmAccess, out IntPtr ppProperties);
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(IntPtr pNotify);
        int UnregisterControlChangeNotify(IntPtr pNotify);
        int GetChannelCount(out uint pnChannelCount);
        int SetMasterVolumeLevel(float fLevelDB, IntPtr pguidEventContext);
        int SetMasterVolumeLevelScalar(float fLevel, IntPtr pguidEventContext);
        int GetMasterVolumeLevel(out float pfLevelDB);
        int GetMasterVolumeLevelScalar(out float pfLevel);
        int SetChannelVolumeLevel(uint nChannel, float fLevelDB, IntPtr pguidEventContext);
        int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, IntPtr pguidEventContext);
        int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
        int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, IntPtr pguidEventContext);
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionManager2
    {
        int GetAudioSessionControl(IntPtr AudioSessionGuid, uint StreamFlags, out IntPtr SessionControl);
        int GetSimpleAudioVolume(IntPtr AudioSessionGuid, uint StreamFlags, out ISimpleAudioVolume AudioVolume);
        int GetSessionEnumerator(out IAudioSessionEnumerator SessionEnum);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionEnumerator
    {
        int GetCount(out int SessionCount);
        int GetSession(int SessionCount, out IAudioSessionControl2 Session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionControl2
    {
        int GetState(out int pRetVal);
        int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string Value, IntPtr EventContext);
        int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string Value, IntPtr EventContext);
        int GetGroupingParam(out Guid pRetVal);
        int SetGroupingParam(ref Guid Override, IntPtr EventContext);
        int RegisterAudioSessionNotification(IntPtr NewNotifications);
        int UnregisterAudioSessionNotification(IntPtr NewNotifications);
        int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string pRetVal);
        int GetProcessId(out uint pRetVal);
        int IsSystemSoundsSession();
        int SetDuckingPreference([MarshalAs(UnmanagedType.Bool)] bool optOut);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ISimpleAudioVolume
    {
        int SetMasterVolume(float fLevel, IntPtr EventContext);
        int GetMasterVolume(out float pfLevel);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, IntPtr EventContext);
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
    }

    public sealed class AudioSessionItem
    {
        public string Id { get; set; }
        public string EndpointId { get; set; }
        public uint ProcessId { get; set; }
        public List<uint> ProcessIds { get; set; }
        public string ProcessKey { get; set; }
        public string DisplayName { get; set; }
        public float Volume { get; set; }
        public bool Muted { get; set; }
        public bool IsMaster { get; set; }
        public bool IsActive { get; set; }
        public Icon AppIcon { get; set; }
        public Color AccentColor { get; set; }

        public AudioSessionItem()
        {
            ProcessIds = new List<uint>();
        }
    }

    public static class WasapiMixerBackend
    {
        private static readonly Guid IID_IAudioSessionManager2 = typeof(IAudioSessionManager2).GUID;
        private static readonly Guid IID_IAudioEndpointVolume = typeof(IAudioEndpointVolume).GUID;

        public static List<AudioSessionItem> GetSessions(bool demoMode)
        {
            if (demoMode)
            {
                return new List<AudioSessionItem>
                {
                    new AudioSessionItem { Id = "master", DisplayName = "主输出音量", Volume = 0.72f, Muted = false, IsMaster = true, IsActive = true, AccentColor = Color.FromArgb(0, 122, 255) },
                    new AudioSessionItem { Id = "demo-meeting", ProcessId = 101, DisplayName = "腾讯会议 · 语音", Volume = 0.85f, Muted = false, IsActive = true, AccentColor = Color.FromArgb(52, 199, 89) },
                    new AudioSessionItem { Id = "demo-browser", ProcessId = 102, DisplayName = "浏览器 · 视频网页", Volume = 0.42f, Muted = false, IsActive = true, AccentColor = Color.FromArgb(255, 149, 0) },
                    new AudioSessionItem { Id = "demo-music", ProcessId = 103, DisplayName = "音乐播放器", Volume = 0.60f, Muted = true, IsActive = true, AccentColor = Color.FromArgb(175, 82, 222) }
                };
            }

            var list = new List<AudioSessionItem>();
            IMMDeviceEnumerator en = null;
            IMMDevice defaultDev = null;
            IMMDeviceCollection col = null;
            try
            {
                en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                string defaultId = string.Empty;
                if (en.GetDefaultAudioEndpoint(0, 1, out defaultDev) == 0 && defaultDev != null)
                {
                    defaultDev.GetId(out defaultId);
                    object epObj = null;
                    Guid epId = IID_IAudioEndpointVolume;
                    if (defaultDev.Activate(ref epId, 23, IntPtr.Zero, out epObj) == 0 && epObj is IAudioEndpointVolume)
                    {
                        var ep = (IAudioEndpointVolume)epObj;
                        float vol = 1f;
                        bool muted = false;
                        ep.GetMasterVolumeLevelScalar(out vol);
                        ep.GetMute(out muted);
                        list.Add(new AudioSessionItem
                        {
                            Id = "master",
                            EndpointId = defaultId,
                            DisplayName = "系统主输出",
                            Volume = Math.Max(0f, Math.Min(1f, vol)),
                            Muted = muted,
                            IsMaster = true,
                            IsActive = true,
                            AccentColor = Color.FromArgb(0, 122, 255)
                        });
                        Marshal.ReleaseComObject(epObj);
                    }
                }

                // Scan ALL active render endpoints so apps outputting to secondary speakers/headphones are always listed!
                if (en.EnumAudioEndpoints(0, 1, out col) == 0 && col != null)
                {
                    uint devCount = 0;
                    col.GetCount(out devCount);
                    var seen = new HashSet<string>();
                    bool addedSys = false;

                    for (uint d = 0; d < devCount; d++)
                    {
                        IMMDevice dev = null;
                        try
                        {
                            if (col.Item(d, out dev) != 0 || dev == null) continue;
                            string epDevId = string.Empty;
                            dev.GetId(out epDevId);

                            object mgrObj = null;
                            Guid mgrId = IID_IAudioSessionManager2;
                            if (dev.Activate(ref mgrId, 23, IntPtr.Zero, out mgrObj) != 0 || !(mgrObj is IAudioSessionManager2)) continue;

                            var mgr = (IAudioSessionManager2)mgrObj;
                            IAudioSessionEnumerator sen = null;
                            if (mgr.GetSessionEnumerator(out sen) == 0 && sen != null)
                            {
                                int count = 0;
                                sen.GetCount(out count);
                                for (int i = 0; i < count; i++)
                                {
                                    IAudioSessionControl2 ctrl = null;
                                    try
                                    {
                                        if (sen.GetSession(i, out ctrl) != 0 || ctrl == null) continue;
                                        uint pid = 0;
                                        ctrl.GetProcessId(out pid);
                                        int state = 0;
                                        ctrl.GetState(out state); // 1 = Active, 0 = Inactive, 2 = Expired
                                        if (state == 2) continue;

                                        string dispRaw = string.Empty;
                                        try { ctrl.GetDisplayName(out dispRaw); } catch { }
                                        bool isSys = (pid == 0) || (!string.IsNullOrEmpty(dispRaw) && dispRaw.IndexOf("AudioSrv.Dll", StringComparison.OrdinalIgnoreCase) >= 0);

                                        if (isSys)
                                        {
                                            // Only include system sounds from the default endpoint (once)
                                            if (addedSys || (!string.IsNullOrEmpty(defaultId) && epDevId != defaultId)) continue;
                                            addedSys = true;
                                        }

                                        string key = isSys ? "sys" : (epDevId + "|app:" + ResolveProcessKey(pid, ctrl));
                                        if (seen.Contains(key))
                                        {
                                            // Merge additional PIDs belonging to the same app (e.g. multi-process browsers/games)
                                            for (int k = 0; k < list.Count; k++)
                                            {
                                                if (list[k].Id == key)
                                                {
                                                    if (pid > 0 && !list[k].ProcessIds.Contains(pid)) list[k].ProcessIds.Add(pid);
                                                    if (state == 1)
                                                    {
                                                        list[k].IsActive = true;
                                                        list[k].AccentColor = Color.FromArgb(16, 185, 129);
                                                    }
                                                    break;
                                                }
                                            }
                                            continue;
                                        }

                                        var simple = ctrl as ISimpleAudioVolume;
                                        if (simple == null) continue;

                                        float vol = 1f;
                                        bool muted = false;
                                        simple.GetMasterVolume(out vol);
                                        simple.GetMute(out muted);

                                        string name = isSys ? "系统提示音" : ResolveFriendlyName(pid, ctrl);
                                        if (string.IsNullOrWhiteSpace(name)) name = "音频应用 (" + pid + ")";

                                        Icon icon = isSys ? null : TryExtractIcon(pid, ctrl);
                                        seen.Add(key);
                                        var item = new AudioSessionItem
                                        {
                                            Id = key,
                                            EndpointId = epDevId,
                                            ProcessId = pid,
                                            ProcessKey = isSys ? "sys" : ResolveProcessKey(pid, ctrl),
                                            DisplayName = name,
                                            Volume = Math.Max(0f, Math.Min(1f, vol)),
                                            Muted = muted,
                                            IsMaster = false,
                                            IsActive = (state == 1),
                                            AppIcon = icon,
                                            AccentColor = state == 1 ? Color.FromArgb(16, 185, 129) : Color.FromArgb(120, 134, 154)
                                        };
                                        if (pid > 0) item.ProcessIds.Add(pid);
                                        list.Add(item);
                                    }
                                    catch { }
                                    finally
                                    {
                                        if (ctrl != null) Marshal.ReleaseComObject(ctrl);
                                    }
                                }
                                Marshal.ReleaseComObject(sen);
                            }
                            Marshal.ReleaseComObject(mgrObj);
                        }
                        catch { }
                        finally
                        {
                            if (dev != null) Marshal.ReleaseComObject(dev);
                        }
                    }
                }
            }
            catch { }
            finally
            {
                if (col != null) Marshal.ReleaseComObject(col);
                if (defaultDev != null) Marshal.ReleaseComObject(defaultDev);
                if (en != null) Marshal.ReleaseComObject(en);
            }

            // Sort: master first, then active apps, then inactive apps, then system sounds
            list.Sort((a, b) =>
            {
                if (a.IsMaster != b.IsMaster) return a.IsMaster ? -1 : 1;
                if ((a.Id == "sys") != (b.Id == "sys")) return a.Id == "sys" ? 1 : -1;
                if (a.IsActive != b.IsActive) return a.IsActive ? -1 : 1;
                return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        public static bool SetVolumeAndMute(AudioSessionItem item, float volume, bool muted, bool demoMode)
        {
            volume = Math.Max(0f, Math.Min(1f, volume));
            item.Volume = volume;
            item.Muted = muted;
            if (demoMode) return true;

            IMMDeviceEnumerator en = null;
            IMMDeviceCollection col = null;
            try
            {
                en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                if (item.IsMaster)
                {
                    IMMDevice dev = null;
                    if (en.GetDefaultAudioEndpoint(0, 1, out dev) == 0 && dev != null)
                    {
                        object epObj = null;
                        Guid epId = IID_IAudioEndpointVolume;
                        if (dev.Activate(ref epId, 23, IntPtr.Zero, out epObj) == 0 && epObj is IAudioEndpointVolume)
                        {
                            var ep = (IAudioEndpointVolume)epObj;
                            ep.SetMasterVolumeLevelScalar(volume, IntPtr.Zero);
                            ep.SetMute(muted, IntPtr.Zero);
                            Marshal.ReleaseComObject(epObj);
                            Marshal.ReleaseComObject(dev);
                            return true;
                        }
                        Marshal.ReleaseComObject(dev);
                    }
                    return false;
                }

                if (en.EnumAudioEndpoints(0, 1, out col) != 0 || col == null) return false;
                uint devCount = 0;
                col.GetCount(out devCount);
                bool applied = false;
                for (uint d = 0; d < devCount; d++)
                {
                    IMMDevice dev = null;
                    try
                    {
                        if (col.Item(d, out dev) != 0 || dev == null) continue;
                        string epDevId = string.Empty;
                        dev.GetId(out epDevId);
                        if (!string.IsNullOrEmpty(item.EndpointId) && epDevId != item.EndpointId) continue;

                        object mgrObj = null;
                        Guid mgrId = IID_IAudioSessionManager2;
                        if (dev.Activate(ref mgrId, 23, IntPtr.Zero, out mgrObj) != 0 || !(mgrObj is IAudioSessionManager2)) continue;
                        var mgr = (IAudioSessionManager2)mgrObj;
                        IAudioSessionEnumerator sen = null;
                        if (mgr.GetSessionEnumerator(out sen) == 0 && sen != null)
                        {
                            int count = 0;
                            sen.GetCount(out count);
                            for (int i = 0; i < count; i++)
                            {
                                IAudioSessionControl2 ctrl = null;
                                try
                                {
                                    if (sen.GetSession(i, out ctrl) != 0 || ctrl == null) continue;
                                    uint pid = 0;
                                    ctrl.GetProcessId(out pid);
                                    bool match = false;
                                    if (item.Id == "sys")
                                    {
                                        string dispRaw = string.Empty;
                                        try { ctrl.GetDisplayName(out dispRaw); } catch { }
                                        match = (pid == 0) || (!string.IsNullOrEmpty(dispRaw) && dispRaw.IndexOf("AudioSrv.Dll", StringComparison.OrdinalIgnoreCase) >= 0);
                                    }
                                    else
                                    {
                                        match = (pid == item.ProcessId)
                                            || (item.ProcessIds != null && item.ProcessIds.Contains(pid))
                                            || (!string.IsNullOrEmpty(item.ProcessKey) && ResolveProcessKey(pid, ctrl) == item.ProcessKey);
                                    }
                                    if (!match) continue;
                                    var simple = ctrl as ISimpleAudioVolume;
                                    if (simple != null)
                                    {
                                        simple.SetMasterVolume(volume, IntPtr.Zero);
                                        simple.SetMute(muted, IntPtr.Zero);
                                        applied = true;
                                    }
                                }
                                catch { }
                                finally
                                {
                                    if (ctrl != null) Marshal.ReleaseComObject(ctrl);
                                }
                            }
                            Marshal.ReleaseComObject(sen);
                        }
                        Marshal.ReleaseComObject(mgrObj);
                    }
                    catch { }
                    finally
                    {
                        if (dev != null) Marshal.ReleaseComObject(dev);
                    }
                }
                return applied;
            }
            catch { }
            finally
            {
                if (col != null) Marshal.ReleaseComObject(col);
                if (en != null) Marshal.ReleaseComObject(en);
            }
            return false;
        }

        private static string ResolveProcessKey(uint pid, IAudioSessionControl2 ctrl)
        {
            if (pid > 0)
            {
                try
                {
                    using (var p = Process.GetProcessById((int)pid))
                    {
                        if (!string.IsNullOrWhiteSpace(p.ProcessName)) return p.ProcessName.Trim().ToLowerInvariant();
                    }
                }
                catch { }
            }
            try
            {
                string sid;
                if (ctrl.GetSessionIdentifier(out sid) == 0 && !string.IsNullOrWhiteSpace(sid))
                {
                    int exeIdx = sid.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
                    if (exeIdx > 0)
                    {
                        int slash = sid.LastIndexOf('\\', exeIdx);
                        if (slash >= 0) return sid.Substring(slash + 1, exeIdx - slash - 1).ToLowerInvariant();
                    }
                    return sid.ToLowerInvariant();
                }
            }
            catch { }
            return "pid-" + pid;
        }

        private static string ResolveFriendlyName(uint pid, IAudioSessionControl2 ctrl)
        {
            string rawName = string.Empty;
            try
            {
                if (pid > 0)
                {
                    using (var p = Process.GetProcessById((int)pid))
                    {
                        rawName = (p.ProcessName ?? string.Empty).Trim();
                        string mapped = MapFriendlyName(rawName);
                        if (mapped != null) return mapped;
                        string title = p.MainWindowTitle;
                        if (!string.IsNullOrWhiteSpace(title) && title.Length <= 20) return title;
                        if (!string.IsNullOrWhiteSpace(rawName)) return rawName;
                    }
                }
            }
            catch { }
            try
            {
                string disp;
                if (ctrl.GetDisplayName(out disp) == 0 && !string.IsNullOrWhiteSpace(disp) && !disp.StartsWith("@")) return disp;
            }
            catch { }
            // Fallback: extract executable name from WASAPI session identifier (handles UWP & elevated processes)
            string key = ResolveProcessKey(pid, ctrl);
            string mappedKey = MapFriendlyName(key);
            if (mappedKey != null) return mappedKey;
            if (!string.IsNullOrEmpty(key) && !key.StartsWith("pid-") && key.Length <= 24) return key;
            return string.Empty;
        }

        private static string MapFriendlyName(string procName)
        {
            if (string.IsNullOrWhiteSpace(procName)) return null;
            switch (procName.Trim().ToLowerInvariant())
            {
                case "chrome": return "Google Chrome";
                case "msedge": return "Microsoft Edge";
                case "firefox": return "Firefox 浏览器";
                case "brave": return "Brave 浏览器";
                case "opera": return "Opera 浏览器";
                case "wechat": case "weixin": return "微信";
                case "qq": return "QQ";
                case "dingtalk": return "钉钉";
                case "feishu": case "lark": return "飞书";
                case "cloudmusic": return "网易云音乐";
                case "qqmusic": return "QQ 音乐";
                case "kugou": return "酷狗音乐";
                case "spotify": return "Spotify";
                case "wemeetapp": return "腾讯会议";
                case "zoom": return "Zoom";
                case "teams": case "ms-teams": return "Microsoft Teams";
                case "discord": return "Discord";
                case "code": return "VS Code";
                case "bililive": case "bilibili": return "哔哩哔哩";
                case "potplayermini64": case "potplayermini": return "PotPlayer";
                case "vlc": return "VLC 播放器";
                case "steam": return "Steam";
                case "obs64": case "obs32": return "OBS Studio";
                default: return null;
            }
        }

        private static Icon TryExtractIcon(uint pid, IAudioSessionControl2 ctrl)
        {
            if (pid > 0)
            {
                try
                {
                    using (var p = Process.GetProcessById((int)pid))
                    {
                        string file = p.MainModule.FileName;
                        if (!string.IsNullOrEmpty(file)) return Icon.ExtractAssociatedIcon(file);
                    }
                }
                catch { }
            }
            try
            {
                string iconPath;
                if (ctrl.GetIconPath(out iconPath) == 0 && !string.IsNullOrWhiteSpace(iconPath))
                {
                    string clean = iconPath.Split(',')[0].Trim().Trim('"');
                    if (System.IO.File.Exists(clean)) return Icon.ExtractAssociatedIcon(clean);
                }
            }
            catch { }
            return null;
        }
    }

    public sealed class MixerPopupForm : Form
    {
        private readonly bool _demoMode;
        private readonly Timer _animTimer;
        private readonly Timer _refreshTimer;
        private List<AudioSessionItem> _sessions = new List<AudioSessionItem>();
        private int _dragIndex = -1;
        private int _hoverRow = -1;
        private bool _closing;
        private double _animP;
        private int _anchorCenterX;
        private int _anchorBottomY;
        private int _targetY;
        private int _startY;
        private Rectangle _closeRect;
        private bool _darkStyle = true;
        private Color _themeTop = Color.FromArgb(30, 34, 44);
        private Color _themeBot = Color.FromArgb(20, 23, 30);
        private Color _themeAccent = Color.FromArgb(0, 122, 255);
        private string _themeSubtitle = "";

        public void SetThemePalette(bool isDark, Color topCol, Color botCol, Color accentCol, string subtitle)
        {
            _darkStyle = isDark;
            _themeTop = topCol;
            _themeBot = botCol;
            _themeAccent = accentCol;
            _themeSubtitle = subtitle ?? "";
            BackColor = botCol;
            if (Visible) Invalidate();
        }

        public MixerPopupForm(bool demoMode)
        {
            _demoMode = demoMode;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            Width = 344;
            Height = 260;

            _animTimer = new Timer { Interval = 16 };
            _animTimer.Tick += OnAnimTick;

            _refreshTimer = new Timer { Interval = 1200 };
            _refreshTimer.Tick += (s, e) => { if (Visible && !_closing && _dragIndex < 0) RefreshSessions(); };

            Deactivate += (s, e) => { if (Visible && !_closing) SmoothHide(); };

            var unused = Handle;
            DwmRound.Apply(Handle);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        public void SetDarkTheme(bool isDark)
        {
            _darkStyle = isDark;
            _themeTop = isDark ? Color.FromArgb(30, 34, 44) : Color.FromArgb(254, 255, 255);
            _themeBot = isDark ? Color.FromArgb(20, 23, 30) : Color.FromArgb(242, 246, 252);
            _themeAccent = Color.FromArgb(0, 122, 255);
            _themeSubtitle = "";
            BackColor = isDark ? Color.FromArgb(24, 28, 36) : Color.FromArgb(248, 250, 253);
            if (Visible) Invalidate();
        }

        public void RefreshSessions()
        {
            _sessions = WasapiMixerBackend.GetSessions(_demoMode);
            int targetH = Math.Max(148, 62 + Math.Max(1, _sessions.Count) * 58 + 16);
            if (Height != targetH) Height = targetH;
            Invalidate();
        }

        public void ToggleNearCapsule(Rectangle capsuleBounds, bool isDark)
        {
            ToggleNearCapsule(capsuleBounds, isDark, isDark ? Color.FromArgb(30, 34, 44) : Color.FromArgb(254, 255, 255), isDark ? Color.FromArgb(20, 23, 30) : Color.FromArgb(242, 246, 252), Color.FromArgb(0, 122, 255), "");
        }

        public void ToggleNearCapsule(Rectangle capsuleBounds, bool isDark, Color topCol, Color botCol, Color accentCol, string subtitle)
        {
            if (Visible && !_closing)
            {
                SmoothHide();
                return;
            }
            SetThemePalette(isDark, topCol, botCol, accentCol, subtitle);
            RefreshSessions();

            Rectangle wa = Screen.FromRectangle(capsuleBounds).WorkingArea;
            _anchorCenterX = capsuleBounds.Left + capsuleBounds.Width / 2;
            int x = Math.Max(wa.Left + 10, Math.Min(_anchorCenterX - Width / 2, wa.Right - Width - 10));
            bool openAbove = (capsuleBounds.Bottom + 8 + Height > wa.Bottom) && (capsuleBounds.Top - Height - 8 >= wa.Top);
            _anchorBottomY = openAbove ? (capsuleBounds.Top - Height - 8) : (capsuleBounds.Bottom + 6);
            _targetY = _anchorBottomY;
            _startY = openAbove ? (_targetY + 18) : (_targetY - 18);

            Location = new Point(x, _startY);
            Opacity = 0.02;
            _closing = false;
            _animP = 0.0;
            Show();
            Activate();
            DwmRound.Apply(Handle);
            _animTimer.Start();
            _refreshTimer.Start();
        }

        public void SmoothHide()
        {
            if (_closing || !Visible) return;
            _closing = true;
            _animP = 1.0;
            _animTimer.Start();
        }

        private void OnAnimTick(object sender, EventArgs e)
        {
            if (!_closing)
            {
                _animP = Math.Min(1.0, _animP + 0.09);
                double ease = 1.0 - Math.Pow(1.0 - _animP, 5.0);
                Top = (int)Math.Round(_startY + (_targetY - _startY) * ease);
                Opacity = Math.Min(0.97, ease);
                if (_animP >= 1.0)
                {
                    _animTimer.Stop();
                    Opacity = 0.97;
                }
            }
            else
            {
                _animP = Math.Max(0.0, _animP - 0.14);
                double ease = 1.0 - Math.Pow(1.0 - _animP, 3.0);
                Top = (int)Math.Round(_targetY + (_startY - _targetY) * (1.0 - ease));
                Opacity = Math.Max(0.0, ease * 0.97);
                if (_animP <= 0.0)
                {
                    _animTimer.Stop();
                    _refreshTimer.Stop();
                    Hide();
                }
            }
        }

        private Rectangle GetRowRect(int idx) { return new Rectangle(14, 54 + idx * 58, Width - 28, 50); }
        private Rectangle GetMuteBtnRect(int idx) { var r = GetRowRect(idx); return new Rectangle(r.X + 8, r.Y + 9, 32, 32); }
        private Rectangle GetSliderRect(int idx) { var r = GetRowRect(idx); return new Rectangle(r.X + 48, r.Y + 24, r.Width - 102, 14); }

        private void UpdateVolumeFromX(int idx, int mouseX)
        {
            if (idx < 0 || idx >= _sessions.Count) return;
            var sl = GetSliderRect(idx);
            float v = (float)(mouseX - sl.Left) / Math.Max(1, sl.Width);
            v = Math.Max(0f, Math.Min(1f, v));
            var item = _sessions[idx];
            bool unmute = v > 0.01f ? false : item.Muted;
            WasapiMixerBackend.SetVolumeAndMute(item, v, unmute, _demoMode);
            Invalidate(GetRowRect(idx));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (_closeRect.Contains(e.Location)) { SmoothHide(); return; }

            for (int i = 0; i < _sessions.Count; i++)
            {
                if (GetMuteBtnRect(i).Contains(e.Location))
                {
                    var item = _sessions[i];
                    WasapiMixerBackend.SetVolumeAndMute(item, item.Volume, !item.Muted, _demoMode);
                    Invalidate(GetRowRect(i));
                    return;
                }
                if (GetSliderRect(i).InflateAndReturn(6, 10).Contains(e.Location))
                {
                    _dragIndex = i;
                    Capture = true;
                    UpdateVolumeFromX(i, e.X);
                    return;
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragIndex >= 0)
            {
                UpdateVolumeFromX(_dragIndex, e.X);
                return;
            }
            int nextHover = -1;
            for (int i = 0; i < _sessions.Count; i++)
            {
                if (GetRowRect(i).Contains(e.Location)) { nextHover = i; break; }
            }
            if (nextHover != _hoverRow)
            {
                _hoverRow = nextHover;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_dragIndex >= 0)
            {
                _dragIndex = -1;
                Capture = false;
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            for (int i = 0; i < _sessions.Count; i++)
            {
                if (GetRowRect(i).Contains(e.Location))
                {
                    var item = _sessions[i];
                    float next = item.Volume + Math.Sign(e.Delta) * 0.05f;
                    WasapiMixerBackend.SetVolumeAndMute(item, next, next <= 0.005f, _demoMode);
                    Invalidate(GetRowRect(i));
                    return;
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Color bgTop = _themeTop;
            Color bgBot = _themeBot;
            Color borderCol = _darkStyle ? Color.FromArgb(90, _themeAccent) : Color.FromArgb(140, _themeAccent);
            Color fgMain = _darkStyle ? Color.FromArgb(244, 248, 255) : Color.FromArgb(34, 30, 44);
            Color fgSub = _darkStyle ? Color.FromArgb(166, 178, 204) : Color.FromArgb(112, 102, 122);
            Color rowBg = _darkStyle ? Color.FromArgb(26, 255, 255, 255) : Color.FromArgb(230, 255, 255, 255);
            Color trackBg = _darkStyle ? Color.FromArgb(52, 255, 255, 255) : Color.FromArgb(222, 222, 236);

            using (var br = new LinearGradientBrush(ClientRectangle, bgTop, bgBot, 90f))
            {
                g.FillRectangle(br, ClientRectangle);
            }
            using (var pen = new Pen(borderCol, 1.5f))
            {
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }

            // Header
            using (var fH = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold))
            using (var bH = new SolidBrush(fgMain))
            {
                g.DrawString("分控混音 · 应用音量", fH, bH, 18, 16);
            }
            string subTxt = !string.IsNullOrEmpty(_themeSubtitle) ? _themeSubtitle : (_demoMode ? "演示模式" : "点图标静音 · 滚轮微调");
            using (var fSub = new Font("Microsoft YaHei UI", 8.0f))
            using (var bSub = new SolidBrush(fgSub))
            {
                g.DrawString(subTxt, fSub, bSub, 174, 20);
            }

            _closeRect = new Rectangle(Width - 36, 14, 24, 24);
            using (var fX = new Font("Segoe UI", 10.5f, FontStyle.Bold))
            using (var bX = new SolidBrush(fgSub))
            {
                g.DrawString("×", fX, bX, _closeRect, new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
            }

            if (_sessions.Count == 0)
            {
                using (var fEmpty = new Font("Microsoft YaHei UI", 9.5f))
                using (var bEmpty = new SolidBrush(fgSub))
                {
                    g.DrawString("当前没有正在发声的应用", fEmpty, bEmpty, new RectangleF(14, 68, Width - 28, 50), new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
                }
                return;
            }

            for (int i = 0; i < _sessions.Count; i++)
            {
                var item = _sessions[i];
                var rr = GetRowRect(i);
                var mr = GetMuteBtnRect(i);
                var sr = GetSliderRect(i);

                using (var rPath = RoundRect(rr, 12))
                using (var rBr = new SolidBrush(i == _hoverRow ? (_darkStyle ? Color.FromArgb(40, 255, 255, 255) : Color.FromArgb(236, 242, 250)) : rowBg))
                {
                    g.FillPath(rBr, rPath);
                }

                // Mute / App icon button
                Color iconFill = item.Muted ? Color.FromArgb(235, 77, 61) : item.AccentColor;
                using (var mPath = RoundRect(mr, 10))
                using (var mBr = new SolidBrush(Color.FromArgb(item.Muted ? 45 : 34, iconFill)))
                {
                    g.FillPath(mBr, mPath);
                }
                if (item.AppIcon != null && !item.Muted)
                {
                    g.DrawIcon(item.AppIcon, new Rectangle(mr.X + 7, mr.Y + 7, 18, 18));
                }
                else
                {
                    using (var spPen = new Pen(item.Muted ? Color.FromArgb(255, 118, 110) : fgMain, 1.6f))
                    {
                        g.DrawPolygon(spPen, new[]
                        {
                            new Point(mr.X + 10, mr.Y + 13), new Point(mr.X + 14, mr.Y + 13),
                            new Point(mr.X + 19, mr.Y + 9), new Point(mr.X + 19, mr.Y + 23),
                            new Point(mr.X + 14, mr.Y + 19), new Point(mr.X + 10, mr.Y + 19)
                        });
                        if (item.Muted) g.DrawLine(spPen, mr.X + 9, mr.Y + 23, mr.X + 23, mr.Y + 9);
                    }
                }

                // App name
                using (var fName = new Font("Microsoft YaHei UI", 9.0f, item.IsMaster ? FontStyle.Bold : FontStyle.Regular))
                using (var bName = new SolidBrush(item.Muted ? fgSub : fgMain))
                {
                    g.DrawString(item.DisplayName, fName, bName, new RectangleF(rr.X + 48, rr.Y + 5, rr.Width - 102, 20), new StringFormat { Trimming = StringTrimming.EllipsisCharacter });
                }

                // Slider track & fill
                int th = 6;
                var tr = new Rectangle(sr.X, sr.Y + (sr.Height - th) / 2, sr.Width, th);
                using (var tPath = RoundRect(tr, 3))
                using (var tBr = new SolidBrush(trackBg))
                {
                    g.FillPath(tBr, tPath);
                }
                float effVol = item.Muted ? 0f : item.Volume;
                int fw = Math.Max(0, (int)Math.Round(tr.Width * effVol));
                if (fw >= 6)
                {
                    var fr = new Rectangle(tr.X, tr.Y, fw, th);
                    using (var fPath = RoundRect(fr, 3))
                    using (var fBr = new SolidBrush(item.AccentColor))
                    {
                        g.FillPath(fBr, fPath);
                    }
                }
                // Slider knob
                int kx = tr.X + fw - 7;
                int ky = tr.Y - 4;
                using (var kBr = new SolidBrush(Color.White))
                using (var kPen = new Pen(Color.FromArgb(65, 0, 0, 0), 1f))
                {
                    g.FillEllipse(kBr, kx, ky, 14, 14);
                    g.DrawEllipse(kPen, kx, ky, 14, 14);
                }

                // Percentage label
                string pct = item.Muted ? "静音" : string.Format("{0}%", (int)Math.Round(item.Volume * 100));
                using (var fPct = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold))
                using (var bPct = new SolidBrush(item.Muted ? Color.FromArgb(255, 118, 110) : fgSub))
                {
                    g.DrawString(pct, fPct, bPct, new RectangleF(rr.Right - 50, rr.Y + 14, 44, 24), new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center });
                }
            }
        }

        private static GraphicsPath RoundRect(Rectangle r, int rad)
        {
            var p = new GraphicsPath();
            int d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    internal static class RectExt
    {
        public static Rectangle InflateAndReturn(this Rectangle r, int dx, int dy)
        {
            return new Rectangle(r.X - dx, r.Y - dy, r.Width + dx * 2, r.Height + dy * 2);
        }
    }
}
