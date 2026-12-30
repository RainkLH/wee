using System.Runtime.InteropServices;

namespace wee.Launcher.Services;

internal static class NativeMethods
{
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_TOPMOST = 0x0008;
    public const int WS_EX_TRANSPARENT = 0x00000020;
    public const int WS_EX_LAYERED = 0x00080000;
    public const int WS_EX_NOACTIVATE = 0x08000000;

    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_SHOWWINDOW = 0x0040;

    public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    public static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);

    #region Clipboard format listener

    /// <summary>现代剪切板通知消息（WM_USER+31），由 AddClipboardFormatListener 投递，无需手动转发。</summary>
    public const int WM_CLIPBOARDUPDATE = 0x081F;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool AddClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

    /// <summary>
    /// 剪切板代数：每次剪切板内容变化就 +1。用途是**轮询兜底**——万一 `WM_CLIPBOARDUPDATE`
    /// 因为环境原因（跨桌面/远程会话/被安全软件干预等）没有投递给我们，靠这个计数器仍然能
    /// 知道"剪切板确实变了"，从而不漏记录。调用代价极低（不含句柄、无用户对象）。
    /// </summary>
    [DllImport("user32.dll")]
    public static extern uint GetClipboardSequenceNumber();

    #endregion

    #region Foreground window

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    /// <summary>不受前台锁限制的兜底切换（SetForegroundWindow 失败时使用）。</summary>
    [DllImport("user32.dll")]
    public static extern void SwitchToThisWindow(IntPtr hWnd, bool fAltTab);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr lpdwProcessId);

    [DllImport("user32.dll")]
    public static extern IntPtr GetShellWindow();

    /// <summary>取任意窗口的进程 ID；失败返回 0。</summary>
    public static uint GetWindowProcessId(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero) return 0;
        GetWindowThreadProcessId(hWnd, out uint pid);
        return pid;
    }

    /// <summary>取当前前台窗口的进程 ID；失败返回 0。</summary>
    public static uint GetForegroundProcessId()
    {
        return GetWindowProcessId(GetForegroundWindow());
    }

    /// <summary>该窗口是否属于当前进程（用于跳过 wee 自己的窗口）。</summary>
    public static bool IsOwnWindow(IntPtr hWnd) => GetWindowProcessId(hWnd) == (uint)Environment.ProcessId;

    #endregion

    #region SendInput

    public const ushort VK_CONTROL = 0x11;
    public const ushort VK_V = 0x56;
    public const uint KEYEVENTF_KEYUP = 0x0002;

    public enum INPUT_TYPE : uint
    {
        MOUSE = 0,
        KEYBOARD = 1,
        HARDWARE = 2,
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    // MOUSEINPUT / HARDWAREINPUT 是 INPUTUNION 的成员，用于保证 union 尺寸与 Win32 定义一致
    // （x64 上 SendInput 会校验 cbSize，尺寸不符直接失败），并非冗余声明。
    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct INPUTUNION
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT
    {
        public INPUT_TYPE type;
        public INPUTUNION U;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    /// <summary>注入一次完整的 Ctrl+V（按下 Ctrl → 按下 V → 松开 V → 松开 Ctrl）。</summary>
    public static bool SendCtrlV()
    {
        var inputs = new INPUT[4];

        inputs[0].type = INPUT_TYPE.KEYBOARD;
        inputs[0].U.ki = new KEYBDINPUT { wVk = VK_CONTROL };

        inputs[1].type = INPUT_TYPE.KEYBOARD;
        inputs[1].U.ki = new KEYBDINPUT { wVk = VK_V };

        inputs[2].type = INPUT_TYPE.KEYBOARD;
        inputs[2].U.ki = new KEYBDINPUT { wVk = VK_V, dwFlags = KEYEVENTF_KEYUP };

        inputs[3].type = INPUT_TYPE.KEYBOARD;
        inputs[3].U.ki = new KEYBDINPUT { wVk = VK_CONTROL, dwFlags = KEYEVENTF_KEYUP };

        return SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>()) == inputs.Length;
    }

    /// <summary>
    /// 把前台窗口切到 hWnd：优先 SetForegroundWindow，被前台锁拒绝时退到 SwitchToThisWindow。
    /// 返回是否真的切成功（调用方据此决定要不要发 Ctrl+V）。
    /// </summary>
    public static bool TrySetForeground(IntPtr hWnd)
    {
        if (hWnd == IntPtr.Zero || !IsWindow(hWnd)) return false;

        if (SetForegroundWindow(hWnd)) return true;

        // 前台锁拒绝：用 AttachThreadInput 把自己挂到目标线程的输入队列再试一次
        uint foreThread = GetWindowThreadProcessId(GetForegroundWindow(), IntPtr.Zero);
        uint thisThread = GetCurrentThreadId();
        if (foreThread != 0 && foreThread != thisThread && AttachThreadInput(foreThread, thisThread, true))
        {
            try
            {
                if (SetForegroundWindow(hWnd)) return true;
            }
            finally
            {
                AttachThreadInput(foreThread, thisThread, false);
            }
        }

        SwitchToThisWindow(hWnd, true);
        return GetForegroundWindow() == hWnd;
    }

    #endregion
}