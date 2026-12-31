using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Diagnostics;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Win32;

public partial class Studio
{
    int Menu(string title, string body, params string[] actions)
    {
        var box = new Window
        {
            Owner = this,
            Title = title,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = ColorOf("#101A29"),
            Foreground = Brushes.White,
            Width = Math.Min(700, SystemParameters.WorkArea.Width - 40),
            MaxHeight = SystemParameters.WorkArea.Height * .88,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            Icon = Icon
        };
        var list = new StackPanel { Margin = new(24) };
        list.Children.Add(new TextBlock { Text = title, FontSize = 26, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap });
        list.Children.Add(new TextBlock { Text = body, FontSize = 16, Foreground = ColorOf("#CBDDF4"), Margin = new(0, 12, 0, 18), TextWrapping = TextWrapping.Wrap });
        int pick = -1;
        foreach (var pair in actions.Append("Fermer").Select((v, i) => (v, i)))
        {
            var b = new Button { Content = new TextBlock { Text = pair.v, TextWrapping = TextWrapping.Wrap }, Style = (Style)FindResource(typeof(Button)), FontSize = 16, Padding = new(15, 9, 15, 9), Margin = new(0, 3, 0, 3) };
            if (pair.i == actions.Length) { b.IsCancel = true; b.BorderBrush = Brushes.Transparent; }
            else b.Click += (_, _) => { pick = pair.i; box.Close(); };
            list.Children.Add(b);
        }
        box.Content = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; box.ShowDialog(); return pick;
    }
    void Info(string t, string body) => Menu(t, body);
    void EngineLabel()
    {
        var exists = File.Exists(engine);
        Set(version, exists ? "●   WinNTSetup " + FileVersionInfo.GetVersionInfo(engine).ProductVersion : "○   Choisir le moteur");
        version.Foreground = ColorOf(exists ? "#8FEBC4" : "#FFC478"); version.ToolTip = engine;
    }
    void Settings()
    {
        switch (Menu("Paramètres", "WinDeploy Studio 0.2  •  Interface française\n\nMoteur de cette session\n" + engine + "\n\nL’analyse des images utilise 7-Zip. Les disques sont lus avec PowerShell. Les écritures nécessitent une confirmation explicite.", "Choisir WinNTSetup", "Rétablir le moteur par défaut"))
        {
            case 0: var f = new OpenFileDialog { Filter = "WinNTSetup|WinNTSetup*.exe" }; if (f.ShowDialog(this) == true) engine = f.FileName; break;
            case 1: engine = Engine; break;
        }
        EngineLabel();
    }
    void PickFile()
    {
        var f = new OpenFileDialog { Filter = "Images Windows|*.iso;*.wim;*.esd;*.swm|Tous les fichiers|*.*" };
        if (f.ShowDialog(this) == true) _ = Open(f.FileName);
    }
    void Images()
    {
        switch (Menu("Images Windows", file == "" ? "Sélectionnez un support officiel ou personnalisé." : file + "\n\n" + sub.Text, "Parcourir les images", "Choisir un dossier d’installation", "Retirer la source"))
        {
            case 0: PickFile(); break;
            case 1: var d = new OpenFolderDialog(); if (d.ShowDialog(this) == true) _ = Open(d.FolderName); break;
            case 2: request++; ResetEditions(); file = kind = mode = ""; Set(headline, "Sélectionner une image"); Set(sub, "ISO   •   WIM   •   ESD   •   SWM"); Set(source, "Déposez un fichier ici"); UpdateState(); break;
        }
    }
    async Task Open(string path)
    {
        if (Directory.Exists(path) && !new[] { "i386", "amd64" }.Any(f => File.Exists(Path.Combine(path, f, "txtsetup.sif"))))
        {
            path = new[] { "install.wim", "install.esd", "install.swm" }.Select(n => Path.Combine(path, "sources", n)).FirstOrDefault(File.Exists) ?? path;
        }
        int token = ++request;
        ResetEditions(); headline.FontSize = 41;
        file = path; kind = mode = "";
        Set(headline, "Analyse en cours…"); Set(source, Path.GetFileName(path.TrimEnd('\\'))); source.ToolTip = path;
        Set(sub, "Lecture des fichiers du support"); UpdateState();
        string family;
        try { family = await Media.Inspect(path); } catch (Exception ex) { family = "Manuel"; Note("Analyse incomplète • " + ex.Message); }
        if (token != request) return;
        kind = family; mode = kind is "NT5" or "NT6" ? kind : "";
        Set(headline, kind switch { "NT5" => "Windows NT 5.x", "NT6" => "Image Windows", "Mixte" => "Support multiversion", "Ancien" => "Windows ancien", _ => "Source personnalisée" });
        Set(sub, kind switch { "NT5" => "2000, XP ou Server 2003   •   Mode NT5", "NT6" => "Famille WIM / ESD   •   Mode NT6", "Ancien" => "Déploiement non pris en charge", _ => "Choisir le mode dans Options avancées" });
        if (family is "NT6" or "Mixte" or "Manuel" && File.Exists(path))
        {
            scanning = true; Set(sub, "Lecture des éditions…"); UpdateState();
            try
            {
                var result = await Task.Run(() => Catalog.Load(path));
                if (token != request) return;
                catalog = result; kind = mode = "NT6";
                editions.Visibility = Visibility.Visible;
                SelectEdition(result.Items.Length == 1 ? result.Items[0] : null);
                Note(result.Items.Length + " édition(s) trouvée(s)");
            }
            catch (Exception e)
            {
                if (token != request) return;
                catalogError = e.Message; Note("Catalogue • " + e.Message);
                Set(sub, "Catalogue non disponible");
                Label(editions, "Détails"); editions.Visibility = Visibility.Visible;
            }
            scanning = false;
        }
        Note(path + "  •  " + kind); UpdateState();
    }
    void Drivers()
    {
        switch (Menu("Pilotes", drivers == "" ? "Aucun dossier sélectionné." : drivers, "Choisir un dossier de pilotes", "Effacer la sélection"))
        {
            case 0: var d = new OpenFolderDialog(); if (d.ShowDialog(this) == true) drivers = d.FolderName; break;
            case 1: drivers = ""; break;
        }
    }
    void Answers()
    {
        switch (Menu("Personnalisation", answer == "" ? "Fichier de réponses facultatif. Utilisez uniquement des fichiers que vous avez vérifiés." : answer, "Choisir un fichier XML ou SIF", "Effacer la sélection"))
        {
            case 0: var f = new OpenFileDialog { Filter = "Fichier de réponses|*.xml;*.sif" }; if (f.ShowDialog(this) == true) answer = f.FileName; break;
            case 1: answer = ""; break;
        }
    }
    void Advanced()
    {
        var i = Menu("Options avancées", "Détection  •  " + kind + "\nMode  •  " + (mode == "" ? "À préciser" : mode) + "\n\nUn mode forcé ne garantit pas la compatibilité du support.", "Automatique", "NT5   ·   Windows 2000, XP ou Server 2003", "NT6   ·   Vista et versions ultérieures", "Pilotes", "Fichier de réponses");
        if (i == 3) Drivers();
        else if (i == 4) Answers();
        else if (i >= 0)
        {
            mode = i == 0 ? (kind is "NT5" or "NT6" ? kind : "") : "NT" + (4 + i);
            Set(sub, "Mode " + (mode == "" ? "à préciser" : mode) + "   •   Détection  " + kind); UpdateState();
        }
    }
    void Profiles()
    {
        switch (Menu("Profils", "Le profil conserve l’édition et les chemins de la source, des pilotes et du fichier de réponses. Les partitions sont toujours à sélectionner à nouveau.", "Charger un profil", "Enregistrer le profil"))
        {
            case 0: LoadProfile(); break;
            case 1:
                if (file == "") { Images(); return; }
                var s = new SaveFileDialog { Filter = "Profil JSON|*.json", FileName = "Déploiement.json" };
                if (s.ShowDialog(this) == true) File.WriteAllText(s.FileName, JsonSerializer.Serialize(new Profile(file, drivers, answer, selected), new JsonSerializerOptions { WriteIndented = true })); break;
        }
    }
    async void LoadProfile()
    {
        var f = new OpenFileDialog { Filter = "Profil JSON|*.json" };
        if (f.ShowDialog(this) != true) return;
        var p = JsonSerializer.Deserialize<Profile>(File.ReadAllText(f.FileName));
        if (p == null || !Path.IsPathFullyQualified(p.File) || p.Drivers == null || p.Answer == null) throw new Exception("Profil incomplet.");
        if (Menu("Charger le profil", p.File + "\nPilotes  •  " + p.Drivers + "\nRéponses  •  " + p.Answer, "Charger") != 0) return;
        drivers = p.Drivers; answer = p.Answer; boot = win = null; RenderDisk(); await Open(p.File);
        if (file == p.File && p.Choice != null && catalog?.Items.Contains(p.Choice) == true) SelectEdition(p.Choice);
    }
    async Task Refresh()
    {
        if (busy) return;
        busy = true; disk = null; disks = []; boot = win = null; RenderDisk(); Label(drive, "Recherche des disques…");
        try { disks = await Media.Disks(); disk = disks.FirstOrDefault(); Note(disks.Length + " disque(s) détecté(s)"); }
        catch (Exception e) { Note(e.Message); Info("Lecture des disques", e.Message); }
        finally { busy = false; RenderDisk(); }
    }
    void PickDisk()
    {
        if (busy) return;
        if (disks.Length == 0) { _ = Refresh(); return; }
        int i = Menu("Disque de destination", "Choisissez un disque à examiner. Aucune écriture ne sera effectuée.", disks.Select(d => d.Label + "  ·  " + d.Style).ToArray());
        if (i >= 0) { disk = disks[i]; boot = win = null; RenderDisk(); }
    }
    static bool Eligible(Part p, bool system) => !p.Locked && p.Letter.Length == 2 && (p.Fs == "NTFS" || system && p.Fs is "FAT32" or "FAT");
    void PickPart(bool system)
    {
        if (disk == null) { PickDisk(); return; }
        var parts = disk.Parts.Where(p => Eligible(p, system)).ToArray();
        int i = Menu(system ? "Partition de démarrage" : "Partition Windows", "Seuls les volumes compatibles avec une lettre et non protégés sont disponibles. Studio ne modifie pas les lettres de lecteur.", parts.Select(p => p.Label).Append("Effacer la sélection").ToArray());
        if (i >= 0) { var p = parts.ElementAtOrDefault(i); if (system) boot = p; else win = p; RenderDisk(); }
    }
    void RenderDisk()
    {
        Label(drive, disk?.Label ?? "Aucun disque disponible"); Set(style, disk?.Style ?? "—");
        Label(start, boot?.Label ?? "Sélectionner une partition"); Label(target, win?.Label ?? "Sélectionner une partition");
        map.Children.Clear(); map.ColumnDefinitions.Clear();
        foreach (var p in disk?.Parts ?? [])
        {
            var name = p.Name switch { "System" => "EFI", "Recovery" => "Récupération", "Reserved" => "Réservée", _ => p.Letter != "" ? "Volume " + p.Letter : p.Name };
            var b = new Button { Content = (p == win ? "✓  " : p == boot ? "◆  " : "") + name + "\n" + Media.SizeOf(p.Size), FontSize = disk.Parts.Length > 5 ? 16 : 21, FontWeight = FontWeights.SemiBold, Margin = new(2, 0, 2, 0), Padding = new(0), ToolTip = p.Label };
            b.Background = p == win ? Fade("#0967C8", "#072E88") : p.Name == "Recovery" ? Fade("#463598", "#221B60") : p == boot || p.Name == "System" ? Fade("#106473", "#07394A") : Fade("#254675", "#112843");
            b.BorderBrush = ColorOf(p == win ? "#26D6FF" : p.Name == "Recovery" ? "#A48BFF" : "#659ACD");
            b.Click += (_, _) =>
            {
                if (!Eligible(p, true)) { Info(name, p.Label + "\n\nCe volume est protégé, sans lettre ou sans système de fichiers compatible."); return; }
                int i = Menu(name, p.Label, Eligible(p, false) ? ["Démarrage", "Destination Windows"] : ["Démarrage"]);
                if (i == 0) boot = p; if (i == 1) win = p; RenderDisk();
            };
            Grid.SetColumn(b, map.ColumnDefinitions.Count);
            map.ColumnDefinitions.Add(new ColumnDefinition { MinWidth = 177, Width = new GridLength(Math.Max(0.18, (double)p.Size / Math.Max(1, disk.Size)), GridUnitType.Star) });
            map.Children.Add(b);
        }
        UpdateState();
    }
    void UpdateState()
    {
        string msg = file == "" ? "Sélectionnez une image" : kind == "" ? "Analyse en cours…" : mode == "" ? "Mode à préciser" : busy ? "Lecture des disques…" : win == null ? "Choisissez la partition Windows" : boot == null ? "Choisissez la partition de démarrage" : "✓   Sélection complète  •  " + mode;
        if (scanning) msg = "Lecture des éditions…";
        else if (mode == "NT6" && selected == null) msg = catalog == null ? "Catalogue à vérifier" : "Choisissez une édition";
        Set(status, msg); status.Foreground = ColorOf(msg.StartsWith("✓") ? "#73EDAF" : "#BDDAFF");
    }
}

