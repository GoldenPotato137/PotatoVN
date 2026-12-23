using System.Diagnostics;
using System.Runtime.InteropServices;
using GalgameManager.Contracts.Services;
using GalgameManager.Enums;
using GalgameManager.Helpers;
using WindowsInput;
using WindowsInput.Native;

namespace GalgameManager.Models.BgTasks;

public class CallMagpieTask : BgTaskBase
{
    private const int MaxRetryCount = 15; // 最大重试次数
    public Galgame? Galgame { get; set; }
    public string ProcessName { get; set; } = null!;
    public bool HashFinished { get; set; }
    private Process? _process;

    public CallMagpieTask() { } // Just for serialization

    public CallMagpieTask(Galgame game, Process process)
    {
        Galgame = game;
        _process = process;
    }
    
    protected async override Task RecoverFromJsonInternal()
    {
        await Task.CompletedTask;
        _process = Process.GetProcessesByName(ProcessName).FirstOrDefault();
    }

    protected async override Task RunInternal()
    {
        if (Galgame is null) throw new PvnException("Galgame is null");
        if (_process is null)
        {
            _process = Process.GetProcessesByName(ProcessName).FirstOrDefault();
            if (_process is null) throw new PvnException("Process not found");
        }
        var magpiePath = await App.GetService<ILocalSettingsService>().ReadSettingAsync<string>(KeyValues.MagpiePath);
        if (string.IsNullOrEmpty(magpiePath)) throw new PvnException("CallMagpieTask_NoMagpiePath".GetLocalized());
        ChangeProgress(0, 1, "CallMagpieTask_LaunchingMagpie".GetLocalized());
        await MagpieHelper.LaunchMagpieAsync(magpiePath);

        if (_process.HasExited || HashFinished) return;
        ProcessName = _process.ProcessName;
        for (var retry = 0; retry < MaxRetryCount && !HashFinished; retry++)
        {
            try
            {
                // 每次重试刷新进程句柄缓存，解决窗口从启动画面切换为主窗口后句柄失效的问题
                _process.Refresh();
                if (_process.HasExited) return;
                ChangeProgress(0, 1, "CallMagpieTask_Trying".GetLocalized(retry));
                MagpieHelper.ExecuteMagpie(_process);
                HashFinished = true;
            }
            catch (MagpieHelper.MagpieNoMainWinException)
            {
                // 主窗口还没出现，等待一会儿
                await Task.Delay(1000);
            }
            catch (PvnException) when (retry < MaxRetryCount - 1)
            {
                // 窗口聚焦受前台锁短暂拒绝时允许重试，避免 0 重试直接失败
                await Task.Delay(1000);
            }
        }
        ChangeProgress(1 ,1, "CallMagpieTask_ProgressMsg".GetLocalized(Galgame.Name.Value!));
    }

    public override string Title => "CallMagpieTask_Title".GetLocalized();
}

public static class MagpieHelper
{
    // 用于将窗口置于前台的 API
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SetForegroundWindow(IntPtr hWnd);

    // 用于显示窗口 (如果窗口被最小化或隐藏)
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    private const int SW_RESTORE = 9; // 用于恢复窗口

    [DllImport("kernel32.dll")]
    static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();

    public static bool FocusProcessWindow(Process process)
    {
        process.Refresh();
        if (process.MainWindowHandle == IntPtr.Zero) throw new MagpieNoMainWinException("Main window handle is null");

        var hWnd = process.MainWindowHandle;

        // 若目标窗口已在前台，直接成功返回，无需强抢前台锁
        if (GetForegroundWindow() == hWnd)
            return true;

        var currentThreadId = GetCurrentThreadId();
        var foregroundThreadId = GetWindowThreadProcessId(GetForegroundWindow(), IntPtr.Zero);

        var attached = false;
        if (currentThreadId != foregroundThreadId && foregroundThreadId != 0)
            attached = AttachThreadInput(currentThreadId, foregroundThreadId, true);

        // 显示窗口 (如果它被最小化了)
        ShowWindow(hWnd, SW_RESTORE);

        // 将窗口置于前台，并在分离线程前立刻保存 Win32 错误码避免被覆盖为 0
        var success = SetForegroundWindow(hWnd);
        var lastError = success ? 0 : Marshal.GetLastWin32Error();
        if (attached)
            AttachThreadInput(currentThreadId, foregroundThreadId, false); // 分离线程输入
        if (!success)
            throw new PvnException("WindowHelper_FocusProcessWindow_Failed".GetLocalized(lastError));
        Thread.Sleep(200); // 等待一会确保焦点命令执行完成
        return success;
    }

    // 需要额外声明 GetWindowThreadProcessId
    [DllImport("user32.dll", SetLastError = true)]
    static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr ProcessId);

    public static void ExecuteMagpie(Process process)
    {
        if (process.MainWindowHandle == IntPtr.Zero) throw new MagpieNoMainWinException("MainWindowHandle is zero");
        if (!FocusProcessWindow(process)) throw new PvnException("FocusProcessWindow failed");
        List<int> shortcuts = App.GetService<ILocalSettingsService>()
            .ReadSettingAsync<List<int>>(KeyValues.MagpieHotkeys).Result ?? [];
        InputSimulator keyboard = new();
        // Press down all keys in the shortcut
        foreach (var shortcut in shortcuts)
            keyboard.Keyboard.KeyDown((VirtualKeyCode)shortcut);
        // Release all keys in the shortcut (in reverse order is a common practice, though not strictly necessary for all cases)
        for (var i = shortcuts.Count - 1; i >= 0; i--)
            keyboard.Keyboard.KeyUp((VirtualKeyCode)shortcuts[i]);
    }

    public static async Task LaunchMagpieAsync(string magpiePath)
    {
        Process[] processes = Process.GetProcesses();
        if (processes.Any(process => process.ProcessName.Equals("Magpie", StringComparison.OrdinalIgnoreCase))) return;
        ProcessStartInfo startInfo = new(magpiePath)
        {
            UseShellExecute = true,
            // WindowStyle = ProcessWindowStyle.Normal
        };
        Process.Start(startInfo);
        
        // 每隔200毫秒检测一次，最多等待5秒
        const int checkIntervalMs = 200;
        const int maxWaitTimeMs = 5000;
        var totalWaitTime = 0;
        
        while (totalWaitTime < maxWaitTimeMs)
        {
            await Task.Delay(checkIntervalMs);
            totalWaitTime += checkIntervalMs;
            
            // 检查 Magpie 进程是否已启动
            Process[] currentProcesses = Process.GetProcesses();
            if (currentProcesses.Any(process => process.ProcessName.Equals("Magpie", StringComparison.OrdinalIgnoreCase)))
            {
                await Task.Delay(500); // 等待500毫秒以确保焦点切换到游戏上
                return; // Magpie 已启动，立即返回
            }
        }
    }

    public class MagpieNoMainWinException(string msg) : PvnException(msg);
}