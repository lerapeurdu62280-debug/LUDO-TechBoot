// Menu Démarrer S.O.S INFO LUDO pour les Windows Live (remplace celui de WinXShell).
//   LudoMenu.exe /demarrage          reste en mémoire et s'ouvre une fois le bureau prêt
//   LudoMenu.exe /basculer           ouvre ou ferme le menu (bouton Démarrer)
//   LudoMenu.exe /apercu out.png racine largeur hauteur [catégorie|=recherche]   rendu sans fenêtre
// C# 5 : compilé par le csc.exe de .NET Framework (voir construire.ps1).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32.SafeHandles;

class Outil
{
    public string Nom, Categorie, Description, Lancer, Arguments, Icone;
    ImageSource image; bool lue;
    public ImageSource Image
    {
        get { if (!lue) { lue = true; image = Natif.Icone(Icone, 48); } return image; }
    }
}

static class Natif
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int PrivateExtractIcons(string f, int i, int cx, int cy, IntPtr[] h, int[] id, int n, int flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern int SetWindowRgn(IntPtr h, IntPtr zone, bool redessiner);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int l, int h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string classe, string titre);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFile(string n, uint acces, uint partage, IntPtr sec, uint disp, uint flags, IntPtr modele);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool DeviceIoControl(SafeFileHandle h, uint code, int[] entree, int te, byte[] sortie, int ts, out int lu, IntPtr ov);

    public static ImageSource Icone(string fichier, int taille)
    {
        if (string.IsNullOrEmpty(fichier) || !File.Exists(fichier)) return null;
        var h = new IntPtr[1];
        if (PrivateExtractIcons(fichier, 0, taille, taille, h, new int[1], 1, 0) < 1 || h[0] == IntPtr.Zero) return null;
        try
        {
            var s = Imaging.CreateBitmapSourceFromHIcon(h[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            s.Freeze();
            return s;
        }
        finally { DestroyIcon(h[0]); }
    }

    public static bool EstUsb(string lettre)   // "H:"
    {
        using (var h = CreateFile(@"\\.\" + lettre, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
        {
            if (h.IsInvalid) return false;
            var sortie = new byte[64];
            int lu;
            // IOCTL_STORAGE_QUERY_PROPERTY : BusType à l'octet 28 du descripteur ; 7 = USB.
            return DeviceIoControl(h, 0x2D1400, new int[3], 12, sortie, sortie.Length, out lu, IntPtr.Zero) && lu > 31 && BitConverter.ToInt32(sortie, 28) == 7;
        }
    }
}

static class Catalogue
{
    public const string Assistant = "Assistant IA", Essentiels = "Essentiels", Tous = "Tous les outils", Live = "Dans le Live";

    static readonly string[] Ordre = { Essentiels, "Diagnostic matériel", "Disques et stockage", "Récupération de données",
        "Sauvegarde et images", "Maintenance Windows", "Pilotes", "Sécurité", "Diagnostic système", "Journaux et analyse",
        "Réseau et Internet", "Fichiers et archives", "Documents et rapports", "Mobiles et USB", "Supports de démarrage", Live };

    static readonly string[] Favoris = { Assistant, "CrystalDiskInfo", "CPUZ", "CrystalDiskMark", "TestDisk", "PhotoRec", "Explorer++",
        "7-Zip", "WinDirStat", "Everything", "Autoruns", "ProcessExplorer", "BlueScreenView", "SDIO", "Notepad++", "Rufus", "PE Network", "Firefox" };

    static readonly string[][] Inclus = {
        new[] { "7-Zip", @"7Zip\7zFM.exe", "Fichiers et archives", "Lire et extraire des archives." },
        new[] { "Explorer++", @"ExplorerPP\Explorer++.exe", "Fichiers et archives", "Parcourir les disques, copier des fichiers." },
        new[] { "Notepad++", @"NotepadPP\notepad++.exe", "Fichiers et archives", "Lire et éditer textes et journaux." },
        new[] { "CrystalDiskInfo", @"CrystalDiskInfo\DiskInfo.exe", "Diagnostic matériel", "Santé SMART des disques." },
        new[] { "WinDirStat", @"WinDirStat\WinDirStat.exe", "Disques et stockage", "Voir ce qui occupe un disque." },
        new[] { "TestDisk", @"TestDisk\testdisk_win.exe", "Récupération de données", "Retrouver des partitions perdues." },
        new[] { "PhotoRec", @"TestDisk\qphotorec_win.exe", "Récupération de données", "Récupérer des fichiers effacés." },
        new[] { "Rufus", @"Rufus\rufus-4.10p.exe", "Supports de démarrage", "Créer une clé USB. Peut effacer la cible." } };

    public static string Cle()
    {
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (!d.IsReady || d.VolumeLabel != "LUDOBOOT") continue;
                var lettre = d.Name.TrimEnd('\\');
                // Seule une clé USB LUDOBOOT est lue : jamais de programme pris sur le disque d'un client.
                if (Natif.EstUsb(lettre) && Directory.Exists(d.Name + "Outils-portables")) return lettre;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return null;
    }

    static string Ini(string[] lignes, string cle)
    {
        var l = lignes.FirstOrDefault(x => x.StartsWith(cle + "=", StringComparison.OrdinalIgnoreCase));
        return l == null ? "" : l.Substring(cle.Length + 1).Trim();
    }

    static void Ajouter(List<Outil> liste, string nom, string categorie, string description, string lancer, string icone, string args)
    {
        if (File.Exists(lancer))
            liste.Add(new Outil { Nom = nom, Categorie = categorie, Description = description, Lancer = lancer, Icone = icone, Arguments = args });
    }

    public static List<Outil> Lire(string racine)
    {
        var liste = new List<Outil>();
        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (racine != null)
        {
            var ia = racine + @"\IA\LudoIA.exe";
            Ajouter(liste, Assistant, "Diagnostic système", "L'IA analyse le PC et aide à dépanner, sans Internet.", ia, ia, "");
            var outils = racine + @"\Outils-portables\";
            foreach (var i in Inclus) Ajouter(liste, i[0], i[2], i[3], outils + i[1], outils + i[1], "");
            var perso = outils + "Personnels";
            if (Directory.Exists(perso))
                foreach (var dossier in Directory.GetDirectories(perso))
                {
                    var fiche = dossier + @"\ludo-tool.ini";
                    if (!File.Exists(fiche)) continue;
                    var f = File.ReadAllLines(fiche);
                    var exe = Ini(f, "Exe");
                    if (exe.Length == 0) continue;
                    var cible = exe;
                    var lancement = dossier + @"\launch.ini";
                    if (File.Exists(lancement)) { var c = Ini(File.ReadAllLines(lancement), "Executable"); if (c.Length > 0) cible = c; }
                    var cat = Ini(f, "CategoryLabel");
                    if (cat == "Diagnostic et stockage") cat = "Diagnostic matériel";
                    Ajouter(liste, System.IO.Path.GetFileName(dossier), cat.Length == 0 ? "Autres" : cat, Ini(f, "Description"),
                        dossier + @"\" + exe, dossier + @"\" + cible, "");
                }
        }
        Ajouter(liste, "Firefox", Live, "Navigateur Internet.", pf + @"\Firefox\firefox.exe", pf + @"\Firefox\firefox.exe", "");
        Ajouter(liste, "PE Network", Live, "Connexion réseau et Wi-Fi.", pf + @"\PENetwork\PENetwork.exe", pf + @"\PENetwork\PENetwork.exe", "");
        if (liste.All(o => o.Nom != "7-Zip")) Ajouter(liste, "7-Zip", Live, "Archives.", pf + @"\7-Zip\7zFM.exe", pf + @"\7-Zip\7zFM.exe", "");
        if (liste.All(o => o.Nom != "Notepad++")) Ajouter(liste, "Notepad++", Live, "Éditeur de texte.", pf + @"\Notepad++\notepad++.exe", pf + @"\Notepad++\notepad++.exe", "");
        var sys = Environment.SystemDirectory;
        Ajouter(liste, "Invite de commandes", Live, "Ligne de commande (diskpart, DISM, bcdboot).", sys + @"\cmd.exe", sys + @"\cmd.exe", "");
        Ajouter(liste, "DiskPart", Live, "Partitions en ligne de commande. Peut effacer un disque.", sys + @"\diskpart.exe", sys + @"\diskpart.exe", "");
        Ajouter(liste, "Éditeur du registre", Live, "Lire et corriger le registre.", System.IO.Path.GetDirectoryName(sys) + @"\regedit.exe", System.IO.Path.GetDirectoryName(sys) + @"\regedit.exe", "");
        return liste.OrderBy(o => o.Nom, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public static List<string> Categories(List<Outil> outils)
    {
        var presentes = new HashSet<string>(outils.Select(o => o.Categorie));
        var r = Ordre.Where(c => c == Essentiels || presentes.Contains(c)).ToList();
        r.AddRange(presentes.Where(c => !Ordre.Contains(c)).OrderBy(c => c));
        r.Add(Tous);
        return r;
    }

    public static List<Outil> Filtrer(List<Outil> outils, string categorie, string cherche)
    {
        if (cherche.Length > 0)
        {
            var cmp = System.Globalization.CultureInfo.CurrentCulture.CompareInfo;
            var sansAccents = System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace;
            return outils.Where(o => cmp.IndexOf(o.Nom + " " + o.Categorie + " " + o.Description, cherche, sansAccents) >= 0)
                         .OrderByDescending(o => cmp.IndexOf(o.Nom, cherche, sansAccents) >= 0).ToList();
        }
        if (categorie == Tous) return outils;
        if (categorie == Essentiels)
            return Favoris.Select(n => outils.FirstOrDefault(o => o.Nom == n)).Where(o => o != null).ToList();
        return outils.Where(o => o.Categorie == categorie).ToList();
    }
}

class Menu : Grid
{
    public const double Largeur = 1000, Hauteur = 660;
    static readonly Color Nuit = Color.FromRgb(10, 14, 23);
    static readonly Brush Texte = Pinceau(0xEE, 0xF2, 0xF8), Discret = Pinceau(0x93, 0xA3, 0xBC),
        Cyan = Pinceau(0x35, 0xC4, 0xF0), Ambre = Pinceau(0xF5, 0xA8, 0x42), Survol = Voile(22), Trait = Voile(26);

    readonly string dossier = AppDomain.CurrentDomain.BaseDirectory;
    readonly FontFamily titre, corps, glyphes = new FontFamily("Segoe MDL2 Assets");
    readonly StackPanel rail = new StackPanel();
    readonly WrapPanel grille = new WrapPanel();
    readonly ScrollViewer defile = new ScrollViewer();
    readonly TextBlock entete = new TextBlock(), compte = new TextBlock(), pied = new TextBlock(), avisCle = new TextBlock(), invite = new TextBlock();
    public readonly TextBox Recherche = new TextBox();
    List<Outil> outils = new List<Outil>(), visibles = new List<Outil>();
    string categorie = Catalogue.Essentiels;
    int choisi = -1;
    public Action Fermer = delegate { };
    readonly List<Rectangle> signaux = new List<Rectangle>();

    static Brush Pinceau(byte r, byte v, byte b) { var p = new SolidColorBrush(Color.FromRgb(r, v, b)); p.Freeze(); return p; }
    static Brush Voile(byte a) { var p = new SolidColorBrush(Color.FromArgb(a, 255, 255, 255)); p.Freeze(); return p; }

    TextBlock T(string texte, double taille, Brush couleur, FontFamily police, FontWeight poids)
    {
        return new TextBlock { Text = texte, FontSize = taille, Foreground = couleur, FontFamily = police, FontWeight = poids, TextTrimming = TextTrimming.CharacterEllipsis };
    }

    public BitmapSource Photo(Int32Rect zone)
    {
        var f = dossier + "fond.jpg";
        if (!File.Exists(f)) return null;
        var b = new BitmapImage(new Uri(f));
        return new CroppedBitmap(b, zone);
    }

    static ControlTemplate Modele(string xaml)
    {
        return (ControlTemplate)XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
            "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" + xaml + "</ControlTemplate>");
    }

    static readonly ControlTemplate Ligne = Modele(
        "<Border x:Name='f' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='9' Padding='{TemplateBinding Padding}'>" +
        "<ContentPresenter HorizontalAlignment='Stretch' VerticalAlignment='Center'/></Border>" +
        "<ControlTemplate.Triggers>" +
        "<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='f' Property='Background' Value='#1CFFFFFF'/><Setter TargetName='f' Property='BorderBrush' Value='#4035C4F0'/></Trigger>" +
        "<Trigger Property='IsPressed' Value='True'><Setter TargetName='f' Property='Background' Value='#2E35C4F0'/></Trigger>" +
        "</ControlTemplate.Triggers>");

    Button Bouton(object contenu, Thickness marge, Thickness dedans)
    {
        return new Button { Content = contenu, Template = Ligne, Background = Brushes.Transparent, BorderBrush = Brushes.Transparent,
            Margin = marge, Padding = dedans, Cursor = Cursors.Hand, Focusable = false };
    }

    public Menu(FontFamily police, FontFamily policeTitre)
    {
        corps = police; titre = policeTitre;
        Width = Largeur; Height = Hauteur;
        TextElement_SetFont();

        // Verre dépoli : la photo du bureau, floutée une fois pour toutes, puis teintée.
        var fond = new Border { CornerRadius = new CornerRadius(16), Background = new SolidColorBrush(Nuit) };
        var vue = Photo(new Int32Rect(0, 260, 1100, 720));
        if (vue != null)
        {
            var image = new Image { Source = vue, Stretch = Stretch.UniformToFill, Width = Largeur + 80, Height = Hauteur + 80, Effect = new BlurEffect { Radius = 48 } };
            var toile = new Canvas { Width = Largeur, Height = Hauteur };
            Canvas.SetLeft(image, -40); Canvas.SetTop(image, -40);
            toile.Children.Add(image);
            toile.Measure(new Size(Largeur, Hauteur)); toile.Arrange(new Rect(0, 0, Largeur, Hauteur));
            var flou = new RenderTargetBitmap((int)Largeur, (int)Hauteur, 96, 96, PixelFormats.Pbgra32);
            flou.Render(toile);
            fond.Background = new ImageBrush(flou);
        }
        Children.Add(fond);
        Children.Add(new Border { CornerRadius = new CornerRadius(16), Background = new SolidColorBrush(Color.FromArgb(214, Nuit.R, Nuit.G, Nuit.B)),
            BorderThickness = new Thickness(1), BorderBrush = new LinearGradientBrush(Color.FromArgb(90, 255, 255, 255), Color.FromArgb(18, 255, 255, 255), 90) });

        var tout = new Grid { Margin = new Thickness(1) };
        tout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(118) });
        tout.RowDefinitions.Add(new RowDefinition());
        tout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(62) });
        Children.Add(tout);
        tout.Children.Add(Bandeau());

        var milieu = new Grid();
        milieu.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(246) });
        milieu.ColumnDefinitions.Add(new ColumnDefinition());
        SetRow(milieu, 1); tout.Children.Add(milieu);
        milieu.Children.Add(new Border { BorderBrush = Trait, BorderThickness = new Thickness(0, 0, 1, 0), Child = rail });
        rail.Margin = new Thickness(10, 10, 10, 6);

        var droite = new DockPanel { Margin = new Thickness(16, 10, 6, 4) };
        SetColumn(droite, 1); milieu.Children.Add(droite);
        var tete = new DockPanel { Margin = new Thickness(8, 0, 12, 8) };
        compte.FontSize = 12; compte.Foreground = Discret; compte.VerticalAlignment = VerticalAlignment.Bottom;
        DockPanel.SetDock(compte, Dock.Right); tete.Children.Add(compte);
        entete.FontFamily = titre; entete.FontSize = 15; entete.Foreground = Texte;
        tete.Children.Add(entete);
        DockPanel.SetDock(tete, Dock.Top); droite.Children.Add(tete);
        pied.FontSize = 12.5; pied.Foreground = Discret; pied.Margin = new Thickness(8, 6, 8, 2); pied.Height = 18; pied.TextTrimming = TextTrimming.CharacterEllipsis;
        DockPanel.SetDock(pied, Dock.Bottom); droite.Children.Add(pied);
        avisCle.Foreground = Ambre; avisCle.FontSize = 12.5; avisCle.Margin = new Thickness(8, 0, 8, 8); avisCle.TextWrapping = TextWrapping.Wrap;
        avisCle.Text = "Clé LUDOBOOT introuvable. Branchez-la : les outils apparaîtront tout seuls.";
        avisCle.Visibility = Visibility.Collapsed;
        DockPanel.SetDock(avisCle, Dock.Top); droite.Children.Add(avisCle);
        defile.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        defile.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), BarreFine());
        defile.Content = grille;
        droite.Children.Add(defile);

        var bas = Bas();
        SetRow(bas, 2); tout.Children.Add(bas);

        Clip = new RectangleGeometry(new Rect(0, 0, Largeur, Hauteur), 16, 16);
        Recherche.TextChanged += delegate { invite.Visibility = Recherche.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; Afficher(); };
        PreviewKeyDown += Clavier;
    }

    void TextElement_SetFont()
    {
        System.Windows.Documents.TextElement.SetFontFamily(this, corps);
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        UseLayoutRounding = true;
    }

    static Style BarreFine()
    {
        return (Style)XamlReader.Parse(
            "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>" +
            "<Setter Property='Width' Value='8'/><Setter Property='MinWidth' Value='8'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>" +
            "<Grid Background='Transparent'><Track x:Name='PART_Track' IsDirectionReversed='True'><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>" +
            "<Border Background='#40FFFFFF' CornerRadius='3' Margin='1,0'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></Grid>" +
            "</ControlTemplate></Setter.Value></Setter></Style>");
    }

    UIElement Bandeau()
    {
        var g = new Grid { ClipToBounds = true };
        var photo = Photo(new Int32Rect(420, 396, 1500, 178));
        if (photo != null) g.Children.Add(new Image { Source = photo, Stretch = Stretch.UniformToFill });
        var voile = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        voile.GradientStops.Add(new GradientStop(Color.FromArgb(248, Nuit.R, Nuit.G, Nuit.B), 0));
        voile.GradientStops.Add(new GradientStop(Color.FromArgb(205, Nuit.R, Nuit.G, Nuit.B), 0.34));
        voile.GradientStops.Add(new GradientStop(Color.FromArgb(20, Nuit.R, Nuit.G, Nuit.B), 0.62));
        voile.GradientStops.Add(new GradientStop(Color.FromArgb(120, Nuit.R, Nuit.G, Nuit.B), 1));
        g.Children.Add(new Rectangle { Fill = voile });
        g.Children.Add(new Border { BorderBrush = new LinearGradientBrush(Color.FromArgb(0, 245, 168, 66), Color.FromArgb(150, 245, 168, 66), 0), BorderThickness = new Thickness(0, 0, 0, 1) });

        var marque = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(26, 0, 0, 6), HorizontalAlignment = HorizontalAlignment.Left };
        if (File.Exists(dossier + "logo.png"))
        {
            var logo = new Image { Source = new BitmapImage(new Uri(dossier + "logo.png")), Height = 54, Effect = new DropShadowEffect { Color = Color.FromRgb(53, 196, 240), BlurRadius = 26, ShadowDepth = 0, Opacity = 0.75 } };
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
            marque.Children.Add(logo);
        }
        var noms = new StackPanel { Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        noms.Children.Add(T("S.O.S INFO LUDO", 21, Texte, titre, FontWeights.ExtraBold));
        noms.Children.Add(Morse());
        marque.Children.Add(noms);
        g.Children.Add(marque);

        var champ = new Border { Width = 340, Height = 44, CornerRadius = new CornerRadius(22), Background = new SolidColorBrush(Color.FromArgb(225, 8, 12, 20)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(110, 53, 196, 240)), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 22, 0) };
        var dedans = new Grid();
        var loupe = T("\uE721", 15, Cyan, glyphes, FontWeights.Normal);
        loupe.Margin = new Thickness(17, 0, 0, 0); loupe.VerticalAlignment = VerticalAlignment.Center; loupe.HorizontalAlignment = HorizontalAlignment.Left;
        dedans.Children.Add(loupe);
        invite.Text = "Chercher un outil"; invite.Foreground = Discret; invite.FontSize = 14; invite.IsHitTestVisible = false;
        invite.VerticalAlignment = VerticalAlignment.Center; invite.Margin = new Thickness(46, 0, 0, 0);
        dedans.Children.Add(invite);
        Recherche.Background = Brushes.Transparent; Recherche.BorderThickness = new Thickness(0); Recherche.Foreground = Texte; Recherche.CaretBrush = Cyan;
        Recherche.FontSize = 14; Recherche.VerticalAlignment = VerticalAlignment.Center; Recherche.Margin = new Thickness(42, 0, 16, 0);
        dedans.Children.Add(Recherche);
        champ.Child = dedans;
        g.Children.Add(champ);

        var credit = T("Photo : Woodwalker, Wikimedia Commons, CC BY 3.0", 9.5, Discret, corps, FontWeights.Normal);
        credit.HorizontalAlignment = HorizontalAlignment.Right; credit.VerticalAlignment = VerticalAlignment.Bottom; credit.Margin = new Thickness(0, 0, 12, 5);
        g.Children.Add(credit);
        return g;
    }

    // S.O.S en morse, la signature de l'écran de démarrage : une lueur le parcourt.
    UIElement Morse()
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(1, 9, 0, 0) };
        var code = "...---...";
        for (int i = 0; i < code.Length; i++)
        {
            var s = new Rectangle { Width = code[i] == '.' ? 6 : 17, Height = 5, RadiusX = 2.5, RadiusY = 2.5, Fill = Ambre,
                Margin = new Thickness(0, 0, i == 2 || i == 5 ? 13 : 5, 0) };
            signaux.Add(s);
            p.Children.Add(s);
        }
        return p;
    }

    void Signaler()
    {
        for (int i = 0; i < signaux.Count; i++)
        {
            var a = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(i * 130), Duration = TimeSpan.FromSeconds(1.8),
                RepeatBehavior = new RepeatBehavior(2), FillBehavior = FillBehavior.Stop };
            a.KeyFrames.Add(new LinearDoubleKeyFrame(0.35, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            a.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220))));
            a.KeyFrames.Add(new LinearDoubleKeyFrame(0.35, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(900))));
            Timeline.SetDesiredFrameRate(a, 15);
            signaux[i].BeginAnimation(OpacityProperty, a);
        }
    }

    static string Glyphe(string c)
    {
        switch (c)
        {
            case Catalogue.Essentiels: return "\uE735";
            case "Diagnostic matériel": return "\uE950";
            case "Disques et stockage": return "\uEDA2";
            case "Récupération de données": return "\uE81C";
            case "Sauvegarde et images": return "\uE74E";
            case "Maintenance Windows": return "\uE90F";
            case "Pilotes": return "\uE772";
            case "Sécurité": return "\uE72E";
            case "Diagnostic système": return "\uE9D9";
            case "Journaux et analyse": return "\uE7C3";
            case "Réseau et Internet": return "\uE774";
            case "Fichiers et archives": return "\uE8B7";
            case "Documents et rapports": return "\uE8A5";
            case "Mobiles et USB": return "\uE88E";
            case "Supports de démarrage": return "\uE958";
            case Catalogue.Live: return "\uE770";
            case Catalogue.Tous: return "\uE71D";
            default: return "\uE71D";
        }
    }

    void Rail()
    {
        rail.Children.Clear();
        foreach (var c in Catalogue.Categories(outils))
        {
            var nom = c;
            bool actif = c == categorie && Recherche.Text.Length == 0;
            var l = new DockPanel();
            var n = T(Catalogue.Filtrer(outils, c, "").Count.ToString(), 11.5, actif ? Cyan : Discret, corps, FontWeights.Normal);
            n.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(n, Dock.Right); l.Children.Add(n);
            var g = T(Glyphe(c), 14, actif ? Cyan : Discret, glyphes, FontWeights.Normal);
            g.Width = 27; g.VerticalAlignment = VerticalAlignment.Center; l.Children.Add(g);
            l.Children.Add(T(c, 13, actif ? Texte : Discret, corps, actif ? FontWeights.SemiBold : FontWeights.Normal));
            var b = Bouton(l, new Thickness(0), new Thickness(11, 2.5, 11, 2.5));
            b.Height = 27;
            if (actif) { b.Background = new LinearGradientBrush(Color.FromArgb(60, 53, 196, 240), Color.FromArgb(10, 53, 196, 240), 0); b.BorderBrush = new SolidColorBrush(Color.FromArgb(70, 53, 196, 240)); }
            b.Click += delegate { categorie = nom; if (Recherche.Text.Length > 0) Recherche.Text = ""; else Afficher(); Recherche.Focus(); };
            rail.Children.Add(b);
        }
    }

    UIElement Tuile(Outil o, int i)
    {
        var l = new DockPanel();
        FrameworkElement icone;
        if (o.Image != null) icone = new Image { Source = o.Image, Width = 34, Height = 34 };
        else { var t = T(Glyphe(o.Categorie), 24, Cyan, glyphes, FontWeights.Normal); t.Width = 34; t.TextAlignment = TextAlignment.Center; icone = t; }
        RenderOptions.SetBitmapScalingMode(icone, BitmapScalingMode.HighQuality);
        icone.Margin = new Thickness(0, 0, 11, 0); icone.VerticalAlignment = VerticalAlignment.Center;
        l.Children.Add(icone);
        var textes = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        textes.Children.Add(T(o.Nom, 13, Texte, corps, FontWeights.SemiBold));
        var d = T(o.Description, 11, Discret, corps, FontWeights.Normal);
        d.TextWrapping = TextWrapping.Wrap; d.LineHeight = 14; d.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; d.MaxHeight = 28;
        textes.Children.Add(d);
        l.Children.Add(textes);
        var b = Bouton(l, new Thickness(3), new Thickness(9, 0, 8, 0));
        b.Width = 232; b.Height = 62;
        if (i == choisi) { b.Background = new SolidColorBrush(Color.FromArgb(46, 53, 196, 240)); b.BorderBrush = Cyan; }
        b.Click += delegate { Lancer(o); };
        b.MouseEnter += delegate { pied.Text = o.Description; };
        return b;
    }

    public void Charger(List<Outil> liste, bool cle)
    {
        outils = liste;
        avisCle.Visibility = cle ? Visibility.Collapsed : Visibility.Visible;
        if (!cle && categorie == Catalogue.Essentiels) categorie = Catalogue.Live;
        if (cle && categorie == Catalogue.Live) categorie = Catalogue.Essentiels;
        Afficher();
    }

    public void Ouvrir(string cat)
    {
        categorie = cat;
        Recherche.Text = "";
        Afficher();
        Signaler();
    }

    void Afficher()
    {
        var cherche = Recherche.Text.Trim();
        visibles = Catalogue.Filtrer(outils, categorie, cherche);
        choisi = cherche.Length > 0 && visibles.Count > 0 ? 0 : -1;
        entete.Text = cherche.Length > 0 ? "Résultats" : categorie;
        compte.Text = visibles.Count + (visibles.Count > 1 ? " outils" : " outil");
        pied.Text = visibles.Count == 0 ? "Aucun outil ne correspond à « " + cherche + " »." : "Entrée lance, Échap ferme.";
        Dessiner();
        Rail();
        defile.ScrollToTop();
    }

    void Dessiner()
    {
        grille.Children.Clear();
        for (int i = 0; i < visibles.Count; i++) grille.Children.Add(Tuile(visibles[i], i));
    }

    void Clavier(object s, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { if (Recherche.Text.Length > 0) Recherche.Text = ""; else Fermer(); e.Handled = true; return; }
        if (e.Key == Key.Enter) { if (visibles.Count > 0) Lancer(visibles[Math.Max(choisi, 0)]); e.Handled = true; return; }
        int pas = e.Key == Key.Down ? 3 : e.Key == Key.Up ? -3 : e.Key == Key.Tab ? 1 : 0;
        if (pas == 0 || visibles.Count == 0) return;
        choisi = choisi < 0 ? 0 : Math.Max(0, Math.Min(visibles.Count - 1, choisi + pas));
        Dessiner();
        ((FrameworkElement)grille.Children[choisi]).BringIntoView();
        pied.Text = visibles[choisi].Description;
        e.Handled = true;
    }

    void Lancer(Outil o) { Executer(o.Lancer, o.Arguments); }

    public bool OuvrirAssistant()
    {
        var a = outils.FirstOrDefault(o => o.Nom == Catalogue.Assistant);
        if (a != null) Lancer(a);
        return a != null;
    }

    void Executer(string fichier, string args)
    {
        try
        {
            Process.Start(new ProcessStartInfo(fichier, args) { UseShellExecute = true, WorkingDirectory = System.IO.Path.GetDirectoryName(fichier) });
            Fermer();
        }
        catch (Exception ex) { pied.Text = "Impossible de lancer : " + ex.Message; }
    }

    UIElement Bas()
    {
        var fond = new Border { Background = new SolidColorBrush(Color.FromArgb(120, 3, 5, 10)), BorderBrush = Trait, BorderThickness = new Thickness(0, 1, 0, 0) };
        var d = new DockPanel { LastChildFill = false, Margin = new Thickness(12, 0, 12, 0) };
        var sys = Environment.SystemDirectory + @"\";
        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        Action<string, string, Dock, Brush, Action> action = delegate(string glyphe, string libelle, Dock cote, Brush couleur, Action clic)
        {
            var l = new StackPanel { Orientation = Orientation.Horizontal };
            var g = T(glyphe, 15, couleur, glyphes, FontWeights.Normal); g.VerticalAlignment = VerticalAlignment.Center; g.Margin = new Thickness(0, 0, 9, 0);
            l.Children.Add(g);
            l.Children.Add(T(libelle, 13, Texte, corps, FontWeights.Normal));
            var b = Bouton(l, new Thickness(2, 0, 2, 0), new Thickness(12, 8, 12, 8));
            b.VerticalAlignment = VerticalAlignment.Center;
            b.Click += delegate { clic(); };
            DockPanel.SetDock(b, cote);
            d.Children.Add(b);
        };
        action("\uE7F4", "Ce PC", Dock.Left, Cyan, delegate
        {
            // Explorer++ de la clé s'il est là, sinon celui de Windows.
            var e = outils.FirstOrDefault(o => o.Nom == "Explorer++");
            Executer(e != null ? e.Lancer : System.IO.Path.GetDirectoryName(Environment.SystemDirectory) + @"\explorer.exe", "");
        });
        action("\uE756", "Invite de commandes", Dock.Left, Cyan, delegate { Executer(sys + "cmd.exe", ""); });
        action("\uE774", "Réseau", Dock.Left, Cyan, delegate { Executer(pf + @"\PENetwork\PENetwork.exe", ""); });
        action("\uE950", "Pilotes", Dock.Left, Cyan, delegate
        {
            pied.Text = Pilotes.Installer(Catalogue.Cle());
        });
        action("\uE7E8", "Éteindre", Dock.Right, Ambre, delegate { Executer(sys + "wpeutil.exe", "Shutdown"); });
        action("\uE72C", "Redémarrer", Dock.Right, Ambre, delegate { Executer(sys + "wpeutil.exe", "Reboot"); });
        fond.Child = d;
        return fond;
    }
}

