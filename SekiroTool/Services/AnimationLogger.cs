using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using SekiroTool.Interfaces;

namespace SekiroTool.Services;

/// <summary>
/// Writes every animation change of the locked-on target to a CSV file, with a precise wall-clock time, so a
/// screen recording made at the same time can be cut into one clip per animation.
///
/// The target is the last enemy locked on, even after the lock is lost, so it can run through a whole playthrough:
/// each row names its enemy, and it pauses during loading screens.
/// </summary>
public sealed class AnimationLogger(ITargetService targetService)
{
    // Milliseconds between reads; the timer resolution is raised to 1 ms while logging so this holds.
    private const int PollInterval = 2;

    private Thread? _thread;
    private volatile bool _running;
    private volatile bool _paused;

    /// <summary>While paused (a loading screen), nothing is read or written.</summary>
    public bool IsPaused
    {
        get => _paused;
        set => _paused = value;
    }

    public static string LogFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SekiroTool", "AnimationLogs");

    public bool IsRunning => _running;

    /// <summary>Start a new log file and return its path.</summary>
    public string Start()
    {
        Stop();
        Directory.CreateDirectory(LogFolder);
        string path = Path.Combine(LogFolder, $"{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.csv");
        _running = true;
        _thread = new Thread(() => Run(path))
        {
            IsBackground = true,
            Name = "Animation logger",
            Priority = ThreadPriority.AboveNormal
        };
        _thread.Start();
        return path;
    }

    public void Stop()
    {
        _running = false;
        _thread?.Join(1000);
        _thread = null;
    }

    private void Run(string path)
    {
        TimeBeginPeriod(1);
        try
        {
            using var writer = new StreamWriter(path, false, new UTF8Encoding(false)) { NewLine = "\n" };
            // new_target is 1 on the first row of a target (a new lock-on, or after a loading screen): that animation
            // was already playing, so it didn't start at that time.
            writer.WriteLine("unix_ms,npc_id,act,kengeki_act,animation,new_target");
            nint lastTarget = 0;
            int lastAnimation = int.MinValue;
            while (_running)
            {
                if (_paused)
                {
                    lastTarget = 0;
                    Thread.Sleep(50);
                    continue;
                }

                nint target = targetService.GetTargetChrIns();
                if (target != 0)
                {
                    int animation = targetService.GetCurrentAnimation();
                    if (animation != lastAnimation || target != lastTarget)
                    {
                        string time = NowUnixMs().ToString("F3", CultureInfo.InvariantCulture);
                        int newTarget = target != lastTarget ? 1 : 0;
                        writer.WriteLine(
                            $"{time},{targetService.GetCharacterId()},{targetService.GetLastAct()},{targetService.GetLastKengekiAct()},{animation},{newTarget}");
                        writer.Flush();
                        lastAnimation = animation;
                        lastTarget = target;
                    }
                }

                Thread.Sleep(PollInterval);
            }
        }
        finally
        {
            TimeEndPeriod(1);
        }
    }

    // DateTime.UtcNow on .NET Framework only moves every 1-16 ms; this clock is precise to well under a millisecond.
    private static double NowUnixMs()
    {
        GetSystemTimePreciseAsFileTime(out long fileTime);
        return (fileTime - 116444736000000000L) / 10000.0;
    }

    [DllImport("kernel32.dll")]
    private static extern void GetSystemTimePreciseAsFileTime(out long fileTime);

    [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    private static extern uint TimeBeginPeriod(uint milliseconds);

    [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
    private static extern uint TimeEndPeriod(uint milliseconds);
}
