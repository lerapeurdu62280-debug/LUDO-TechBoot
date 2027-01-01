using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public partial class Studio
{
    // Titre, texte, commandes à taper, mise en garde.
    static readonly (string Title, string Text, string Commands, string Warning)[] GuideSteps =
    [
        ("Sauver les données du client",
         "Avant de toucher au disque, copie les fichiers du client sur un autre support : menu S.O.S INFO LUDO, Assistant IA, bouton « 1 Sauvegarder ».\nNote l’édition déjà installée (Famille ou Professionnel) : la licence numérique du PC ne s’active que sur la même.",
         "", "L’étape 2 efface tout le disque choisi. Sans sauvegarde vérifiée, ne continue pas."),
        ("Préparer le disque",
         "Ouvre « Invite de commandes » en bas du menu et tape les lignes une par une. Après « list disk », repère le disque du PC à sa taille et remplace N par son numéro.",
         "diskpart\nlist disk\nselect disk N\nclean\nconvert gpt\ncreate partition efi size=200\nformat quick fs=fat32\nassign letter=S\ncreate partition primary\nformat quick fs=ntfs\nassign letter=W\nexit",
         "« clean » efface le disque sélectionné sans demander de confirmation. La clé LUDO et les disques externes sont aussi dans la liste."),
        ("Choisir Windows",
         "Bouton « Changer » : l’ISO est sur la clé (dossier ISO\\11-Windows), un fichier install.wim ou install.esd convient aussi.\nBouton « Éditions » : prends celle qui correspond à la licence du PC.",
         "", ""),
        ("Choisir les deux partitions",
         "Dans « Disque de destination », vérifie que c’est le disque préparé.\nPartition de démarrage : S: (FAT32, 200 Mo). Partition Windows : W: (NTFS).",
         "", "Studio refuse une partition Windows qui n’est pas vide. C’est voulu."),
        ("Lancer l’installation",
         "« Vérifier et continuer », relis le récapitulatif, puis tape INSTALLER W: en majuscules, puis « Installer maintenant ».\nLa fenêtre de WinNTSetup s’ouvre et avance seule : ne ferme rien, ne débranche rien.",
         "", "Si WinNTSetup affiche une erreur, lis-la puis ferme sa fenêtre : Studio reprend la main et donne le bilan."),
        ("Redémarrer",
         "Ferme Studio, menu, « Redémarrer », puis retire la clé quand l’écran s’éteint.\nWindows termine sa préparation au premier démarrage : langue, compte, réseau.",
         "", "Si Studio coince, ouvre « WinNTSetup » dans le menu : source install.wim, démarrage S:, Windows W:, puis « Installation »."),
    ];

    readonly HashSet<int> guideDone = [];
    List<UIElement> behind = [];
    int guideFrom;
    bool guideOpen;

    void OpenGuide()
    {
        guideOpen = true;
        // La page du déploiement reste en place, masquée : son état est retrouvé au retour.
        behind = Page.Children.Cast<UIElement>().Where(e => Canvas.GetLeft(e) >= 317 && Canvas.GetTop(e) >= 58 && e.Visibility == Visibility.Visible).ToList();
        behind.ForEach(e => e.Visibility = Visibility.Hidden);
        guideFrom = Page.Children.Count;
        MarkNav(618);
        Txt("Guide d’installation", 346, 69, 800, 51, true);
        Btn("Retour au déploiement", 1185, 81, 326, 52, CloseGuide, 22);
        var count = Txt("", 348, 146, 900, 21, false, "#B7D7FF");
        void Count() => Set(count, $"Windows   •   {guideDone.Count} sur {GuideSteps.Length} étapes faites   •   coche au fil de l’intervention");
        Count();
        var list = new StackPanel { Margin = new(0, 0, 14, 0) };
        for (int i = 0; i < GuideSteps.Length; i++) list.Children.Add(GuideCard(i, Count));
        Put(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }, 346, 190, 1165, 812);
    }

    Border GuideCard(int index, System.Action changed)
    {
        var step = GuideSteps[index];
        var card = new Border { Background = Fade("#1F2D40", "#111925", 56), BorderBrush = ColorOf("#425064"), BorderThickness = new(1.3), CornerRadius = new(14), Padding = new(26, 20, 26, 22), Margin = new(0, 0, 0, 14) };
        var tick = new Button { Width = 52, Height = 52, Padding = new(0), FontSize = 22, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Top, HorizontalContentAlignment = HorizontalAlignment.Center, Margin = new(0, 0, 22, 0), Style = (Style)FindResource(typeof(Button)) };
        void Show()
        {
            bool done = guideDone.Contains(index);
            tick.Content = done ? "✓" : (index + 1).ToString();
            tick.ToolTip = done ? "Étape faite" : "Marquer l’étape comme faite";
            tick.Background = ColorOf(done ? "#0D5A3A" : "#182333");
            tick.BorderBrush = ColorOf(done ? "#69EDA5" : "#27D9FF");
            card.Opacity = done ? 0.6 : 1;
        }
        tick.Click += (_, _) => { if (!guideDone.Remove(index)) guideDone.Add(index); Show(); changed(); };
        Show();

        // Les guillemets et les deux-points ne restent pas seuls en bout de ligne.
        static string Together(string s) => s.Replace("« ", "«\u00A0").Replace(" »", "\u00A0»").Replace(" : ", "\u00A0: ");
        var body = new StackPanel();
        body.Children.Add(new TextBlock { Text = step.Title, FontSize = 25, FontWeight = FontWeights.Bold });
        body.Children.Add(new TextBlock { Text = Together(step.Text), FontSize = 19, LineHeight = 29, TextWrapping = TextWrapping.Wrap, Foreground = ColorOf("#CCDEF4"), Margin = new(0, 7, 0, 0) });
        if (step.Commands != "")
            body.Children.Add(new Border
            {
                Background = ColorOf("#0A111D"), CornerRadius = new(10), Padding = new(18, 12, 18, 12), Margin = new(0, 12, 0, 0),
                Child = new TextBlock { Text = step.Commands, FontFamily = new("Consolas"), FontSize = 19, LineHeight = 27, Foreground = ColorOf("#BFEAFF") }
            });
        if (step.Warning != "")
            body.Children.Add(new Border
            {
                Background = ColorOf("#26F7B948"), CornerRadius = new(10), Padding = new(16, 10, 16, 10), Margin = new(0, 12, 0, 0),
                Child = new TextBlock { Text = Together(step.Warning), FontSize = 18, TextWrapping = TextWrapping.Wrap, Foreground = ColorOf("#FFD489") }
            });

        var row = new DockPanel();
        DockPanel.SetDock(tick, Dock.Left);
        row.Children.Add(tick);
        row.Children.Add(body);
        card.Child = row;
        return card;
    }

    void CloseGuide()
    {
        if (!guideOpen) return;
        guideOpen = false;
        Page.Children.RemoveRange(guideFrom, Page.Children.Count - guideFrom);
        behind.ForEach(e => e.Visibility = Visibility.Visible);
        MarkNav(130);
    }
}