/// <summary>Les pilotes génériques de la clé (Pilotes\SDIO), installés dans le Live seulement.</summary>
static class Pilotes
{
    static Process encours;

    /// <returns>La phrase à afficher en bas du menu.</returns>
    public static string Installer(string cle)
    {
        // Jamais sur un vrai Windows : le Live est toujours sur X:.
        if (!Environment.SystemDirectory.StartsWith("X:", StringComparison.OrdinalIgnoreCase)) return "Les pilotes ne s'installent que dans le Live.";
        if (encours != null && !encours.HasExited) return "Installation des pilotes déjà en cours…";
        var dossier = cle + @"\Pilotes\SDIO";
        if (cle == null || !File.Exists(dossier + @"\ludo.txt")) return "Pilotes absents de la clé.";
        var programmes = Directory.GetFiles(dossier, "SDIO_x64_R*.exe");
        if (programmes.Length == 0) return "Pilotes absents de la clé.";
        try
        {
            encours = Process.Start(new ProcessStartInfo(programmes[0], "-script:ludo.txt \"" + cle + "\\LUDO-Travail\\SDIO\"") { UseShellExecute = false, WorkingDirectory = dossier });
            return "Installation des pilotes lancée : le réseau arrive dans une à deux minutes.";
        }
        catch (Exception e) { return "Pilotes : " + e.Message; }
    }
}

