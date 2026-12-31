using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

record Part(int Id, string Name, string Letter, string Fs, long Size, bool Locked)
{
    public string Label => (Letter.Length > 0 ? Letter : Name) + "  ·  " + Fs + "  ·  " + Media.SizeOf(Size) + (Locked ? "  (protégée)" : "");
}
record Disk(int Id, string Name, string Style, long Size, Part[] Parts, string Identity = "")
{
    public string Label => $"Disque {Id}   •   {Name}   •   {Media.SizeOf(Size)}";
}
record Profile(string File, string Drivers, string Answer, Edition Choice = null);
static class Media
{
    public static string SizeOf(long n) => n < 1073741824 ? $"{n / 1048576d:0.#} Mo" : $"{n / 1073741824d:0.#} Go";
    static async Task<string> Run(string exe, params string[] args)
    {
        var si = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8 };
        foreach (var a in args) si.ArgumentList.Add(a);
        using var p = Process.Start(si);
        var output = p.StandardOutput.ReadToEndAsync();
        var errors = p.StandardError.ReadToEndAsync();
        await Task.WhenAny(p.WaitForExitAsync(), Task.Delay(30000));
        if (!p.HasExited) { p.Kill(true); throw new Exception("Délai dépassé."); }
        if (p.ExitCode != 0) throw new Exception((await errors).Trim() is { Length: > 0 } e ? e : "Lecture impossible.");
        return await output;
    }
    // WinPE n'a ni PowerShell ni le module de stockage : disques et ISO passent par Windows directement (voir Natif.cs).
    public static Task<string> Iso(string path, bool release) => Task.Run(() => Natif.Iso(path, release));
    public static Task<Disk[]> Disks() => Task.Run(Natif.Disques);
    public static async Task<string> Inspect(string path)
    {
        if (Directory.Exists(path))
        {
            if (new[] { "i386", "amd64" }.Any(f => File.Exists(Path.Combine(path, f, "txtsetup.sif")))) return "NT5";
            return "Manuel";
        }
        if (!File.Exists(path)) throw new Exception("Source introuvable.");
        var zip = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "7-Zip", "7z.exe");
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (!File.Exists(zip)) return "Manuel";
        if (ext is ".wim" or ".esd" or ".swm")
        {
            var header = new byte[8];
            using var stream = File.OpenRead(path);
            return stream.Read(header) == 8 && header.AsSpan().SequenceEqual("MSWIM\0\0\0"u8) ? "NT6" : "Manuel";
        }
        var listing = await Run(zip, "l", "-ba", "-slt", "-sccUTF-8", "-p-", "--", path);
        var paths = listing.Split('\n').Where(s => s.StartsWith("Path = ")).Select(s => s[7..].Trim().Replace('\\', '/').ToLowerInvariant()).ToArray();
        bool xp = paths.Any(s => Regex.IsMatch(s, @"(^|/)(i386|amd64)/txtsetup\.sif$"));
        bool nt = paths.Any(s => Regex.IsMatch(s, @"(^|/)install\.(wim|esd|swm)$"));
        if (xp && nt) return "Mixte";
        if (xp) return "NT5";
        if (nt) return "NT6";
        if (paths.Any(s => s.EndsWith("precopy1.cab") || s.EndsWith("winnt.exe"))) return "Ancien";
        return "Manuel";
    }
}
