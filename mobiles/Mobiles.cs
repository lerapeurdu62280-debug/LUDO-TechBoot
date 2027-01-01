// LUDO Mobiles : l'établi téléphones et tablettes du technicien (Windows et Live Windows).
//   LUDOMobiles.exe                          ouvre la fenêtre
//   LUDOMobiles.exe /essai                   vérifie les lectures (code 0 = tout va bien)
//   LUDOMobiles.exe /apercu out.png android|iphone|attente     dessine la fenêtre sans l'ouvrir
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Xml;
using Forms = System.Windows.Forms;
using Chemin = System.IO.Path;

// ---------- Lecture des réponses d'Android et des sauvegardes iPhone ----------

static class Lecture
{
    public static List<string[]> Appareils(string sortie)
    {
        var l = new List<string[]>();
        foreach (var ligne in sortie.Split('\n'))
        {
            var m = Regex.Match(ligne.Trim(), @"^(\S+)\s+(device|unauthorized|offline|recovery|sideload)\b");
            if (m.Success) l.Add(new[] { m.Groups[1].Value, m.Groups[2].Value });
        }
        return l;
    }

    public static Dictionary<string, string> Proprietes(string getprop)
    {
        var d = new Dictionary<string, string>();
        foreach (Match m in Regex.Matches(getprop, @"^\[([^\]]+)\]: \[([^\]]*)\]", RegexOptions.Multiline)) d[m.Groups[1].Value] = m.Groups[2].Value;
        return d;
    }

    public static Dictionary<string, string> Batterie(string dumpsys)
    {
        var d = new Dictionary<string, string>();
        foreach (Match m in Regex.Matches(dumpsys, @"^\s*([A-Za-z ]+):\s*(\S+)\s*$", RegexOptions.Multiline)) d[m.Groups[1].Value.Trim()] = m.Groups[2].Value;
        return d;
    }

    public static string Sante(string code)
    {
        switch (code)
        {
            case "2": return "Bonne";
            case "3": return "Surchauffe";
            case "4": return "Morte";
            case "5": return "Surtension";
            case "6": return "En défaut";
            case "7": return "Trop froide";
            default: return "Non communiquée";
        }
    }

    // « df /data » : blocs de 1 Ko. Rend { total, libre } en octets.
    public static long[] Stockage(string df)
    {
        var m = Regex.Match(df, @"\s(\d+)\s+(\d+)\s+(\d+)\s+\d+%");
        return m.Success ? new[] { long.Parse(m.Groups[1].Value) * 1024, long.Parse(m.Groups[3].Value) * 1024 } : null;
    }

    public static long Memoire(string meminfo)
    {
        var m = Regex.Match(meminfo, @"MemTotal:\s+(\d+) kB");
        return m.Success ? long.Parse(m.Groups[1].Value) * 1024 : 0;
    }

    public static string Go(long octets)
    {
        return (octets / 1e9).ToString(octets < 10e9 ? "0.0" : "0", CultureInfo.GetCultureInfo("fr-FR")) + " Go";
    }

    // Info.plist d'une sauvegarde : valeurs simples du dictionnaire principal.
    public static Dictionary<string, string> Plist(Stream flux)
    {
        var doc = new XmlDocument { XmlResolver = null };
        var reglages = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        using (var r = XmlReader.Create(flux, reglages)) doc.Load(r);
        var d = new Dictionary<string, string>();
        var racine = doc.SelectSingleNode("/plist/dict");
        if (racine == null) return d;
        string cle = null;
        foreach (XmlNode n in racine.ChildNodes)
        {
            if (n.Name == "key") cle = n.InnerText;
            else if (cle != null) { if (n.Name == "string" || n.Name == "date") d[cle] = n.InnerText; cle = null; }
        }
        return d;
    }

    // Reconnaît une photo ou une vidéo à ses premiers octets : dans une sauvegarde, les fichiers n'ont ni nom ni extension.
    public static string TypeMedia(byte[] t, int lus)
    {
        if (lus < 12) return null;
        if (t[0] == 0xFF && t[1] == 0xD8 && t[2] == 0xFF) return ".jpg";
        if (t[0] == 0x89 && t[1] == 0x50 && t[2] == 0x4E && t[3] == 0x47) return ".png";
        if (Encoding.ASCII.GetString(t, 4, 4) != "ftyp") return null;
        switch (Encoding.ASCII.GetString(t, 8, 4))
        {
            case "heic": case "heix": case "mif1": case "heim": case "heis": return ".heic";
            case "qt  ": return ".mov";
            case "isom": case "mp42": case "mp41": case "avc1": case "M4V ": return ".mp4";
            default: return null;
        }
    }
}

// ---------- Sauvegardes iPhone / iPad présentes sur un disque ----------

class Sauvegarde
{
    public string Dossier, Nom, Modele, Ios, Date;
    public bool Chiffree;