class Programme
{
    const string Signal = "LudoMenuBasculer", Unique = "LudoMenuResident";
    static Window fenetre; static Menu menu; static DateTime cache = DateTime.MinValue; static string cle;

    static FontFamily Police(string nom, string secours)
    {
        var d = AppDomain.CurrentDomain.BaseDirectory + @"polices\";
        return Directory.Exists(d) ? new FontFamily(new Uri(d), "./#" + nom + ", " + secours) : new FontFamily(secours);
    }

    static Menu Creer() { return new Menu(Police("Manrope ExtraLight", "Segoe UI"), Police("Unbounded", "Segoe UI")); }

    [STAThread]
    static int Main(string[] args)
    {
        var mode = args.Length > 0 ? args[0] : "/basculer";
        if (mode == "/apercu") return Apercu(args);

        bool nouveau;
        var verrou = new Mutex(true, Unique, out nouveau);
        var signal = new EventWaitHandle(false, EventResetMode.AutoReset, Signal);
        if (!nouveau)
        {
            Natif.AllowSetForegroundWindow(-1);
            if (mode == "/basculer") signal.Set();
            return 0;
        }

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
        {
            File.AppendAllText(System.IO.Path.GetTempPath() + "LudoMenu.log", e.Exception + Environment.NewLine);
            e.Handled = true;
        };
        menu = Creer();
        menu.Fermer = Cacher;
        fenetre = new Window { WindowStyle = WindowStyle.None, Background = new SolidColorBrush(Color.FromRgb(10, 14, 23)), ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false, Topmost = true, Title = "LUDO Menu", Content = new Viewbox { Child = menu, StretchDirection = StretchDirection.DownOnly } };
        fenetre.Deactivated += delegate { Cacher(); };
        Relire();
        // Au démarrage du Live : réseau, disques, USB, pavé tactile, sans rien demander au technicien.
        if (mode == "/demarrage") Pilotes.Installer(cle);
        var veille = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        veille.Tick += delegate { if (Catalogue.Cle() != cle) Relire(); };
        veille.Start();
        ThreadPool.RegisterWaitForSingleObject(signal, delegate { app.Dispatcher.BeginInvoke(new Action(Basculer)); }, null, -1, false);
        if (mode != "/demarrage") Basculer();
        else
        {
            // Attendre le bureau (et la fin de l'écran de chargement) avant de se montrer une première fois.
            int tours = 0;
            var attente = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            attente.Tick += delegate
            {
                tours++;
                bool pret = Process.GetProcessesByName("WinXShell").Length > 0 && Natif.FindWindow(null, "PhoenixPE_SplashWnd") == IntPtr.Zero;
                if (tours > 5 && (pret || tours > 120))
                {
                    attente.Stop();
                    // L'assistant est le coeur de la clé : il s'ouvre en premier, le menu reste sur Démarrer.
                    if (!menu.OuvrirAssistant() && !fenetre.IsVisible) Basculer();
                }
            };
            attente.Start();
        }
        app.Run();
        GC.KeepAlive(verrou);
        return 0;
    }

