using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls.Primitives;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Win32;

public partial class Studio : Window
{
    // Sur la clé, le moteur voyage à côté de Studio. S'il manque, « Paramètres » permet de le choisir.
    static readonly string Engine = Path.Combine(AppContext.BaseDirectory, "WinNTSetup_x64.exe");
    string engine = Engine, file = "", drivers = "", answer = "", kind = "", mode = "";
    Disk[] disks = [];
    Disk disk;
    Part boot, win;
    int request;
    bool busy;
    List<string> log = [];
    BitmapImage art;
    Button drive, start, target, next;
    TextBlock headline, sub, source, status, style, version;
    Grid map;
    Border navMark;
    Button navHome, navGuide;
    [STAThread]
    public static void Main(string[] args)
    {
        var app = new Application();
        var w = new Studio();
        app.Resources = w.Resources;   // sans cela, les fenêtres de choix ne trouvent pas les pinceaux : texte blanc sur gris clair
        w.Loaded += async (_, _) =>
        {
            if (args.FirstOrDefault() == "--test")
            {
                try { await w.Test(args[1]); app.Shutdown(0); }
                catch (Exception e) { File.WriteAllText(Path.Combine(args[1], "failure.txt"), e.ToString()); app.Shutdown(1); }
            }
            else { await w.Refresh(); if (args.Length == 1 && File.Exists(args[0])) await w.Open(Path.GetFullPath(args[0])); }
        };
        if (args.FirstOrDefault() == "--test") { w.Opacity = 0; w.ShowInTaskbar = false; }
        app.Run(w);
    }
    static SolidColorBrush ColorOf(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
    static LinearGradientBrush Fade(string a, string b, double angle = 90) => new(ColorOf(a).Color, ColorOf(b).Color, angle);
    T Put<T>(T el, double x, double y, double width, double height) where T : FrameworkElement
    {
        el.Width = width; el.Height = height; Canvas.SetLeft(el, x); Canvas.SetTop(el, y); Page.Children.Add(el); return el;
    }
    Border PanelAt(int x, int y, int w, int h, Brush bg, string line = "#425064", int radius = 14) =>
     Put(new Border { Background = bg, BorderBrush = ColorOf(line), BorderThickness = new(1.3), CornerRadius = new(radius) }, x, y, w, h);
    TextBlock Txt(string s, int x, int y, int width, int size, bool bold = false, string color = "#FFFFFF")
    {
        var t = Put(new TextBlock { FontSize = size, Foreground = ColorOf(color), FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis }, x, y, width, size * 1.6);
        Set(t, s); return t;
    }
    static void Set(TextBlock t, string s) { t.Text = s; t.ToolTip = s; }
    Button Btn(string s, int x, int y, int width, int height, Action click, int size = 23, bool flat = false)
    {
        var b = Put(new Button { Content = s, FontSize = size, ToolTip = s }, x, y, width, height);
        if (flat) b.Background = b.BorderBrush = Brushes.Transparent;
        b.Click += (_, _) => Guard(click);
        return b;
    }
    void Guard(Action click) { try { click(); } catch (Exception e) { Note(e.Message); Info("Opération impossible", e.Message); } }
    void Note(string s) => log.Insert(0, $"{DateTime.Now:HH:mm:ss}   {s}");
    Image Piece(int x, int y, int w, int h) => new() { Source = new CroppedBitmap(art, new(x, y, w, h)), Width = w, Height = h, Stretch = Stretch.Fill };
    void Glyph(string glyph, int x, int y, int size)
    {
        var icon = Txt(glyph, x, y, size + 12, size); icon.FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets"); icon.IsHitTestVisible = false;
    }
    void Nav(string title, int y, Action action)
    {
        var b = Btn(title, 12, y - 33, 295, 66, () => { CloseGuide(); action(); }, 24, true);
        b.Padding = new(84, 0, 0, 0); b.HorizontalContentAlignment = HorizontalAlignment.Left;
        if (y == 130) navHome = b;
        if (y == 618) navGuide = b;
        var glyph = y switch { 130 => "\uE7B5", 202 => "\uECA5", 272 => "\uEDA2", 341 => "\uE950", 408 => "\uE790", 478 => "\uE716", 548 => "\uE8A5", 618 => "\uE82D", _ => "\uE713" };
        Glyph(glyph, 40, y - 15, 30);
    }
    // Le repère de la page ouverte, dans la barre de gauche.
    void MarkNav(int y)
    {
        foreach (var b in new[] { navHome, navGuide }) { b.Background = Brushes.Transparent; b.FontWeight = FontWeights.Normal; }
        var on = y == 618 ? navGuide : navHome;
        on.Background = Fade("#133454", "#203C59", 0); on.FontWeight = FontWeights.SemiBold;
        Canvas.SetTop(navMark, y - 33);
    }
    public Studio()
    {
        InitializeComponent();
        var area = SystemParameters.WorkArea; Height = Math.Min(960, Math.Min(area.Height - 24, (area.Width - 24) / 1.5)); Width = Height * 1.5;
        art = new BitmapImage(new Uri("pack://application:,,,/Reference.png"));
        Icon = new CroppedBitmap(art, new(34, 8, 42, 42));
        PanelAt(0, 58, 317, 966, Fade("#151F2E", "#1B2737", 65), "#303D50", 0);
        var title = PanelAt(0, 0, 1536, 58, Fade("#1A2432", "#101621", 0), "#435166", 0);
        title.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 2) Maximize(); else DragMove(); };
        Put(Piece(32, 6, 46, 45), 32, 6, 46, 45).IsHitTestVisible = false;
        Txt("WinDeploy Studio", 93, 12, 400, 24, true).IsHitTestVisible = false;
        Btn("−", 1318, 2, 70, 53, () => WindowState = WindowState.Minimized, 29, true).ToolTip = "Réduire";
        Btn("□", 1390, 2, 70, 53, Maximize, 30, true).ToolTip = "Agrandir ou restaurer";
        Btn("×", 1462, 2, 70, 53, Close, 31, true).ToolTip = "Fermer";
        Nav("Déploiement", 130, () => drive.Focus());
        Nav("Images Windows", 202, Images);
        Nav("Disques", 272, PickDisk);
        Nav("Pilotes", 341, Drivers);
        Nav("Personnalisation", 408, Answers);
        Nav("Profils", 478, Profiles);
        Nav("Journal", 548, () => Info("Journal de session", string.Join("\n\n", log)));
        PanelAt(30, 878, 258, 1, Brushes.Transparent);
        Nav("Guide", 618, OpenGuide);
        Nav("Paramètres", 918, Settings);
        navMark = PanelAt(12, 97, 9, 66, ColorOf("#27D9FF"), "#27D9FF", 5);
        MarkNav(130);
        version = Txt("", 38, 962, 270, 20, false, "#D7E4F3"); EngineLabel();
        Txt("Déploiement", 346, 69, 840, 51, true);
        Btn("        Charger un profil", 1245, 81, 266, 52, LoadProfile);
        Glyph("\uE8B7", 1266, 93, 29);
        var hero = PanelAt(345, 158, 1166, 273, Fade("#0A203C", "#0A192C"));
        var bloom = Put(Piece(708, 161, 800, 267), 708, 161, 800, 267);
        bloom.OpacityMask = new LinearGradientBrush(new GradientStopCollection { new(Colors.Transparent, 0), new(Colors.White, .15), new(Colors.White, 1) }, 0);
        Txt("Image source", 377, 176, 400, 23, true);
        headline = Txt("Sélectionner une image", 376, 207, 680, 41, true);
        sub = Txt("ISO   •   WIM   •   ESD   •   SWM", 377, 264, 670, 24);
        source = Txt("Déposez un fichier ici", 422, 308, 541, 23);
        Glyph("\uE8A5", 379, 312, 29);
        Btn("Changer", 378, 363, 158, 45, PickFile);
        editions = SelectBtn("Éditions", 551, 363, 248, ChooseEdition); ResetEditions();
        PanelAt(345, 454, 1166, 353, Fade("#1F2D40", "#111925", 56));
        Txt("Disque de destination", 370, 462, 960, 34, true);
        Btn("", 1440, 461, 65, 56, async () => await Refresh(), 29, true).FontFamily = new("Segoe MDL2 Assets");
        ((Button)Page.Children[Page.Children.Count - 1]).ToolTip = "Actualiser les disques";
        Glyph("\uEDA2", 382, 531, 44);
        drive = SelectBtn("Recherche des disques…", 452, 531, 798, PickDisk);
        PanelAt(1275, 536, 84, 34, ColorOf("#0D3127"), "#69EDA5", 9);
        style = Txt("…", 1275, 537, 84, 21, true, "#BAFFDC"); style.TextAlignment = TextAlignment.Center;
        map = new Grid();
        Put(new ScrollViewer { Content = map, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled }, 366, 604, 1126, 89);
        Txt("Partition de démarrage", 373, 708, 525, 22);
        Txt("Partition Windows", 944, 708, 530, 22);
        start = SelectBtn("Sélectionner", 373, 745, 535, () => PickPart(true));
        target = SelectBtn("Sélectionner", 944, 745, 532, () => PickPart(false));
        var adv = SelectBtn("            Options avancées", 346, 826, 1165, Advanced);
        adv.Height = 60; adv.FontSize = 26; adv.BorderBrush = ColorOf("#405066");
        Glyph("\uE9E9", 374, 840, 31);
        status = Txt("Sélectionnez une image", 347, 938, 720, 24, true, "#B7D7FF");
        next = Btn("Vérifier et continuer     →", 1085, 923, 425, 66, Review, 27);
        next.FontWeight = FontWeights.SemiBold; next.Background = Fade("#0088FF", "#0056CF"); next.BorderBrush = ColorOf("#34C6FF");
        Drop += async (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] f && f.Length > 0) await Open(f[0]); };
        Closing += (_, e) => { if (running) e.Cancel = true; };
        Note("WinDeploy Studio 0.2  •  Session ouverte");
    }
    void Maximize() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    Button SelectBtn(string s, int x, int y, int width, Action action)
    {
        var b = Btn(s, x, y, width, 45, action);
        b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        var grid = new DockPanel();
        var arrow = new TextBlock { Text = "\uE70D", FontFamily = new("Segoe MDL2 Assets"), FontSize = 21, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(arrow, Dock.Right); grid.Children.Add(arrow);
        grid.Children.Add(new TextBlock { Text = s, TextTrimming = TextTrimming.CharacterEllipsis }); b.Content = grid;
        return b;
    }
    static void Label(Button b, string text) { Set((TextBlock)((DockPanel)b.Content).Children[1], text); b.ToolTip = text; }
}