    public static Sauvegarde Lire(string dossier)
    {
        var info = Chemin.Combine(dossier, "Info.plist");
        if (!File.Exists(info)) return null;
        var d = new Dictionary<string, string>();
        try { using (var f = File.OpenRead(info)) d = Lecture.Plist(f); }
        catch (XmlException) { }   // Info.plist abîmé : la sauvegarde reste listée et copiable.
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        Func<string, string> v = c => { string x; return d.TryGetValue(c, out x) ? x : ""; };
        DateTime quand;
        return new Sauvegarde
        {
            Dossier = dossier,
            Nom = v("Device Name") != "" ? v("Device Name") : Chemin.GetFileName(dossier),
            Modele = v("Product Name") != "" ? v("Product Name") : v("Product Type"),
            Ios = v("Product Version"),
            Date = DateTime.TryParse(v("Last Backup Date"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out quand) ? quand.ToString("dd/MM/yyyy HH:mm") : "",
            Chiffree = EstChiffree(dossier)
        };
    }

    // Une sauvegarde chiffrée a un index (Manifest.db) illisible : il ne commence pas comme une base SQLite.
    public static bool EstChiffree(string dossier)
    {
        var index = Chemin.Combine(dossier, "Manifest.db");
        if (!File.Exists(index)) return false;
        var t = new byte[15];
        try { using (var f = File.OpenRead(index)) if (f.Read(t, 0, 15) < 15) return false; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        return Encoding.ASCII.GetString(t) != "SQLite format 3";
    }

    static string[] Dossiers(string d)
    {
        try { return Directory.Exists(d) ? Directory.GetDirectories(d) : new string[0]; }
        catch (IOException) { return new string[0]; }
        catch (UnauthorizedAccessException) { return new string[0]; }
    }

    // racine = « D:\ » : les profils de ce disque, qu'il vienne de ce PC ou d'un PC en panne.
    public static List<Sauvegarde> Chercher(IEnumerable<string> racines)
    {
        var l = new List<Sauvegarde>();
        foreach (var racine in racines)
            foreach (var profil in Dossiers(Chemin.Combine(racine, "Users")))
                foreach (var ou in new[] { @"AppData\Roaming\Apple Computer\MobileSync\Backup", @"Apple\MobileSync\Backup" })
                    foreach (var d in Dossiers(Chemin.Combine(profil, ou)))
                    {
                        var s = Lire(d);
                        if (s != null) l.Add(s);
                    }
        return l;
    }

    public static IEnumerable<FileInfo> Fichiers(string dossier)
    {
        var pile = new Stack<DirectoryInfo>();
        pile.Push(new DirectoryInfo(dossier));
        while (pile.Count > 0)
        {
            var d = pile.Pop();
            foreach (var s in d.GetDirectories()) if ((s.Attributes & FileAttributes.ReparsePoint) == 0) pile.Push(s);
            foreach (var f in d.GetFiles()) yield return f;
        }
    }
}

// ---------- adb ----------

static class Adb
{
    public static string Base = AppDomain.CurrentDomain.BaseDirectory;
    public static string Exe { get { return Chemin.Combine(Base, @"adb\adb.exe"); } }

    public static Process Lancer(string exe, string arguments)
    {
        var depart = new ProcessStartInfo(exe, arguments)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8, WorkingDirectory = Chemin.GetDirectoryName(exe)
        };
        depart.EnvironmentVariables["ADB"] = Exe;   // scrcpy (64 bits) se sert du même adb, rangé à part avec sa DLL 32 bits
        return Process.Start(depart);
    }

    // Code de retour ; sortie = texte normal puis erreurs. Ne tue que le processus qu'il a lancé.
    public static int Executer(string arguments, out string sortie, int delaiMs, Func<bool> annule)
    {
        using (var p = Lancer(Exe, arguments))
        {
            var normal = p.StandardOutput.ReadToEndAsync();
            var erreur = p.StandardError.ReadToEndAsync();
            var chrono = Stopwatch.StartNew();
            while (!p.WaitForExit(200))
            {
                if ((delaiMs > 0 && chrono.ElapsedMilliseconds > delaiMs) || (annule != null && annule()))
                {
                    try { p.Kill(); } catch (InvalidOperationException) { }
                    sortie = "interrompu";
                    return -1;
                }
            }
            sortie = normal.Result + erreur.Result;
            return p.ExitCode;
        }
    }

    public static string Lire(string serie, string commande)
    {
        string s;
        return Executer("-s \"" + serie + "\" shell " + commande, out s, 20000, null) == 0 ? s : "";
    }
}

// ---------- Fenêtre ----------

class Etabli : Grid
{
    public const double Largeur = 1240, Hauteur = 760;
    static readonly Color Nuit = Color.FromRgb(10, 14, 23);
    static readonly Brush Texte = P(0xEE, 0xF2, 0xF8), Discret = P(0x93, 0xA3, 0xBC), Cyan = P(0x35, 0xC4, 0xF0),
        Ambre = P(0xF5, 0xA8, 0x42), Vert = P(0x4A, 0xD6, 0x8C), Trait = Voile(28);
    static Brush P(byte r, byte v, byte b) { var p = new SolidColorBrush(Color.FromRgb(r, v, b)); p.Freeze(); return p; }
    static Brush Voile(byte a) { var p = new SolidColorBrush(Color.FromArgb(a, 255, 255, 255)); p.Freeze(); return p; }

    readonly FontFamily corps, titre, glyphes = new FontFamily("Segoe MDL2 Assets");
    readonly TextBlock etat = new TextBlock(), message = new TextBlock();
    readonly ProgressBar barre = new ProgressBar();
    readonly Button annuler;
    readonly Grid pageAndroid = new Grid(), pageIphone = new Grid();
    readonly StackPanel actions = new StackPanel(), fiche = new StackPanel(), liste = new StackPanel(), detail = new StackPanel();
    readonly List<Button> onglets = new List<Button>(), boutonsAppareil = new List<Button>(), boutonsSauvegarde = new List<Button>();
    Button extraire, choisie;
    string serie, etatAdb = "", modele = "";
    List<KeyValuePair<string, string>> infos = new List<KeyValuePair<string, string>>();
    Sauvegarde sauvegarde;
    volatile bool arret;
    bool occupe, sonde, cherche;

    public Etabli()
    {
        var polices = new Uri(Chemin.Combine(Adb.Base, "polices") + "\\");
        corps = new FontFamily(polices, "./#Manrope ExtraLight");
        titre = new FontFamily(polices, "./#Unbounded");
        Width = Largeur; Height = Hauteur; Background = new SolidColorBrush(Nuit);
        System.Windows.Documents.TextElement.SetFontFamily(this, corps);

        var fond = Chemin.Combine(Adb.Base, "fond.jpg");
        if (File.Exists(fond)) Children.Add(new Image { Source = new BitmapImage(new Uri(fond)), Stretch = Stretch.UniformToFill });
        var ombre = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
        ombre.GradientStops.Add(new GradientStop(Color.FromArgb(236, Nuit.R, Nuit.G, Nuit.B), 0));
        ombre.GradientStops.Add(new GradientStop(Color.FromArgb(200, Nuit.R, Nuit.G, Nuit.B), 0.55));
        ombre.GradientStops.Add(new GradientStop(Color.FromArgb(0, Nuit.R, Nuit.G, Nuit.B), 0.82));
        Children.Add(new Rectangle { Fill = ombre });

        var page = new Grid { Margin = new Thickness(40, 30, 40, 22) };
        page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        page.RowDefinitions.Add(new RowDefinition());
        page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(46) });
        Children.Add(page);

        var tete = new StackPanel();
        tete.Children.Add(T("Téléphones et tablettes", 30, Texte, titre, FontWeights.SemiBold));
        etat.FontSize = 14; etat.Foreground = Discret; etat.Margin = new Thickness(1, 6, 0, 0); etat.TextTrimming = TextTrimming.CharacterEllipsis; etat.MaxWidth = 760;
        etat.HorizontalAlignment = HorizontalAlignment.Left;
        tete.Children.Add(etat);
        page.Children.Add(tete);