    static void Relire()
    {
        cle = Catalogue.Cle();
        menu.Charger(Catalogue.Lire(cle), cle != null);
    }

    static void Cacher()
    {
        if (!fenetre.IsVisible) return;
        cache = DateTime.UtcNow;
        fenetre.Hide();
    }

    static void Basculer()
    {
        if (fenetre.IsVisible) { Cacher(); return; }
        // Le clic sur Démarrer a déjà fermé le menu en lui retirant le focus : ne pas le rouvrir.
        if ((DateTime.UtcNow - cache).TotalMilliseconds < 700) return;
        var zone = SystemParameters.WorkArea;
        double bas = zone.Height < SystemParameters.PrimaryScreenHeight ? zone.Bottom : SystemParameters.PrimaryScreenHeight - 40;
        double echelle = Math.Min(1, Math.Min(zone.Width / (Menu.Largeur + 16), bas / (Menu.Hauteur + 16)));
        fenetre.Width = Math.Floor(Menu.Largeur * echelle);
        fenetre.Height = Math.Floor(Menu.Hauteur * echelle);
        fenetre.Left = 8;
        fenetre.Top = bas - fenetre.Height - 8;
        menu.Ouvrir(cle != null ? Catalogue.Essentiels : Catalogue.Live);

        var glisse = new TranslateTransform(0, 22);
        menu.RenderTransform = glisse;
        var courbe = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duree = TimeSpan.FromMilliseconds(220);
        menu.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, duree) { EasingFunction = courbe });
        glisse.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(22, 0, duree) { EasingFunction = courbe });
        fenetre.Show();
        var poignee = new WindowInteropHelper(fenetre).Handle;
        var ppp = PresentationSource.FromVisual(fenetre).CompositionTarget.TransformToDevice.M11;
        int rayon = (int)(32 * echelle * ppp);
        Natif.SetWindowRgn(poignee, Natif.CreateRoundRectRgn(0, 0, (int)(fenetre.Width * ppp) + 1, (int)(fenetre.Height * ppp) + 1, rayon, rayon), true);
        fenetre.Activate();
        Natif.SetForegroundWindow(poignee);
        menu.Recherche.Focus();
    }

    // Rendu du menu posé sur le fond d'écran, sans ouvrir de fenêtre : pour juger le dessin.
    static int Apercu(string[] args)
    {
        int l = int.Parse(args[3]), h = int.Parse(args[4]);
        var m = Creer();
        m.Charger(Catalogue.Lire(args[2].TrimEnd('\\')), true);
        if (args.Length > 5)
        {
            if (args[5].StartsWith("=")) m.Recherche.Text = args[5].Substring(1);
            else m.Ouvrir(args[5]);
        }
        var scene = new Grid { Width = l, Height = h, Background = Brushes.Black };
        var fond = AppDomain.CurrentDomain.BaseDirectory + "fond.jpg";
        if (File.Exists(fond)) scene.Children.Add(new Image { Source = new BitmapImage(new Uri(fond)), Stretch = Stretch.UniformToFill });
        double echelle = Math.Min(1, Math.Min(l / (Menu.Largeur + 28), (h - 40) / (Menu.Hauteur + 28)));
        var vue = new Viewbox { Child = m, Width = Menu.Largeur * echelle, Height = Menu.Hauteur * echelle,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(14 * echelle, 0, 0, 40 + 6 * echelle) };
        scene.Children.Add(vue);
        scene.Children.Add(new Rectangle { Height = 40, VerticalAlignment = VerticalAlignment.Bottom, Fill = new SolidColorBrush(Color.FromRgb(28, 28, 32)) });
        scene.Measure(new Size(l, h)); scene.Arrange(new Rect(0, 0, l, h)); scene.UpdateLayout();
        var image = new RenderTargetBitmap(l, h, 96, 96, PixelFormats.Pbgra32);
        image.Render(scene);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using (var s = File.Create(args[1])) png.Save(s);
        return 0;
    }
}
