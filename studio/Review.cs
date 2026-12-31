using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Collections.Generic;

public partial class Studio
{
    string[] Arguments()
    {
        if (mode is not ("NT5" or "NT6") || disk == null || boot == null || win == null) throw new Exception("Sélection incomplète.");
        if (!Eligible(boot, true) || !Eligible(win, false) || !disk.Parts.Contains(boot) || !disk.Parts.Contains(win)) throw new Exception("Partition indisponible.");
        if (!File.Exists(file) && !Directory.Exists(file)) throw new Exception("Source introuvable.");
        if (mode == "NT5" && disk.Style == "GPT") throw new Exception("Cette version ne prépare pas de démarrage NT5 sur GPT. Utilisez un disque de test MBR en mode BIOS.");
        if (disk.Style == "GPT" && (boot.Fs != "FAT32" || boot.Name != "System")) throw new Exception("Sélectionnez une partition EFI FAT32 avec lettre sur le disque GPT. Studio n’en attribue aucune.");
        var a = new List<string> { mode, "/source:" + file, "/sysPart:" + boot.Letter, "/tempDrive:" + win.Letter };
        foreach (var path in new[] { file, drivers, answer, engine, AppContext.BaseDirectory }.Where(s => s != ""))
        {
            if (!Path.IsPathFullyQualified(path) || path.Contains('"') || path.Any(char.IsControl)) throw new Exception("Chemin incorrect.");
            if (path.StartsWith(win.Letter, StringComparison.OrdinalIgnoreCase)) throw new Exception("La destination contient la source, le programme ou un fichier de configuration.");
        }
        if (drivers != "") { if (!Directory.Exists(drivers)) throw new Exception("Dossier de pilotes introuvable."); a.Add("/drivers:" + drivers); }
        if (answer != "") { if (!File.Exists(answer)) throw new Exception("Fichier de réponses introuvable."); a.Add("/unattend:" + answer); }
        return a.ToArray();
    }
    async Task Test(string dir)
    {
        void Check(bool success, string detail) { if (!success) throw new Exception(detail); File.AppendAllText(Path.Combine(dir, "checks.txt"), detail + " OK\n"); }
        void Shot(string name)
        {
            Page.Measure(new(1536, 1024)); Page.Arrange(new Rect(0, 0, 1536, 1024)); Page.UpdateLayout();
            var bmp = new RenderTargetBitmap(1536, 1024, 96, 96, PixelFormats.Pbgra32); bmp.Render(Page);
            var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bmp)); using var fs = File.Create(Path.Combine(dir, name + ".png")); png.Save(fs);
        }
        disks = await Media.Disks(); disk = disks.FirstOrDefault(); RenderDisk();
        Check(disks.Length > 0, "Inventaire disques"); Check(disks.SelectMany(d => d.Parts).Any(p => p.Letter == Environment.SystemDirectory[..2] && p.Locked), "Protection système");
        Shot("accueil");
        Check(await Media.Inspect(Path.Combine(dir, "xp-folder")) == "NT5", "Dossier XP");
        var profile = new Profile("D:\\Images Windows\\Essai.iso", "D:\\Pilotes", "D:\\winnt.sif");
        Check(System.Text.Json.JsonSerializer.Deserialize<Profile>(System.Text.Json.JsonSerializer.Serialize(profile)) == profile, "Lecture du profil JSON");
        foreach (var pair in new[] { ("modern", "NT6"), ("other", "Manuel"), ("xp", "NT5") })
        {
            await Open(Path.GetFullPath(Path.Combine(dir, pair.Item1 + ".iso"))); Check(kind == pair.Item2, pair.Item1);
        }

        win = boot = new(1, "Basic", "W:", "NTFS", 30000000000, false); disk = new(9, "Disque de test", "MBR", win.Size, [win]);
        Check(Arguments().SequenceEqual(new[] { "NT5", "/source:" + file, "/sysPart:W:", "/tempDrive:W:" }), "Arguments sans installation");
        Check(!Eligible(win with { Locked = true }, false), "Exclusion volume protégé");
        RenderDisk(); Shot("xp-test");
        disk = disk with { Style = "GPT" };
        bool refused = false; try { Arguments(); } catch (Exception) { refused = true; }
        Check(refused, "Blocage NT5 sur GPT");
        await Open(Path.GetFullPath(Path.Combine(dir, "modern.iso")));
        boot = new(1, "System", "S:", "FAT32", 272629760, false);
        disk = disk with { Parts = [boot, win, new(3, "Recovery", "", "NTFS", 943718400, true)] };
        Check(Arguments()[2] == "/sysPart:S:", "EFI FAT32");
        RenderDisk(); Shot("modern-test");
        foreach (var f in new[] { "editions.wim", "multi.iso", "udf.iso" })
        {
            await Open(Path.GetFullPath(Path.Combine(dir, f)));
            Check(catalog?.Items.Length == 2 && selected == null, f + " • deux éditions " + catalogError);
            bool noChoice = false;
            try { DeploymentArgs(file); } catch (IOException) { noChoice = true; }
            Check(noChoice, "Aucune édition par défaut sur " + f);
            SelectEdition(catalog.Items[1]);
            var args = DeploymentArgs(file);
            Check(args.Contains("/wimIndex:2") && args.Contains("/setup") && args.Contains("/silent") && !args.Contains("/reboot"), "Transmission index 2 " + f);
        }
        Shot("edition");
        StartTracking(); Stage("Simulation • aucun disque modifié"); Stage("Déploiement de test");
        UpdateTracking(TimeSpan.FromSeconds(45), 46, 0); Shot("progression");
        Check(progress.Value == 46 && !progress.IsIndeterminate, "Barre déterminée");
        UpdateTracking(TimeSpan.FromSeconds(46), null, 104857600);
        Check(progress.IsIndeterminate, "Activité sans pourcentage");
        var fixture = @"Add-Type -AssemblyName System.Windows.Forms
$w=New-Object Windows.Forms.Form
$bar=New-Object Windows.Forms.ProgressBar
$w.Controls.Add($bar)
$null=$w.Handle
$null=$bar.Handle
$bar.Maximum=200
$bar.Value=74
$t=[Diagnostics.Stopwatch]::StartNew()
while($t.ElapsedMilliseconds -lt 2400){[Windows.Forms.Application]::DoEvents();Start-Sleep -Milliseconds 10}
$w.Dispose()
exit 17";
        var cmd = "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(fixture));
        using (var mock = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"), cmd) { CreateNoWindow = true, UseShellExecute = false }))
        {
            Check(await MonitorEngine(mock) == 17, "Suivi d’un processus de test");
            Check(progress.Value == 37, "Lecture de la barre Win32 d’un autre processus");
        }
        StopTracking();
        bool missing = false;
        try { ValidateResult(0, dir, dir, "NT6", "GPT"); } catch (IOException) { missing = true; }
        Check(missing, "Rejet faux succès");
        await Open(Path.GetFullPath(Path.Combine(dir, "xp.iso")));
        Check(selected == null && catalog == null, "Réinitialisation après changement de source");
    }
}

