using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace HakimiPet
{
    public enum DesktopScene
    {
        None,
        Coding,
        VideoBrowsing,
        Gaming,
        Creative
    }

    public class DesktopContextSnapshot
    {
        public DesktopScene Scene;
        public string AppLabel;
        public float AudioPeak;
        public bool IsMusicPlaying;
        public int CpuPercent;
        public int RamPercent;
        public bool IsCpuHigh;
        public bool IsRamHigh;
        public IntPtr ForegroundHwnd;
    }

    /// <summary>
    /// 全桌面感知引擎（零外部依赖）：
    /// 1. Core Audio IAudioMeterInformation 实时采集系统音频峰值（听歌蹦迪踩节拍）；
    /// 2. GetSystemTimes + GlobalMemoryStatusEx 轻量采样 CPU / 内存负载；
    /// 3. GetForegroundWindow 识别当前活跃工作/娱乐场景与任意可趴窗目标窗口。
    /// </summary>
    public class DesktopMonitor : IDisposable
    {
        // -------------------- Core Audio COM Interop --------------------
        [ComImport]
        [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumeratorComObject { }

        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            int NotImpl1();
            [PreserveSig]
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppDevice);
        }

        [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig]
            int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        }

        [Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioMeterInformation
        {
            [PreserveSig]
            int GetPeakValue(out float pfPeak);
        }

        private static Guid IID_IAudioMeterInformation = new Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064");

        // -------------------- Win32 CPU / RAM / Window P/Invoke --------------------
        [StructLayout(LayoutKind.Sequential)]
        private struct FILETIME
        {
            public uint dwLowDateTime;
            public uint dwHighDateTime;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        private IAudioMeterInformation _audioMeter;
        private DateTime _lastAudioInitUtc = DateTime.MinValue;
        private DateTime _audioActiveSinceUtc = DateTime.MinValue;
        private DateTime _lastAudioPeakUtc = DateTime.MinValue;
        private float _smoothedPeak = 0f;

        private bool _hasPrevCpu = false;
        private ulong _prevIdle;
        private ulong _prevKernel;
        private ulong _prevUser;
        private int _cpuHighStreak = 0;
        private int _lastCpu = 0;
        private int _lastRam = 0;

        private readonly uint _selfPid;
        private IntPtr _lastExternalHwnd = IntPtr.Zero;
        private string _lastExternalApp = "";

        public IntPtr LastExternalHwnd { get { return _lastExternalHwnd; } }
        public string LastExternalApp { get { return _lastExternalApp; } }

        public DesktopMonitor()
        {
            _selfPid = (uint)Process.GetCurrentProcess().Id;
            TryInitAudioMeter();
        }

        private void TryInitAudioMeter()
        {
            _lastAudioInitUtc = DateTime.UtcNow;
            ReleaseAudioMeter();
            try
            {
                IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)(new MMDeviceEnumeratorComObject());
                IMMDevice device;
                // eRender = 0, eMultimedia = 1
                int hr = enumerator.GetDefaultAudioEndpoint(0, 1, out device);
                if (hr == 0 && device != null)
                {
                    object obj;
                    Guid iid = IID_IAudioMeterInformation;
                    // CLSCTX_ALL = 23
                    if (device.Activate(ref iid, 23, IntPtr.Zero, out obj) == 0 && obj != null)
                    {
                        _audioMeter = obj as IAudioMeterInformation;
                    }
                    Marshal.ReleaseComObject(device);
                }
                Marshal.ReleaseComObject(enumerator);
            }
            catch
            {
                _audioMeter = null;
            }
        }

        private void ReleaseAudioMeter()
        {
            if (_audioMeter != null)
            {
                try { Marshal.ReleaseComObject(_audioMeter); } catch { }
                _audioMeter = null;
            }
        }

        /// <summary>
        /// 60Hz 轻量调用：采样系统音频输出峰值（用于实时踩节拍）。
        /// </summary>
        public float SampleAudioPeak(out bool isMusicPlaying)
        {
            DateTime now = DateTime.UtcNow;
            if (_audioMeter == null && (now - _lastAudioInitUtc).TotalSeconds > 10.0)
            {
                TryInitAudioMeter();
            }

            float raw = 0f;
            if (_audioMeter != null)
            {
                try
                {
                    int hr = _audioMeter.GetPeakValue(out raw);
                    if (hr != 0)
                    {
                        ReleaseAudioMeter();
                        raw = 0f;
                    }
                }
                catch
                {
                    ReleaseAudioMeter();
                    raw = 0f;
                }
            }

            // Fast attack, smooth decay for bouncy beat response
            if (raw > _smoothedPeak) _smoothedPeak = _smoothedPeak * 0.35f + raw * 0.65f;
            else _smoothedPeak = _smoothedPeak * 0.84f + raw * 0.16f;

            if (raw > 0.032f)
            {
                _lastAudioPeakUtc = now;
                if (_audioActiveSinceUtc == DateTime.MinValue) _audioActiveSinceUtc = now;
            }
            else if ((now - _lastAudioPeakUtc).TotalSeconds > 2.6)
            {
                _audioActiveSinceUtc = DateTime.MinValue;
            }

            // Require at least 1.3s of continuous sound so short Windows notification dings don't trigger dance mode
            isMusicPlaying = (_audioActiveSinceUtc != DateTime.MinValue) &&
                             ((now - _audioActiveSinceUtc).TotalSeconds >= 1.3) &&
                             ((now - _lastAudioPeakUtc).TotalSeconds <= 2.6);

            return _smoothedPeak;
        }

        /// <summary>
        /// 低频调用（约每 1.5 秒一次）：采样 CPU / 内存负载与前台窗口场景。
        /// </summary>
        public DesktopContextSnapshot SampleSlowContext()
        {
            DesktopContextSnapshot snap = new DesktopContextSnapshot();
            SampleCpuAndRam(out _lastCpu, out _lastRam);
            snap.CpuPercent = _lastCpu;
            snap.RamPercent = _lastRam;

            if (_lastCpu >= 85) _cpuHighStreak++;
            else _cpuHighStreak = 0;

            snap.IsCpuHigh = (_cpuHighStreak >= 2);
            snap.IsRamHigh = (_lastRam >= 88);

            bool music;
            snap.AudioPeak = SampleAudioPeak(out music);
            snap.IsMusicPlaying = music;

            ClassifyForegroundWindow(snap);
            return snap;
        }

        private void SampleCpuAndRam(out int cpuPct, out int ramPct)
        {
            cpuPct = _lastCpu;
            ramPct = _lastRam;

            try
            {
                FILETIME idleFt, kernelFt, userFt;
                if (GetSystemTimes(out idleFt, out kernelFt, out userFt))
                {
                    ulong idle = ToUInt64(idleFt);
                    ulong kernel = ToUInt64(kernelFt);
                    ulong user = ToUInt64(userFt);

                    if (_hasPrevCpu)
                    {
                        ulong dIdle = idle - _prevIdle;
                        ulong dKernel = kernel - _prevKernel;
                        ulong dUser = user - _prevUser;
                        ulong total = dKernel + dUser;
                        if (total > 0)
                        {
                            double busy = (double)(total - dIdle) / (double)total;
                            cpuPct = (int)Math.Round(Math.Max(0.0, Math.Min(100.0, busy * 100.0)));
                        }
                    }
                    _prevIdle = idle;
                    _prevKernel = kernel;
                    _prevUser = user;
                    _hasPrevCpu = true;
                }
            }
            catch { }

            try
            {
                MEMORYSTATUSEX mem = new MEMORYSTATUSEX();
                mem.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                if (GlobalMemoryStatusEx(ref mem))
                {
                    ramPct = (int)mem.dwMemoryLoad;
                }
            }
            catch { }
        }

        private static ulong ToUInt64(FILETIME ft)
        {
            return (((ulong)ft.dwHighDateTime) << 32) | ft.dwLowDateTime;
        }

        private void ClassifyForegroundWindow(DesktopContextSnapshot snap)
        {
            snap.Scene = DesktopScene.None;
            snap.AppLabel = "";
            snap.ForegroundHwnd = IntPtr.Zero;

            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return;

                StringBuilder cls = new StringBuilder(64);
                GetClassName(fg, cls, 64);
                string cn = cls.ToString();
                if (cn == "Progman" || cn == "WorkerW" || cn == "Shell_TrayWnd") return;

                uint pid;
                GetWindowThreadProcessId(fg, out pid);
                if (pid == 0 || pid == _selfPid) return;

                string procName = "";
                try
                {
                    using (Process p = Process.GetProcessById((int)pid))
                    {
                        procName = (p.ProcessName ?? "").ToLowerInvariant();
                    }
                }
                catch { return; }

                if (string.IsNullOrEmpty(procName) || procName == "explorer") return;

                snap.ForegroundHwnd = fg;
                _lastExternalHwnd = fg;
                _lastExternalApp = procName;

                StringBuilder titleSb = new StringBuilder(256);
                GetWindowText(fg, titleSb, 256);
                string titleLower = titleSb.ToString().ToLowerInvariant();

                // 1. Gaming processes
                if (procName.Contains("deltaforce") || procName.StartsWith("df_") ||
                    procName.Contains("yuanshen") || procName.Contains("genshin") ||
                    procName.Contains("starrail") || procName.Contains("valorant") ||
                    procName == "cs2" || procName == "dota2" || procName == "league of legends" ||
                    procName.Contains("eldenring") || procName.Contains("cyberpunk") ||
                    procName.Contains("minecraft") || procName.Contains("palworld") ||
                    procName.Contains("wukong") || procName.Contains("r5apex"))
                {
                    snap.Scene = DesktopScene.Gaming;
                    snap.AppLabel = "游戏";
                    return;
                }

                // 2. Coding / IDE / Terminal
                if (procName == "code" || procName == "cursor" || procName == "devenv" ||
                    procName == "idea64" || procName == "pycharm64" || procName == "rider64" ||
                    procName == "webstorm64" || procName == "goland64" || procName == "clion64" ||
                    procName == "windowsterminal" || procName == "wt" || procName == "powershell" ||
                    procName == "pwsh" || procName == "cmd" || procName == "antigravity" ||
                    procName == "sublime_text" || procName == "notepad++")
                {
                    snap.Scene = DesktopScene.Coding;
                    snap.AppLabel = procName;
                    return;
                }

                // 3. Creative / 3D / Video Editing
                if (procName == "blender" || procName == "photoshop" || procName == "premiere" ||
                    procName == "adobe premiere pro" || procName == "afterfx" ||
                    procName.Contains("jianying") || procName.Contains("capcut") ||
                    procName == "figma" || procName == "resolve" || procName == "krita" ||
                    procName == "obs64")
                {
                    snap.Scene = DesktopScene.Creative;
                    snap.AppLabel = procName;
                    return;
                }

                // 4. Browser video/entertainment detection (local-only, never logged or stored)
                if (procName == "chrome" || procName == "msedge" || procName == "firefox" ||
                    procName == "brave" || procName == "opera" || procName == "vivaldi")
                {
                    if (titleLower.Contains("bilibili") || titleLower.Contains("哔哩哔哩") ||
                        titleLower.Contains("youtube") || titleLower.Contains("抖音") ||
                        titleLower.Contains("douyin") || titleLower.Contains("twitch") ||
                        titleLower.Contains("爱奇艺") || titleLower.Contains("腾讯视频") ||
                        titleLower.Contains("小红书"))
                    {
                        snap.Scene = DesktopScene.VideoBrowsing;
                        snap.AppLabel = "刷视频";
                        return;
                    }
                }
            }
            catch { }
        }

        public void Dispose()
        {
            ReleaseAudioMeter();
        }
    }
}
