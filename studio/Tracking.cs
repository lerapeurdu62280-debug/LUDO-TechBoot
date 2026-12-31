using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

// WinNTSetup can expose a Win32 progress control for the current phase.
// Never infer a completion percentage from elapsed time or bytes written.
static class Telemetry
{
    delegate bool Callback(IntPtr window, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Callback callback, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, Callback callback, IntPtr data);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder name, int size);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd, int cmd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr value);
    [StructLayout(LayoutKind.Sequential)] struct Counters { public ulong reads, writes, other, readBytes, writeBytes, otherBytes; }
    [DllImport("kernel32.dll")] static extern bool GetProcessIoCounters(IntPtr process, out Counters counters);
    static string Class(IntPtr h) { var s = new StringBuilder(160); GetClassName(h, s, s.Capacity); return s.ToString(); }
    static long Read(IntPtr h, uint msg, int arg) => SendMessageTimeout(h, msg, arg, 0, 2, 120, out var n) == 0 ? -1 : n.ToInt64();
    internal static double? Percentage(IntPtr bar)
    {
        var low = Read(bar, 0x407, 1); var high = Read(bar, 0x407, 0); var pos = Read(bar, 0x408, 0);
        return low >= 0 && high > low && pos > low && pos <= high ? 100d * (pos - low) / (high - low) : null;
    }
    public static (double? percent, long bytes) Sample(Process p)
    {
        int id = p.Id; double? percent = null;
        EnumWindows((root, _) =>
        {
            GetWindowThreadProcessId(root, out var pid); if (pid != id) return true;
            // Leave any unexpected modal error dialogs accessible.
            bool hasBar = false;
            EnumChildWindows(root, (child, _) =>
            {
                if (Class(child).Contains("msctls_progress32", StringComparison.OrdinalIgnoreCase))
                {
                    hasBar = true; percent ??= Percentage(child);
                }
                return percent == null;
            }, 0);
            if (hasBar && IsWindowVisible(root)) ShowWindowAsync(root, 0);
            return true;
        }, 0);
        long bytes = GetProcessIoCounters(p.Handle, out var io) ? (long)io.writeBytes : 0;
        return (percent, bytes);
    }
}

public partial class Studio
{
    bool running;
    Border curtain;
    TextBlock phase, measure, time, trackLog;
    ProgressBar progress;
    int frozen;
    string steps = "";
    void StartTracking()
    {
        running = true; AllowDrop = false; steps = "";
        frozen = Page.Children.Count;
        for (int i = 0; i < frozen; i++) Page.Children[i].IsEnabled = false;
        curtain = PanelAt(0, 0, 1536, 1024, ColorOf("#E50A111D"), "#253952", 0);
        PanelAt(232, 167, 1072, 690, Fade("#1B304C", "#101B2C"), "#466889", 24);
        Txt("DÉPLOIEMENT    /    " + mode, 293, 222, 750, 21, true, "#77DFFF");
        time = Txt("00:00:00", 1082, 220, 170, 23, true);
        Txt(selected?.Name ?? "Windows NT 5.x", 293, 269, 954, 43, true);
        Txt($"Disque {disk.Id}   •   Windows {win.Letter}   •   Démarrage {boot.Letter}   •   " + Path.GetFileName(file), 294, 342, 949, 23, false, "#CCDEF4");
        phase = Txt("Préparation", 294, 428, 660, 28, true);
        measure = Txt("", 930, 433, 313, 22, false, "#98E6FF"); measure.TextAlignment = TextAlignment.Right;
        progress = Put(new ProgressBar { Minimum = 0, Maximum = 100, Foreground = ColorOf("#23C7FF"), Background = ColorOf("#324965"), BorderThickness = new(0), IsIndeterminate = true }, 294, 490, 948, 15);
        trackLog = Txt("", 295, 542, 946, 21, false, "#C5DBF8"); trackLog.Height = 172;
        Txt("Ne débranchez pas le disque. Aucun redémarrage automatique.", 295, 758, 960, 22, false, "#98B6DB");
    }
    void Stage(string text)
    {
        Note(text); Set(phase, text);
        steps = DateTime.Now.ToString("HH:mm:ss") + "    " + text + "\n" + steps;
        Set(trackLog, string.Join("\n", steps.Split('\n').Take(5))); progress.IsIndeterminate = true; Set(measure, "");
    }
    void UpdateTracking(TimeSpan elapsed, double? percent, long bytes)
    {
        Set(time, elapsed.ToString(@"hh\:mm\:ss"));
        progress.IsIndeterminate = !percent.HasValue;
        if (percent.HasValue) progress.Value = percent.Value;
        Set(measure, percent.HasValue ? $"{percent:0.#} % de l’étape" : bytes > 0 ? Media.SizeOf(bytes) + " écrits par le moteur" : "Traitement en cours");
    }
    void StopTracking()
    {
        Page.Children.RemoveRange(frozen, Page.Children.Count - frozen);
        for (int i = 0; i < frozen; i++) Page.Children[i].IsEnabled = true;
        AllowDrop = true; running = false;
    }
    async Task<int> MonitorEngine(Process process)
    {
        var watch = Stopwatch.StartNew();
        var finished = process.WaitForExitAsync();
        while (!finished.IsCompleted)
        {
            try
            {
                var t = await Task.Run(() => Telemetry.Sample(process));
                UpdateTracking(watch.Elapsed, t.percent, t.bytes);
            }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
            {
                if (process.HasExited) break;
                UpdateTracking(watch.Elapsed, null, 0);
            }
            await Task.WhenAny(finished, Task.Delay(700));
        }
        await finished; return process.ExitCode;
    }
}