        var barreOnglets = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 18, 0, 16) };
        foreach (var nom in new[] { "Android branché", "Sauvegardes iPhone et iPad" })
        {
            var b = Bouton(T(nom, 13.5, Texte, corps, FontWeights.SemiBold), new Thickness(0, 0, 8, 0), new Thickness(18, 9, 18, 9));
            int n = onglets.Count;
            b.Click += delegate { Onglet(n); };
            onglets.Add(b); barreOnglets.Children.Add(b);
        }
        SetRow(barreOnglets, 1); page.Children.Add(barreOnglets);

        ConstruireAndroid();
        ConstruireIphone();
        SetRow(pageAndroid, 2); page.Children.Add(pageAndroid);
        SetRow(pageIphone, 2); page.Children.Add(pageIphone);

        var pied = new DockPanel { Margin = new Thickness(0, 14, 0, 0), Width = 780, HorizontalAlignment = HorizontalAlignment.Left };
        annuler = Bouton(T("Annuler", 12.5, Texte, corps, FontWeights.SemiBold), new Thickness(12, 0, 0, 0), new Thickness(16, 6, 16, 6));
        annuler.Click += delegate { arret = true; };
        annuler.Visibility = Visibility.Collapsed;
        DockPanel.SetDock(annuler, Dock.Right); pied.Children.Add(annuler);
        barre.Width = 150; barre.Height = 4; barre.IsIndeterminate = true; barre.Foreground = Cyan; barre.Background = Trait; barre.BorderThickness = new Thickness(0);
        barre.Visibility = Visibility.Collapsed; barre.Margin = new Thickness(0, 0, 14, 0); barre.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(barre, Dock.Left); pied.Children.Add(barre);
        message.FontSize = 13; message.Foreground = Discret; message.VerticalAlignment = VerticalAlignment.Center; message.TextWrapping = TextWrapping.Wrap;
        pied.Children.Add(message);
        SetRow(pied, 3); page.Children.Add(pied);

        Onglet(0);
        MontrerAppareil();
    }

    // ----- briques -----

    TextBlock T(string texte, double taille, Brush couleur, FontFamily police, FontWeight poids)
    {
        return new TextBlock { Text = texte, FontSize = taille, Foreground = couleur, FontFamily = police, FontWeight = poids, TextTrimming = TextTrimming.CharacterEllipsis };
    }

    static readonly ControlTemplate Modele = (ControlTemplate)XamlReader.Parse(
        "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
        "<Border x:Name='f' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='11' Padding='{TemplateBinding Padding}'>" +
        "<ContentPresenter HorizontalAlignment='Stretch' VerticalAlignment='Center'/></Border>" +
        "<ControlTemplate.Triggers>" +
        "<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='f' Property='BorderBrush' Value='#B035C4F0'/></Trigger>" +
        "<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='f' Property='BorderBrush' Value='#FF35C4F0'/></Trigger>" +
        "<Trigger Property='IsPressed' Value='True'><Setter TargetName='f' Property='Background' Value='#5035C4F0'/></Trigger>" +
        "<Trigger Property='IsEnabled' Value='False'><Setter TargetName='f' Property='Opacity' Value='0.55'/></Trigger>" +
        "</ControlTemplate.Triggers></ControlTemplate>");

    Button Bouton(object contenu, Thickness marge, Thickness dedans)
    {
        return new Button { Content = contenu, Template = Modele, Background = Voile(14), BorderBrush = Voile(24), Margin = marge, Padding = dedans, Cursor = System.Windows.Input.Cursors.Hand };
    }

    Button Action(string glyphe, string nom, string aide, Action faire)
    {
        var d = new DockPanel();
        var g = T(glyphe, 20, Cyan, glyphes, FontWeights.Normal);
        g.Width = 38; g.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(g, Dock.Left); d.Children.Add(g);
        var s = new StackPanel();
        s.Children.Add(T(nom, 14.5, Texte, corps, FontWeights.SemiBold));
        s.Children.Add(T(aide, 12, Discret, corps, FontWeights.Normal));
        d.Children.Add(s);
        var b = Bouton(d, new Thickness(0, 0, 0, 7), new Thickness(16, 9, 12, 9));
        b.Click += delegate { faire(); };
        return b;
    }

    Border Verre(UIElement contenu, Thickness dedans)
    {
        var fond = new LinearGradientBrush(Color.FromArgb(190, 24, 34, 52), Color.FromArgb(150, 12, 18, 30), 90);
        var bord = new LinearGradientBrush(Color.FromArgb(110, 53, 196, 240), Color.FromArgb(20, 255, 255, 255), 60);
        return new Border { CornerRadius = new CornerRadius(18), Background = fond, BorderBrush = bord, BorderThickness = new Thickness(1), Padding = dedans, Child = contenu };
    }

    ScrollViewer Defile(UIElement contenu)
    {
        return new ScrollViewer { Content = contenu, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 8, 0) };
    }

    public void Onglet(int n)
    {
        for (int i = 0; i < onglets.Count; i++)
        {
            onglets[i].Background = i == n ? new SolidColorBrush(Color.FromArgb(70, 53, 196, 240)) : Voile(14);
            onglets[i].BorderBrush = i == n ? Cyan : Voile(24);
        }
        pageAndroid.Visibility = n == 0 ? Visibility.Visible : Visibility.Collapsed;
        pageIphone.Visibility = n == 1 ? Visibility.Visible : Visibility.Collapsed;
    }

    public void Dire(string texte, Brush couleur = null)
    {
        message.Text = texte;
        message.Foreground = couleur ?? Discret;
    }

    // Une seule tâche longue à la fois : les boutons se grisent, « Annuler » apparaît.
    async void Tache(string enCours, Func<string> travail)
    {
        if (occupe) return;
        occupe = true; arret = false;
        Activer();
        barre.Visibility = annuler.Visibility = Visibility.Visible;
        Dire(enCours);
        try
        {
            var bilan = await Task.Run(travail);
            Dire(bilan, bilan.StartsWith("Terminé") ? Vert : Ambre);
        }
        catch (Exception e) { Dire("Échec : " + e.Message, Ambre); }
        finally
        {
            occupe = false;
            barre.Visibility = annuler.Visibility = Visibility.Collapsed;
            Activer();
        }
    }

    void Avancement(string texte) { Dispatcher.BeginInvoke(new Action(() => Dire(texte))); }

    void Activer()
    {
        foreach (var b in boutonsAppareil) b.IsEnabled = !occupe && etatAdb == "device";
        foreach (var b in boutonsSauvegarde) b.IsEnabled = !occupe && sauvegarde != null;
        if (extraire != null) extraire.IsEnabled = !occupe && sauvegarde != null && !sauvegarde.Chiffree;
    }

    string ChoisirDossier(string question)
    {
        using (var d = new Forms.FolderBrowserDialog { Description = question, ShowNewFolderButton = true })
        {
            if (d.ShowDialog() != Forms.DialogResult.OK) return null;
            var systeme = Chemin.GetPathRoot(Environment.SystemDirectory);
            if (systeme.StartsWith("X", StringComparison.OrdinalIgnoreCase) && d.SelectedPath.StartsWith("X", StringComparison.OrdinalIgnoreCase))
            {
                Dire("X: est la mémoire du Live, tout y disparaît à l'extinction. Choisis la clé ou un disque.", Ambre);
                return null;
            }
            return d.SelectedPath;
        }
    }

    static string NomSur(string s) { return Regex.Replace(s, @"[^\w\- ]", "_").Trim(); }

    // ----- Android -----

    void ConstruireAndroid()
    {
        pageAndroid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(390) });
        pageAndroid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        pageAndroid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(372) });
        pageAndroid.ColumnDefinitions.Add(new ColumnDefinition());

        var sauver = Action("\uE8B7", "Sauvegarder les fichiers du client", "Photos, vidéos, documents, WhatsApp", SauverAndroid);
        var ecran = Action("\uE7F4", "Voir et piloter l'écran", "Utile quand la vitre ou le tactile est cassé", VoirEcran);
        var apk = Action("\uE896", "Installer une application", "Depuis un fichier .apk", Installer);
        var rapport = Action("\uE8A5", "Enregistrer la fiche client", "Page à imprimer ou à joindre à la facture", Rapport);
        foreach (var b in new[] { sauver, ecran, apk, rapport }) { boutonsAppareil.Add(b); actions.Children.Add(b); }

        var redemarrer = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        foreach (var r in new[] { new[] { "Redémarrer", "" }, new[] { "Recovery", "recovery" }, new[] { "Bootloader", "bootloader" } })
        {
            var mode = r[1]; var nom = r[0];
            var b = Bouton(T(nom, 12.5, Texte, corps, FontWeights.SemiBold), new Thickness(0, 0, 7, 0), new Thickness(16, 8, 16, 8));
            b.Click += delegate { Redemarrer(mode, nom); };
            boutonsAppareil.Add(b); redemarrer.Children.Add(b);
        }
        actions.Children.Add(redemarrer);
        var pilote = Bouton(T("Téléphone non détecté ? Installer le pilote USB", 12.5, Discret, corps, FontWeights.SemiBold), new Thickness(0, 14, 0, 0), new Thickness(14, 8, 14, 8));
        pilote.HorizontalAlignment = HorizontalAlignment.Left;
        pilote.Click += delegate { InstallerPilote(); };
        actions.Children.Add(pilote);
        pageAndroid.Children.Add(Defile(actions));

        var carte = Verre(Defile(fiche), new Thickness(22, 20, 14, 16));
        SetColumn(carte, 2); pageAndroid.Children.Add(carte);
    }

    UIElement Jauge(int niveau)
    {
        var g = new Grid { Width = 118, Height = 118, HorizontalAlignment = HorizontalAlignment.Left };
        g.Children.Add(new Ellipse { Stroke = Voile(26), StrokeThickness = 9 });
        var teinte = niveau < 20 ? Ambre : Cyan;
        double part = Math.Max(0.001, Math.Min(0.999, niveau / 100.0)), a = part * 2 * Math.PI, r = 54.5, c = 59;
        var trajet = new PathFigure { StartPoint = new Point(c, c - r) };
        trajet.Segments.Add(new ArcSegment(new Point(c + r * Math.Sin(a), c - r * Math.Cos(a)), new Size(r, r), 0, part > 0.5, SweepDirection.Clockwise, true));
        var geo = new PathGeometry(); geo.Figures.Add(trajet);
        g.Children.Add(new System.Windows.Shapes.Path { Data = geo, Stroke = teinte, StrokeThickness = 9, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = ((SolidColorBrush)teinte).Color, BlurRadius = 16, ShadowDepth = 0, Opacity = 0.75 } });
        var v = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        var n = T(niveau + " %", 21, Texte, titre, FontWeights.SemiBold); n.HorizontalAlignment = HorizontalAlignment.Center;
        var l = T("batterie", 11.5, Discret, corps, FontWeights.Normal); l.HorizontalAlignment = HorizontalAlignment.Center;
        v.Children.Add(n); v.Children.Add(l);
        g.Children.Add(v);
        return g;
    }

    // Ondes qui partent d'une prise : « en attente d'un appareil ».
    UIElement Attente()
    {
        var g = new Grid { Width = 150, Height = 150, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 26, 8, 20) };
        for (int i = 0; i < 3; i++)
        {
            var onde = new Ellipse { Stroke = Cyan, StrokeThickness = 1.5, Width = 150, Height = 150, Opacity = 0.18 + 0.1 * (2 - i), RenderTransformOrigin = new Point(0.5, 0.5) };
            var echelle = new ScaleTransform(0.45 + 0.25 * i, 0.45 + 0.25 * i);
            onde.RenderTransform = echelle;
            var duree = TimeSpan.FromSeconds(2.4);
            var grandit = new DoubleAnimation(0.35, 1, duree) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = TimeSpan.FromSeconds(0.8 * i) };
            echelle.BeginAnimation(ScaleTransform.ScaleXProperty, grandit);
            echelle.BeginAnimation(ScaleTransform.ScaleYProperty, grandit);
            onde.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.6, 0, duree) { RepeatBehavior = RepeatBehavior.Forever, BeginTime = TimeSpan.FromSeconds(0.8 * i) });
            g.Children.Add(onde);
        }
        var prise = T("\uE88E", 34, Texte, glyphes, FontWeights.Normal);
        prise.HorizontalAlignment = HorizontalAlignment.Center; prise.VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(prise);
        return g;
    }

    void MontrerAppareil()
    {
        fiche.Children.Clear();
        if (etatAdb == "device" && infos.Count > 0)
        {
            etat.Text = modele + " branché. Les informations viennent du téléphone lui-même.";
            var nom = T(modele, 18, Texte, titre, FontWeights.SemiBold);
            nom.TextWrapping = TextWrapping.Wrap; nom.Margin = new Thickness(0, 0, 8, 14);
            fiche.Children.Add(nom);
            int niveau;
            var n = infos.FirstOrDefault(i => i.Key == "Batterie").Value;
            if (n != null && int.TryParse(n.Replace(" %", ""), out niveau)) fiche.Children.Add(Jauge(niveau));
            foreach (var i in infos.Where(x => x.Key != "Batterie"))
            {
                var l = new DockPanel { Margin = new Thickness(0, 9, 8, 0) };
                var cle = T(i.Key, 12.5, Discret, corps, FontWeights.Normal);
                cle.Width = 138;
                DockPanel.SetDock(cle, Dock.Left); l.Children.Add(cle);
                var val = T(i.Value, 13, Texte, corps, FontWeights.SemiBold);
                val.ToolTip = i.Value;
                l.Children.Add(val);
                fiche.Children.Add(l);
            }
        }
        else
        {
            string quoi, aide;
            if (etatAdb == "unauthorized") { quoi = "Autorisation attendue"; aide = "Regarde l'écran du téléphone et accepte «\u00A0Autoriser le débogage USB\u00A0»."; }
            else if (etatAdb == "device") { quoi = "Lecture en cours"; aide = "Le téléphone répond, sa fiche arrive."; }
            else if (etatAdb == "recovery" || etatAdb == "sideload") { quoi = "Téléphone en mode " + etatAdb; aide = "Redémarre-le normalement pour lire sa fiche."; }
            else if (etatAdb == "offline") { quoi = "Téléphone hors ligne"; aide = "Débranche puis rebranche le câble, écran déverrouillé."; }
            else { quoi = "Branche un téléphone ou une tablette"; aide = "Sur l'appareil : Paramètres, À propos, touche sept fois «\u00A0Numéro de build\u00A0», puis active «\u00A0Débogage USB\u00A0» dans les Options pour les développeurs."; }
            etat.Text = "Aucune fiche pour l'instant. Pour un iPhone branché : démarre la clé sur « Lubuntu · Téléphones et tablettes ».";
            fiche.Children.Add(Attente());
            var q = T(quoi, 15, Texte, titre, FontWeights.SemiBold);
            q.TextWrapping = TextWrapping.Wrap; q.TextAlignment = TextAlignment.Center; q.Margin = new Thickness(0, 0, 8, 10);
            fiche.Children.Add(q);
            var a = T(aide, 13, Discret, corps, FontWeights.Normal);
            a.TextWrapping = TextWrapping.Wrap; a.TextAlignment = TextAlignment.Center; a.LineHeight = 20; a.Margin = new Thickness(0, 0, 8, 0);
            fiche.Children.Add(a);
        }
        Activer();
    }

    static List<KeyValuePair<string, string>> Composer(Dictionary<string, string> p, Dictionary<string, string> b, long[] disque, long memoire, string serie)
    {
        var l = new List<KeyValuePair<string, string>>();
        Action<string, string> ajouter = (c, v) => { if (!string.IsNullOrEmpty(v)) l.Add(new KeyValuePair<string, string>(c, v)); };
        Func<Dictionary<string, string>, string, string> de = (d, c) => { string v; return d.TryGetValue(c, out v) ? v : ""; };
        ajouter("Batterie", de(b, "level") != "" ? de(b, "level") + " %" : "");
        ajouter("État batterie", b.Count > 0 ? Lecture.Sante(de(b, "health")) : "");
        double t;
        if (double.TryParse(de(b, "temperature"), NumberStyles.Any, CultureInfo.InvariantCulture, out t)) ajouter("Température", (t / 10).ToString("0.#", CultureInfo.GetCultureInfo("fr-FR")) + " °C");
        ajouter("Marque", de(p, "ro.product.manufacturer"));
        ajouter("Android", de(p, "ro.build.version.release"));
        ajouter("Correctif sécurité", de(p, "ro.build.version.security_patch"));
        if (disque != null) ajouter("Stockage libre", Lecture.Go(disque[1]) + " sur " + Lecture.Go(disque[0]));
        if (memoire > 0) ajouter("Mémoire vive", Lecture.Go(memoire));
        ajouter("Processeur", de(p, "ro.soc.model") != "" ? de(p, "ro.soc.model") : de(p, "ro.board.platform"));
        ajouter("Numéro de série", serie);
        return l;
    }

    // Appelé toutes les deux secondes : qui est branché ?
    public async void Sonder()
    {
        if (sonde || occupe || !File.Exists(Adb.Exe)) return;
        sonde = true;
        try
        {
            var vu = await Task.Run(() =>
            {
                string s;
                return Adb.Executer("devices", out s, 20000, null) == 0 ? Lecture.Appareils(s).FirstOrDefault() : null;
            });
            var nouveau = vu == null ? "" : vu[1];
            var ns = vu == null ? null : vu[0];
            if (nouveau == etatAdb && ns == serie && (nouveau != "device" || infos.Count > 0)) return;
            etatAdb = nouveau; serie = ns; infos.Clear(); modele = "";
            MontrerAppareil();
            if (etatAdb != "device") return;
            var lu = await Task.Run(() =>
            {
                var p = Lecture.Proprietes(Adb.Lire(ns, "getprop"));
                var b = Lecture.Batterie(Adb.Lire(ns, "dumpsys battery"));
                var d = Lecture.Stockage(Adb.Lire(ns, "df -k /data"));
                var m = Lecture.Memoire(Adb.Lire(ns, "cat /proc/meminfo"));
                string nom;
                return Tuple.Create(p.TryGetValue("ro.product.model", out nom) ? nom : ns, Composer(p, b, d, m, ns));
            });
            if (serie != ns) return;
            modele = lu.Item1; infos = lu.Item2;
            MontrerAppareil();
        }
        catch (Exception e) { Dire("adb : " + e.Message, Ambre); }
        finally { sonde = false; }
    }

    void SauverAndroid()
    {
        var ou = ChoisirDossier("Où ranger les fichiers du client ?");
        if (ou == null) return;
        var s = serie;
        var cible = Chemin.Combine(ou, "Android " + NomSur(modele) + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm"));
        Tache("Copie en cours…", () =>
        {
            Directory.CreateDirectory(cible);
            var rates = new List<string>();
            foreach (var source in new[] { "DCIM", "Pictures", "Movies", "Download", "Documents", "Music", "Android/media/com.whatsapp/WhatsApp/Media" })
            {
                if (arret) return "Annulé : copie incomplète dans " + cible;
                string sortie;
                if (Adb.Executer("-s \"" + s + "\" shell ls -d \"/sdcard/" + source + "\"", out sortie, 20000, null) != 0) continue;
                Avancement("Copie de " + source + "…");
                var dans = Chemin.Combine(cible, Chemin.GetFileName(source));
                Directory.CreateDirectory(dans);
                if (Adb.Executer("-s \"" + s + "\" pull -a \"/sdcard/" + source + "/.\" \"" + dans + "\"", out sortie, 0, () => arret) != 0 && !arret) rates.Add(source);
            }
            if (arret) return "Annulé : copie incomplète dans " + cible;
            var fichiers = Sauvegarde.Fichiers(cible).ToList();
            var bilan = fichiers.Count + " fichiers (" + Lecture.Go(fichiers.Sum(f => f.Length)) + ") dans " + cible;
            return rates.Count == 0 ? "Terminé : " + bilan : "Incomplet, à revérifier (" + string.Join(", ", rates) + ") : " + bilan;
        });
    }

    async void VoirEcran()
    {
        try
        {
            var logiciel = Environment.SystemDirectory.StartsWith("X", StringComparison.OrdinalIgnoreCase) ? " --render-driver=software" : "";
            var p = Adb.Lancer(Chemin.Combine(Adb.Base, @"scrcpy\scrcpy.exe"), "-s \"" + serie + "\"" + logiciel);
            Dire("Écran ouvert dans une autre fenêtre.");
            var erreurs = p.StandardError.ReadToEndAsync();
            var normal = p.StandardOutput.ReadToEndAsync();
            await Task.Run(() => p.WaitForExit());
            if (p.ExitCode != 0)
            {
                var derniere = (erreurs.Result + normal.Result).Split('\n').Select(x => x.Trim()).LastOrDefault(x => x.StartsWith("ERROR"));
                Dire("L'écran n'a pas pu s'afficher. " + derniere, Ambre);
            }
        }
        catch (Exception e) { Dire("Échec : " + e.Message, Ambre); }
    }

    void Installer()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = "Application Android (*.apk)|*.apk" };
        if (d.ShowDialog() != true) return;
        var s = serie; var apk = d.FileName;
        Tache("Installation de " + Chemin.GetFileName(apk) + "…", () =>
        {
            string sortie;
            var code = Adb.Executer("-s \"" + s + "\" install -r \"" + apk + "\"", out sortie, 0, () => arret);
            return code == 0 && sortie.Contains("Success") ? "Terminé : application installée." : "Refusé par le téléphone : " + sortie.Trim();
        });
    }

    void Rapport()
    {
        var ou = ChoisirDossier("Où enregistrer la fiche ?");
        if (ou == null) return;
        var fichier = Chemin.Combine(ou, "Fiche " + NomSur(modele) + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm") + ".html");
        try { File.WriteAllText(fichier, Page(modele, infos), new UTF8Encoding(false)); Dire("Terminé : " + fichier, Vert); }
        catch (Exception e) { Dire("Échec : " + e.Message, Ambre); }
    }

    public static string Page(string modele, List<KeyValuePair<string, string>> infos)
    {
        Func<string, string> e = System.Net.WebUtility.HtmlEncode;
        var lignes = string.Join("", infos.Select(i => "<tr><th>" + e(i.Key) + "</th><td>" + e(i.Value) + "</td></tr>"));
        return "<!doctype html><html lang='fr'><meta charset='utf-8'><title>Fiche " + e(modele) + "</title>" +
            "<style>body{font:15px/1.5 Segoe UI,sans-serif;max-width:640px;margin:40px auto;color:#111}h1{margin-bottom:2px}table{width:100%;border-collapse:collapse;margin-top:18px}" +
            "th,td{text-align:left;padding:8px 4px;border-bottom:1px solid #ddd}th{color:#555;font-weight:400;width:45%}</style>" +
            "<h1>" + e(modele) + "</h1><div>S.O.S INFO LUDO · " + DateTime.Now.ToString("dd/MM/yyyy HH:mm") + "</div><table>" + lignes + "</table></html>";
    }

    void Redemarrer(string mode, string nom)
    {
        if (MessageBox.Show("Redémarrer " + modele + (mode == "" ? "" : " en mode " + mode) + " ?", nom, MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        var s = serie;
        Tache("Redémarrage…", () =>
        {
            string sortie;
            return Adb.Executer("-s \"" + s + "\" reboot " + mode, out sortie, 30000, () => arret) == 0 ? "Terminé : ordre envoyé." : "Échec : " + sortie.Trim();
        });
    }

    void InstallerPilote()
    {
        var inf = Chemin.Combine(Adb.Base, @"pilote\android_winusb.inf");
        if (!File.Exists(inf)) { Dire("Pilote absent du dossier de l'outil.", Ambre); return; }
        var live = Environment.SystemDirectory.StartsWith("X", StringComparison.OrdinalIgnoreCase);
        try
        {
            // Hors Live, Windows demande l'accord administrateur.
            var p = Process.Start(live
                ? new ProcessStartInfo("drvload.exe", "\"" + inf + "\"") { UseShellExecute = false, CreateNoWindow = true }
                : new ProcessStartInfo("pnputil.exe", "/add-driver \"" + inf + "\" /install") { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden });
            Tache("Installation du pilote…", () =>
            {
                p.WaitForExit();
                return p.ExitCode == 0 ? "Terminé : pilote Google installé. Rebranche le téléphone." : "Pilote refusé (code " + p.ExitCode + ").";
            });
        }
        catch (Exception e) { Dire("Pilote non installé : " + e.Message, Ambre); }
    }

    // ----- Sauvegardes iPhone -----

    void ConstruireIphone()
    {
        pageIphone.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(470) });
        pageIphone.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        pageIphone.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(292) });
        pageIphone.ColumnDefinitions.Add(new ColumnDefinition());

        var gauche = new DockPanel();
        var boutons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        var chercher = Bouton(T("Chercher sur tous les disques", 12.5, Texte, corps, FontWeights.SemiBold), new Thickness(0, 0, 8, 0), new Thickness(16, 8, 16, 8));
        chercher.Click += delegate { Chercher(); };
        var ouvrir = Bouton(T("Ouvrir un dossier de sauvegarde", 12.5, Texte, corps, FontWeights.SemiBold), new Thickness(0), new Thickness(16, 8, 16, 8));
        ouvrir.Click += delegate
        {
            var d = ChoisirDossier("Dossier de la sauvegarde (il contient Info.plist)");
            if (d == null) return;
            var s = Sauvegarde.Lire(d);
            if (s == null) Dire("Ce dossier n'est pas une sauvegarde iPhone (Info.plist absent ou illisible).", Ambre);
            else Montrer(new List<Sauvegarde> { s });
        };
        boutons.Children.Add(chercher); boutons.Children.Add(ouvrir);
        DockPanel.SetDock(boutons, Dock.Bottom); gauche.Children.Add(boutons);
        gauche.Children.Add(Defile(liste));
        pageIphone.Children.Add(gauche);

        var carte = Verre(detail, new Thickness(20, 20, 20, 16));
        SetColumn(carte, 2); pageIphone.Children.Add(carte);
        Montrer(new List<Sauvegarde>());
    }

    public void Montrer(List<Sauvegarde> trouvees)
    {
        liste.Children.Clear();
        sauvegarde = null; choisie = null;
        if (trouvees.Count == 0)
        {
            var vide = T("Les sauvegardes iTunes ou « Appareils Apple » d'un PC apparaissent ici, même depuis le disque d'un ordinateur qui ne démarre plus.", 13.5, Discret, corps, FontWeights.Normal);
            vide.TextWrapping = TextWrapping.Wrap; vide.LineHeight = 21; vide.Margin = new Thickness(2, 6, 20, 0);
            liste.Children.Add(vide);
        }
        foreach (var s in trouvees)
        {
            var c = new StackPanel();
            var haut = new DockPanel();
            if (s.Chiffree)
            {
                var cadenas = T("chiffrée", 11.5, Ambre, corps, FontWeights.SemiBold);
                DockPanel.SetDock(cadenas, Dock.Right); haut.Children.Add(cadenas);
            }
            haut.Children.Add(T(s.Nom, 14.5, Texte, corps, FontWeights.SemiBold));
            c.Children.Add(haut);
            c.Children.Add(T(string.Join(" · ", new[] { s.Modele, s.Ios == "" ? "" : "iOS " + s.Ios, s.Date }.Where(x => x != "")), 12, Discret, corps, FontWeights.Normal));
            var b = Bouton(c, new Thickness(0, 0, 0, 7), new Thickness(16, 10, 16, 10));
            var courante = s;
            b.Click += delegate { Choisir(b, courante); };
            liste.Children.Add(b);
        }
        Choisir(trouvees.Count > 0 ? (Button)liste.Children[0] : null, trouvees.FirstOrDefault());
    }

    void Choisir(Button b, Sauvegarde s)
    {
        if (choisie != null) { choisie.Background = Voile(14); choisie.BorderBrush = Voile(24); }
        choisie = b; sauvegarde = s;
        if (b != null) { b.Background = new SolidColorBrush(Color.FromArgb(60, 53, 196, 240)); b.BorderBrush = Cyan; }

        detail.Children.Clear(); boutonsSauvegarde.Clear(); extraire = null;
        var nom = T(s == null ? "Aucune sauvegarde choisie" : s.Nom, 17, Texte, titre, FontWeights.SemiBold);
        nom.TextWrapping = TextWrapping.Wrap;
        detail.Children.Add(nom);
        var aide = T(s == null ? "Lance une recherche, ou ouvre un dossier copié depuis un autre PC."
            : s.Chiffree ? "Sauvegarde chiffrée : on peut la copier, pas la lire. Il faut le mot de passe du client pour la restaurer avec iTunes."
            : "Les photos et vidéos peuvent être ressorties en fichiers lisibles.", 12.5, Discret, corps, FontWeights.Normal);
        aide.TextWrapping = TextWrapping.Wrap; aide.LineHeight = 19; aide.Margin = new Thickness(0, 8, 0, 16);
        detail.Children.Add(aide);
        extraire = Action("\uEB9F", "Sortir photos et vidéos", "En fichiers ordinaires", Extraire);
        var copier = Action("\uE8C8", "Copier la sauvegarde", "Entière, pour la mettre à l'abri", Copier);
        boutonsSauvegarde.Add(copier);
        detail.Children.Add(extraire); detail.Children.Add(copier);
        Activer();
    }

    public async void Chercher()
    {
        if (cherche) return;
        cherche = true;
        Dire("Recherche des sauvegardes sur tous les disques…");
        try
        {
            var l = await Task.Run(() => Sauvegarde.Chercher(DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType != DriveType.Network).Select(d => d.RootDirectory.FullName)));
            Montrer(l);
            Dire(l.Count == 0 ? "Aucune sauvegarde trouvée sur ces disques." : l.Count + " sauvegarde(s) trouvée(s).", l.Count == 0 ? Ambre : Vert);
        }
        catch (Exception e) { Dire("Échec : " + e.Message, Ambre); }
        finally { cherche = false; }
    }

    void Copier()
    {
        var ou = ChoisirDossier("Où copier la sauvegarde ?");
        if (ou == null) return;
        var s = sauvegarde;
        var cible = Chemin.Combine(ou, "Sauvegarde " + NomSur(s.Nom) + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm"), Chemin.GetFileName(s.Dossier));
        if (Chemin.GetFullPath(cible).StartsWith(Chemin.GetFullPath(s.Dossier) + "\\", StringComparison.OrdinalIgnoreCase)) { Dire("Choisis un dossier hors de la sauvegarde.", Ambre); return; }
        Tache("Mesure de la sauvegarde…", () =>
        {
            var fichiers = Sauvegarde.Fichiers(s.Dossier).ToList();
            long total = fichiers.Sum(f => f.Length), fait = 0;
            var disque = new DriveInfo(Chemin.GetPathRoot(Chemin.GetFullPath(cible)));
            if (disque.AvailableFreeSpace < total) return "Pas assez de place : il faut " + Lecture.Go(total) + ", il reste " + Lecture.Go(disque.AvailableFreeSpace) + ".";
            var chrono = Stopwatch.StartNew();
            foreach (var f in fichiers)
            {
                if (arret) return "Annulé : copie incomplète dans " + cible;
                var dest = cible + f.FullName.Substring(s.Dossier.Length);
                Directory.CreateDirectory(Chemin.GetDirectoryName(dest));
                f.CopyTo(dest, false);
                fait += f.Length;
                if (chrono.ElapsedMilliseconds > 400) { Avancement("Copie : " + Lecture.Go(fait) + " sur " + Lecture.Go(total)); chrono.Restart(); }
            }
            return "Terminé : " + fichiers.Count + " fichiers copiés dans " + cible;
        });
    }

    void Extraire()
    {
        var ou = ChoisirDossier("Où mettre les photos et vidéos ?");
        if (ou == null) return;
        var s = sauvegarde;
        var cible = Chemin.Combine(ou, "Photos " + NomSur(s.Nom) + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm"));
        Tache("Recherche des photos…", () =>
        {
            int[] bilan = Sortir(s.Dossier, cible, () => arret, n => Avancement(n + " fichiers sortis…"));
            if (arret) return "Annulé : extraction incomplète dans " + cible;
            var fin = bilan[0] + " photos et vidéos dans " + cible + " (" + bilan[1] + " vignettes ignorées)";
            return bilan[2] == 0 ? "Terminé : " + fin : "Incomplet, " + bilan[2] + " fichiers illisibles : " + fin;
        });
    }

    // Rend { sortis, vignettes ignorées, illisibles }.
    public static int[] Sortir(string source, string cible, Func<bool> annule, Action<int> avancement)
    {
        int sortis = 0, vignettes = 0, ratees = 0;
        var tete = new byte[16];
        var chrono = Stopwatch.StartNew();
        Directory.CreateDirectory(cible);
        foreach (var f in Sauvegarde.Fichiers(source))
        {
            if (annule()) break;
            try
            {
                int lus;
                using (var x = f.OpenRead()) lus = x.Read(tete, 0, 16);
                var type = Lecture.TypeMedia(tete, lus);
                if (type == null) continue;
                bool video = type == ".mov" || type == ".mp4";
                if (!video && f.Length < 50 * 1024) { vignettes++; continue; }
                var quand = type == ".jpg" ? DatePrise(f.FullName) : "";
                var nom = (quand == "" ? "sans-date" : quand) + "_" + f.Name.Substring(0, Math.Min(10, f.Name.Length)) + type;
                var dans = Chemin.Combine(cible, video ? "Vidéos" : "Photos");
                Directory.CreateDirectory(dans);
                var dest = Chemin.Combine(dans, nom);
                if (File.Exists(dest)) dest = Chemin.Combine(dans, f.Name + type);
                f.CopyTo(dest, false);
                sortis++;
                if (chrono.ElapsedMilliseconds > 400) { avancement(sortis); chrono.Restart(); }
            }
            catch (IOException) { ratees++; }
            catch (UnauthorizedAccessException) { ratees++; }
        }
        return new[] { sortis, vignettes, ratees };
    }

    static string DatePrise(string jpeg)
    {
        try
        {
            using (var f = File.OpenRead(jpeg))
            {
                var meta = BitmapFrame.Create(f, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Metadata as BitmapMetadata;
                DateTime d;
                if (meta != null && DateTime.TryParse(meta.DateTaken, out d)) return d.ToString("yyyy-MM-dd_HHmmss");
            }
        }
        catch (Exception) { }   // image sans métadonnées lisibles : pas de date, le fichier est copié quand même
        return "";
    }

    // ----- aperçu hors écran -----

    public void Exemple(string quoi)
    {
        if (quoi == "iphone")
        {
            Onglet(1);
            Montrer(new List<Sauvegarde>
            {
                new Sauvegarde { Dossier = "x", Nom = "iPhone de démonstration", Modele = "iPhone 12", Ios = "17.5", Date = "14/11/2026 18:02" },
                new Sauvegarde { Dossier = "y", Nom = "iPad du salon", Modele = "iPad mini", Ios = "12.5", Date = "02/03/2025 09:41", Chiffree = true }
            });
        }
        else if (quoi == "android")
        {
            etatAdb = "device"; serie = "R5DEMO12345"; modele = "Appareil de démonstration";
            infos = Composer(
                new Dictionary<string, string> { { "ro.product.manufacturer", "Démo" }, { "ro.build.version.release", "15" }, { "ro.build.version.security_patch", "2026-11-05" }, { "ro.soc.model", "Démo 8" } },
                new Dictionary<string, string> { { "level", "68" }, { "health", "2" }, { "temperature", "291" } },
                new[] { 128000000000L, 41200000000L }, 8000000000L, serie);
            MontrerAppareil();
        }
    }
}

static class Programme
{
    static void Verifier(bool ok, string quoi) { if (!ok) throw new Exception("essai raté : " + quoi); }

    static void Essais()
    {
        var a = Lecture.Appareils("List of devices attached\r\nR58M123\tdevice\r\nemulator-5554\tunauthorized\r\n\r\n");
        Verifier(a.Count == 2 && a[0][0] == "R58M123" && a[1][1] == "unauthorized", "adb devices");
        Verifier(Lecture.Proprietes("[ro.product.model]: [Pixel 7]\r\n[ro.vide]: []\r\n")["ro.product.model"] == "Pixel 7", "getprop");
        var b = Lecture.Batterie("Current Battery Service state:\r\n  AC powered: false\r\n  level: 73\r\n  health: 2\r\n  temperature: 285\r\n");
        Verifier(b["level"] == "73" && Lecture.Sante(b["health"]) == "Bonne", "batterie");
        var d = Lecture.Stockage("Filesystem 1K-blocks Used Available Use% Mounted on\n/dev/block/dm-5 115249236 60000000 55000000 53% /data\n");
        Verifier(d != null && d[0] == 115249236L * 1024 && d[1] == 55000000L * 1024, "df");
        Verifier(Lecture.Memoire("MemTotal:        7824336 kB\n") == 7824336L * 1024, "meminfo");

        var tmp = Chemin.Combine(Chemin.GetTempPath(), "ludo-essai-" + Guid.NewGuid().ToString("N"));
        try
        {
            var sauv = Chemin.Combine(tmp, @"Users\client\Apple\MobileSync\Backup\0001");
            Directory.CreateDirectory(Chemin.Combine(sauv, "ab"));
            File.WriteAllText(Chemin.Combine(sauv, "Info.plist"), "<?xml version=\"1.0\"?><!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">" +
                "<plist version=\"1.0\"><dict><key>Device Name</key><string>iPhone d'essai</string><key>Product Version</key><string>17.5</string><key>Last Backup Date</key><date>2026-11-14T17:02:00Z</date></dict></plist>");
            File.WriteAllText(Chemin.Combine(sauv, "Manifest.db"), "SQLite format 3\0reste");
            var jpg = new byte[60000]; jpg[0] = 0xFF; jpg[1] = 0xD8; jpg[2] = 0xFF;
            File.WriteAllBytes(Chemin.Combine(sauv, @"ab\abcdef0123456789"), jpg);
            File.WriteAllBytes(Chemin.Combine(sauv, @"ab\vignette00000000"), jpg.Take(2000).ToArray());
            var l = Sauvegarde.Chercher(new[] { tmp });
            Verifier(l.Count == 1 && l[0].Nom == "iPhone d'essai" && l[0].Ios == "17.5" && l[0].Date != "" && !l[0].Chiffree, "recherche de sauvegarde");
            var r = Etabli.Sortir(sauv, Chemin.Combine(tmp, "sortie"), () => false, n => { });
            Verifier(r[0] == 1 && r[1] == 1 && r[2] == 0 && Directory.GetFiles(Chemin.Combine(tmp, @"sortie\Photos"), "*.jpg").Length == 1, "extraction");
            File.WriteAllText(Chemin.Combine(sauv, "Manifest.db"), "illisible parce que chiffré");
            Verifier(Sauvegarde.EstChiffree(sauv), "sauvegarde chiffrée");
        }
        finally { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); }
        Verifier(Etabli.Page("<x>", new List<KeyValuePair<string, string>>()).Contains("&lt;x&gt;"), "fiche échappée");
    }

    static void Apercu(string fichier, string quoi)
    {
        var e = new Etabli();
        e.Exemple(quoi);
        e.Measure(new Size(Etabli.Largeur, Etabli.Hauteur));
        e.Arrange(new Rect(0, 0, Etabli.Largeur, Etabli.Hauteur));
        e.UpdateLayout();
        var image = new RenderTargetBitmap((int)Etabli.Largeur, (int)Etabli.Hauteur, 96, 96, PixelFormats.Pbgra32);
        image.Render(e);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using (var s = File.Create(fichier)) png.Save(s);
    }

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "/essai")
        {
            try { Essais(); return 0; }
            catch (Exception e) { File.WriteAllText(Chemin.Combine(Chemin.GetTempPath(), "ludo-mobiles-essai.txt"), e.ToString()); return 1; }
        }
        if (args.Length == 3 && args[0] == "/apercu") { Apercu(args[1], args[2]); return 0; }

        var application = new Application();
        var etabli = new Etabli();
        var zone = SystemParameters.WorkArea;
        var fenetre = new Window
        {
            Title = "LUDO Mobiles", Content = new Viewbox { Child = etabli, Stretch = Stretch.Uniform },
            Width = Math.Min(Etabli.Largeur + 16, zone.Width), Height = Math.Min(Etabli.Hauteur + 39, zone.Height),
            WindowStartupLocation = WindowStartupLocation.CenterScreen, Background = new SolidColorBrush(Color.FromRgb(10, 14, 23))
        };
        // Si un serveur adb tournait déjà (autre outil), on le laisse en partant.
        bool dejaServeur = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(p => p.Port == 5037);
        var montre = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        montre.Tick += delegate { etabli.Sonder(); };
        fenetre.Loaded += delegate { montre.Start(); etabli.Sonder(); etabli.Chercher(); };
        fenetre.Closed += delegate
        {
            montre.Stop();
            if (dejaServeur || !File.Exists(Adb.Exe)) return;
            string s;
            Adb.Executer("kill-server", out s, 5000, null);
        };
        application.Run(fenetre);
        return 0;
    }
}
