using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;

public partial class Studio
{
    string[] DeploymentArgs(string resolved)
    {
        var args = Arguments().ToList();
        if (mode != kind) throw new IOException("Le mode ne correspond pas au support détecté.");
        if (mode == "NT6")
        {
            if (selected == null || catalog == null || !catalog.Items.Contains(selected)) throw new IOException("Choisissez une édition valide.");
            args.Add("/wimIndex:" + selected.Index);
            args.Add(disk.Style == "GPT" ? "/bcd:UEFI" : "/bcd:BIOS");
        }
        args[1] = "/source:" + resolved;
        args.Add("/silent"); args.Add("/setup");
        return args.ToArray();
    }
    static bool Admin => new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
    bool Confirm(string text)
    {
        var box = new Window
        {
            Owner = this,
            Icon = Icon,
            Title = "Confirmation d’installation",
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = ColorOf("#111F31"),
            Foreground = System.Windows.Media.Brushes.White,
            Width = Math.Min(730, SystemParameters.WorkArea.Width - 24),
            MaxHeight = SystemParameters.WorkArea.Height * .94,
            SizeToContent = SizeToContent.Height
        };
        var list = new StackPanel { Margin = new(28) };
        list.Children.Add(new TextBlock { Text = "Installer sur " + win.Letter + "  •  Disque " + disk.Id, FontSize = 26, FontWeight = FontWeights.Bold });
        list.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 16, Margin = new(0, 18, 0, 14) });
        string phrase = "INSTALLER " + win.Letter;
        list.Children.Add(new TextBlock { Text = "Des données peuvent être perdues. Les fichiers de démarrage seront modifiés. Vérifiez vos sauvegardes et utilisez une source de confiance.\n\nPour autoriser l’écriture, saisissez " + phrase, TextWrapping = TextWrapping.Wrap, FontSize = 16, Foreground = ColorOf("#FFD49D") });
        var input = new TextBox { FontSize = 19, Padding = new(10), Margin = new(0, 10, 0, 14) };
        var go = new Button { Content = "Installer maintenant", Style = (Style)FindResource(typeof(Button)), IsEnabled = false, Height = 46, Background = ColorOf("#075EC8"), FontSize = 19 };
        var cancel = new Button { Content = "Annuler", Style = (Style)FindResource(typeof(Button)), IsCancel = true, Height = 44, FontSize = 17, Margin = new(0, 8, 0, 0) };
        input.TextChanged += (_, _) => go.IsEnabled = input.Text == phrase;
        go.Click += (_, _) => box.DialogResult = true;
        list.Children.Add(input); list.Children.Add(go); list.Children.Add(cancel);
        box.Content = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; return box.ShowDialog() == true;
    }
    async void Review()
    {
        if (running || busy || scanning || file != "" && kind == "") return;
        if (file == "") { PickFile(); return; }
        if (mode == "NT6" && selected == null) { ChooseEdition(); return; }
        if (mode != kind || mode is not ("NT5" or "NT6")) { Info("Support à vérifier", "La structure du support ne permet pas une installation silencieuse fiable. Choisissez un WIM, ESD, SWM ou la racine d’un CD NT5."); return; }
        if (win == null) { PickPart(false); return; }
        if (boot == null) { PickPart(true); return; }
        if (!File.Exists(engine)) { Settings(); return; }
        try
        {
            var args = DeploymentArgs(file);
            var summary = disk.Label + "  •  " + disk.Style + "\n\n" + (selected?.Label ?? "Windows NT 5.x") + "\n" + file +
             "\n\nDémarrage   " + boot.Label + "\nWindows   " + win.Label + "\nPilotes   " + (drivers == "" ? "Aucun" : drivers) + "\nFichier de réponses   " + (answer == "" ? "Aucun" : answer) +
             "\n\nMoteur   " + engine + "\nMode silencieux, sans formatage ni redémarrage demandé par Studio.";
            if (!Admin)
            {
                if (Menu("Droits administrateur requis", summary + "\n\nRouvrez Studio en administrateur. Vous devrez resélectionner l’édition, les options et les partitions.", "Relancer Studio en administrateur") == 0)
                {
                    var si = new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = true, Verb = "runas" }; si.ArgumentList.Add(file);
                    Process.Start(si); Close();
                }
                return;
            }
            CheckVolumes();
            if (!Confirm(summary)) return;
            await Deploy(args);
        }
        catch (Exception e) { Note(e.Message); Info("Installation interrompue", e.Message); }
    }
    void CheckVolumes()
    {
        if (disk.Style is not ("GPT" or "MBR") || win.Letter == Environment.SystemDirectory[..2] || boot.Letter == Environment.SystemDirectory[..2]) throw new IOException("Volume non autorisé.");
        foreach (var p in new[] { win, boot }.Distinct())
        {
            var root = p.Letter + @"\";
            if (Directory.EnumerateFileSystemEntries(root).Any(f => !new[] { "System Volume Information", "$RECYCLE.BIN" }.Contains(Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)))
                throw new IOException("Pour cette version, utilisez uniquement des partitions dédiées vides. " + p.Letter + " contient déjà des données.");
        }
        if (selected?.Bytes > new DriveInfo(win.Letter).AvailableFreeSpace) throw new IOException("Espace disponible insuffisant.");
    }
    async Task Deploy(string[] reviewed)
    {
        StartTracking();
        bool mounted = false; string result;
        try
        {
            Stage("Vérification de la source");
            string path = file;
            if (file.EndsWith(".iso", StringComparison.OrdinalIgnoreCase))
            {
                Stage("Ouverture de l’ISO en lecture seule");
                var mount = (await Media.Iso(file, false)).Trim();
                mounted = mount.StartsWith("+");
                if (mount.Length != 3 || mount[2] != ':' || !char.IsAsciiLetter(mount[1])) throw new IOException("Aucune lettre de lecteur ISO disponible.");
                var root = mount[1..] + @"\";
                path = mode == "NT6" ? Path.Combine(root, catalog.Inner) : root;
            }
            using var held = mode == "NT6" ? File.OpenRead(path) : null;
            if (mode == "NT6")
            {
                var verified = await Task.Run(() => Catalog.Load(path));
                if (!verified.Items.Contains(selected)) throw new IOException("Le contenu de l’image a changé.");
            }
            else if (!Directory.Exists(path) || await Media.Inspect(path) != "NT5") throw new IOException("Racine du CD NT5 invalide.");
            Stage("Contrôle des volumes");
            var current = (await Media.Disks()).SingleOrDefault(d => d.Id == disk.Id);
            if (current == null || current.Identity != disk.Identity || current.Name != disk.Name || current.Size != disk.Size || current.Style != disk.Style || !current.Parts.SequenceEqual(disk.Parts) || !reviewed.SequenceEqual(DeploymentArgs(file))) throw new IOException("La sélection a changé. Actualisez les disques.");
            CheckVolumes();
            // Fenêtre visible : caché, WinNTSetup restait ouvert après une erreur et Studio attendait sans fin.
            var si = new ProcessStartInfo(engine) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(engine) };
            foreach (var arg in DeploymentArgs(path)) si.ArgumentList.Add(arg);
            Stage("Déploiement de Windows");
            using var process = Process.Start(si);
            int code;
            try { code = await MonitorEngine(process); }
            finally { if (!process.HasExited) await process.WaitForExitAsync(); }
            Stage("Vérification des fichiers");
            result = ValidateResult(code, win.Letter + @"\", boot.Letter + @"\", mode, disk.Style);
            Note(result);
        }
        finally
        {
            if (mounted)
            {
                try { Stage("Libération de l’ISO"); await Media.Iso(file, true); }
                catch (Exception e) { Note("ISO toujours montée • " + e.Message); }
            }
            StopTracking();
        }
        Info("Bilan du déploiement", result + "\n\nConsultez le journal de session avant de redémarrer. Les étapes du premier démarrage se déroulent dans le nouveau Windows.");
        await Refresh();
    }
    static string ValidateResult(int code, string target, string system, string family, string scheme)
    {
        if (code != 0) throw new IOException($"Le moteur a renvoyé le code {code}. Vérifiez les journaux avant tout redémarrage.");
        string[] required = family == "NT5" ? [@"ntldr", @"boot.ini"] : scheme == "GPT" ? [@"EFI\Microsoft\Boot\BCD", @"EFI\Microsoft\Boot\bootmgfw.efi"] : [@"bootmgr", @"Boot\BCD"];
        bool files = family == "NT5" ? Directory.Exists(Path.Combine(target, "$WIN_NT$.~LS")) || File.Exists(Path.Combine(target, @"Windows\System32\ntoskrnl.exe")) : File.Exists(Path.Combine(target, @"Windows\System32\config\SYSTEM"));
        if (!files || !required.All(f => File.Exists(Path.Combine(system, f)))) throw new IOException("Le moteur s’est arrêté, mais les fichiers attendus sont incomplets. Déploiement non confirmé.");
        return "Moteur terminé avec le code 0. Les fichiers Windows et de démarrage attendus sont présents. Le démarrage reste à vérifier.";
    }
}
