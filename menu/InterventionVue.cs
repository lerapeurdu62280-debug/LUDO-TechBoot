// Écrans des quatre étapes, posés dans la carte de droite de l'assistant.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Assistant
{
    static readonly string[] NomsEtapes = { "Sauvegarder", "Journaux", "Pilotes", "Fiche client" };
    readonly Button[] etapes = new Button[4];
    readonly bool[] faites = new bool[4];
    readonly ScrollViewer volet = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed };
    UIElement discussion;

    readonly List<string> travaux = new List<string>();   // ce qui a vraiment été fait, repris dans la fiche
    List<string> journaux = new List<string>(), alertesJournaux = new List<string>();
    string client = "", observations = "";
    StackPanel voletEnCours;
    int etapeOuverte = -1, etapeEnCours = -1;
    public bool Travail { get { return etapeEnCours >= 0; } }

    UIElement Fil(UIElement contenuDiscussion)
    {
        discussion = contenuDiscussion;
        var bande = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 6, 12) };
        for (var i = 0; i < 4; i++)
        {
            var n = i;
            etapes[i] = Bouton("", delegate { if (etapeOuverte == n) Revenir(); else Etape(n); }, HorizontalAlignment.Center);
            etapes[i].Padding = new Thickness(6, 8, 6, 8); etapes[i].Margin = new Thickness(i == 0 ? 0 : 3, 0, i == 3 ? 0 : 3, 0);
            bande.Children.Add(etapes[i]);
        }
        Numeroter();
        var tout = new DockPanel { Margin = new Thickness(16, 14, 10, 12) };
        DockPanel.SetDock(bande, Dock.Top); tout.Children.Add(bande);
        var scene = new Grid(); scene.Children.Add(discussion); scene.Children.Add(volet); tout.Children.Add(scene);
        return tout;
    }

    void Numeroter()
    {
        for (var i = 0; i < 4; i++)
        {
            var ouverte = etapeOuverte == i;
            var rond = new Border
            {
                Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 8, 0),
                Background = faites[i] ? Vert : P(ouverte ? "#35C4F0" : "#26FFFFFF"),
                Child = new TextBlock { Text = faites[i] ? "✓" : (i + 1).ToString(), FontSize = 11, FontWeight = FontWeights.Bold, Foreground = faites[i] || ouverte ? P("#0A0E17") : Texte, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            p.Children.Add(rond);
            var nom = T(NomsEtapes[i], 12.5, Texte, corps, FontWeights.SemiBold); nom.VerticalAlignment = VerticalAlignment.Center;
            p.Children.Add(nom);
            etapes[i].Content = p;
            etapes[i].Background = P(ouverte ? "#2E35C4F0" : "#14FFFFFF");
            etapes[i].BorderBrush = P(ouverte ? "#B035C4F0" : "#2AFFFFFF");
        }
    }

    public void Revenir()
    {
        etapeOuverte = -1; volet.Visibility = Visibility.Collapsed; discussion.Visibility = Visibility.Visible;
        Numeroter();
    }

    public void Etape(int n)
    {
        etapeOuverte = n; discussion.Visibility = Visibility.Collapsed; volet.Visibility = Visibility.Visible;
        Numeroter();
        volet.ScrollToTop();
        if (etapeEnCours == n) { volet.Content = voletEnCours; return; }   // la progression reste visible
        var p = new StackPanel { Margin = new Thickness(2, 0, 12, 4) };
        var tete = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var retour = Bouton("Retour à la discussion", Revenir, HorizontalAlignment.Center); retour.FontSize = 12; retour.Padding = new Thickness(12, 6, 12, 6);
        DockPanel.SetDock(retour, Dock.Right); tete.Children.Add(retour);
        tete.Children.Add(T(new[] { "Sauvegarde client", "Journaux du Windows en panne", "Export des pilotes", "Fiche d'intervention" }[n], 17, Texte, titre, FontWeights.SemiBold));
        p.Children.Add(tete);
        volet.Content = p;
        if (n == 0) VoletSauvegarde(p); else if (n == 1) VoletJournaux(p); else if (n == 2) VoletPilotes(p); else VoletFiche(p);
    }

    // ---- éléments communs ----

    TextBlock Ligne(StackPanel p, string texte, Brush couleur, double taille)
    {
        var t = T(texte, taille, couleur, corps, FontWeights.Normal); t.Margin = new Thickness(0, 0, 0, 8);
        p.Children.Add(t);
        return t;
    }

    void Rubrique(StackPanel p, string texte)
    {
        var t = T(texte, 11, Cyan, titre, FontWeights.SemiBold); t.Margin = new Thickness(0, 6, 0, 6);
        p.Children.Add(t);
    }

    Button Principal(string libelle, Action clic)
    {
        var b = Bouton(libelle, clic, HorizontalAlignment.Center);
        b.Background = P("#3335C4F0"); b.BorderBrush = P("#9035C4F0"); b.FontWeight = FontWeights.SemiBold;
        b.HorizontalAlignment = HorizontalAlignment.Left; b.Padding = new Thickness(22, 10, 22, 10); b.Margin = new Thickness(0, 8, 0, 8);
        return b;
    }

    // Liste à cocher faite de boutons ; renvoie les rangs choisis (mis à jour à chaque clic).
    HashSet<int> Choix(StackPanel p, IList<string> libelles, bool plusieurs, bool tout, Action change)
    {
        var choisis = new HashSet<int>(tout ? Enumerable.Range(0, libelles.Count) : libelles.Count == 1 ? new[] { 0 } : new int[0]);
        Panel zone = plusieurs ? (Panel)new WrapPanel() : new StackPanel();
        var boutons = new List<Button>();
        Action peindre = delegate
        {
            for (var i = 0; i < boutons.Count; i++)
            {
                var oui = choisis.Contains(i);
                boutons[i].Content = (oui ? "✓  " : "○  ") + libelles[i];
                boutons[i].Background = P(oui ? "#2635C4F0" : "#0CFFFFFF");
                boutons[i].BorderBrush = P(oui ? "#9035C4F0" : "#22FFFFFF");
            }
        };
        for (var i = 0; i < libelles.Count; i++)
        {
            var n = i;
            var b = Bouton("", delegate
            {
                if (!plusieurs) choisis.Clear();
                if (!choisis.Add(n)) choisis.Remove(n);
                peindre();
                if (change != null) change();
            }, HorizontalAlignment.Left);
            b.FontSize = 12.5; b.Padding = new Thickness(12, 7, 12, 7); b.Margin = new Thickness(0, 0, 6, 5);
            boutons.Add(b); zone.Children.Add(b);
        }
        peindre();
        p.Children.Add(zone);
        return choisis;
    }

    TextBox Champ(StackPanel p, string valeur, double hauteur, Action<string> change)
    {
        var t = new TextBox
        {
            Text = valeur, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Texte, CaretBrush = Cyan, FontFamily = corps, FontSize = 13.5,
            AcceptsReturn = hauteur > 40, TextWrapping = hauteur > 40 ? TextWrapping.Wrap : TextWrapping.NoWrap, Margin = new Thickness(10, 6, 10, 6),
            VerticalScrollBarVisibility = hauteur > 40 ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden
        };
        t.TextChanged += delegate { change(t.Text); };
        p.Children.Add(new Border { Height = hauteur, CornerRadius = new CornerRadius(10), Background = P("#E6080C14"), BorderBrush = P("#40FFFFFF"), BorderThickness = new Thickness(1), Child = t, Margin = new Thickness(0, 0, 0, 6) });
        return t;
    }

    // Choix du Windows du client ; « choisi » reçoit la racine (D:\) et redessine la suite.
    void ChoisirWindows(StackPanel p, Action<StackPanel, string> choisi)
    {
        foreach (var v in Client.Verrouilles())
            Ligne(p, "Volume " + v + " illisible : s'il est chiffré, déverrouille-le (manage-bde -unlock " + v.TrimEnd('\\') + " -RecoveryPassword <clé>).", Ambre, 12.5);
        var racines = Client.Windows();
        if (racines.Count == 0) { Ligne(p, "Aucun Windows de client trouvé sur les disques de ce PC.", Ambre, 13.5); Actualiser(p); return; }
        Rubrique(p, "Windows du client");
        var suite = new StackPanel();
        HashSet<int> pris = null;
        Action montrer = delegate { suite.Children.Clear(); if (pris.Count == 1) choisi(suite, racines[pris.First()]); };
        pris = Choix(p, racines.Select(r => r + "  " + new DriveInfo(r).VolumeLabel).ToList(), false, false, delegate { montrer(); });
        p.Children.Add(suite);
        montrer();
    }

    void Actualiser(StackPanel p)
    {
        var b = Bouton("Actualiser les disques", delegate { Etape(etapeOuverte); }, HorizontalAlignment.Center);
        b.HorizontalAlignment = HorizontalAlignment.Left; b.FontSize = 12; b.Padding = new Thickness(12, 6, 12, 6);
        p.Children.Add(b);
    }

    // Une seule tâche longue à la fois ; la fenêtre refuse de se fermer tant qu'elle tourne.
    bool Lancer(int n, Button bouton, Action<Action<string, double>> travail, Action fin)
    {
        if (Travail) { MessageEtape("Une tâche est déjà en cours : attends sa fin."); return false; }
        var page = (StackPanel)volet.Content;
        var suivi = new StackPanel();
        var texte = Ligne(suivi, "Préparation…", Texte, 13);
        var jauge = new Border { Height = 8, CornerRadius = new CornerRadius(4), Background = Cyan, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
        var piste = new Border { Height = 8, CornerRadius = new CornerRadius(4), Background = P("#1FFFFFFF"), Child = jauge, Margin = new Thickness(0, 0, 0, 8) };
        suivi.Children.Add(piste);
        var annuler = Bouton("Annuler", delegate { Copie.Arret = true; texte.Text = "Annulation…"; }, HorizontalAlignment.Center);
        annuler.HorizontalAlignment = HorizontalAlignment.Left;
        suivi.Children.Add(annuler);
        page.Children.Insert(1, suivi);
        volet.ScrollToTop();
        bouton.IsEnabled = false;
        Copie.Arret = false; etapeEnCours = n; voletEnCours = page;
        Action<string, double> avance = delegate(string t, double part)
        {
            UI(delegate { if (!Copie.Arret) texte.Text = t; jauge.Width = Math.Max(0, Math.Min(1, part)) * piste.ActualWidth; });
        };
        new Thread(delegate()
        {
            Exception erreur = null;
            try { travail(avance); }
            catch (Exception e) { erreur = e; }
            UI(delegate
            {
                etapeEnCours = -1; voletEnCours = null; page.Children.Remove(suivi); bouton.IsEnabled = true;
                if (erreur != null) { Revenir(); Bulle("alerte", NomsEtapes[n] + " : " + erreur.Message); }
                else fin();
            });
        }) { IsBackground = true }.Start();
        return true;
    }

    public void MessageEtape(string message)
    {
        Revenir(); Bulle("alerte", message);
    }

    void Terminer(int n, bool reussi, string bulle, string genre)
    {
        if (reussi) faites[n] = true;
        Revenir();
        Bulle(genre, bulle);
    }

    // ---- 1. Sauvegarde ----

    void VoletSauvegarde(StackPanel p)
    {
        Ligne(p, "Copie Bureau, Documents, Images, Vidéos, Musique, Téléchargements, OneDrive et favoris, puis relit chaque fichier. Ne copie pas les mots de passe, les e-mails rangés dans AppData ni les programmes.", Discret, 12.5);
        Rubrique(p, "Nom du client");
        Champ(p, client, 36, delegate(string s) { client = s; });
        ChoisirWindows(p, delegate(StackPanel suite, string racine)
        {
            var comptes = Client.Comptes(racine);
            Rubrique(suite, "Comptes");
            var pris = Choix(suite, comptes, true, true, null);
            Rubrique(suite, "Vers quel disque");
            var disques = Client.Destinations(racine, false);
            if (disques.Count == 0) { Ligne(suite, "Branche un disque externe : on ne sauvegarde jamais sur le disque du client ni sur la clé.", Ambre, 13); Actualiser(suite); return; }
            var cible = Choix(suite, disques.Select(Client.Libelle).ToList(), false, false, null);
            Actualiser(suite);
            Button go = null;
            go = Principal("Sauvegarder et vérifier", delegate
            {
                if (pris.Count == 0 || cible.Count == 0) { Ligne(suite, "Choisis au moins un compte et un disque.", Rouge, 13); return; }
                Sauvegarder(go, racine, comptes.Where((c, i) => pris.Contains(i)).ToList(), disques[cible.First()]);
            });
            suite.Children.Add(go);
        });
    }

    void Sauvegarder(Button bouton, string racine, List<string> comptes, DriveInfo disque)
    {
        var dossier = Client.Nouveau(disque.Name, "Sauvegarde", client);
        Lot lot = null;
        var manque = 0L;
        Lancer(0, bouton, delegate(Action<string, double> avance)
        {
            avance("Recherche des fichiers…", 0);
            lot = Client.Preparer(racine, comptes);
            if (Copie.Arret) return;
            var libre = disque.AvailableFreeSpace;
            if (lot.Octets + (64L << 20) > libre) { manque = lot.Octets + (64L << 20) - libre; return; }
            long faits = 0; var chrono = Stopwatch.StartNew();
            Copie.Executer(lot, dossier, delegate(long n)
            {
                faits += n;
                if (chrono.ElapsedMilliseconds < 250) return;
                chrono.Restart();
                avance("Copie et relecture : " + lot.Copies + " / " + lot.Fichiers.Count + " fichiers · " + Client.Go(faits) + " sur " + Client.Go(lot.Octets), (double)faits / Math.Max(1, lot.Octets));
            });
            Rapport(dossier, lot);
        }, delegate
        {
            if (manque > 0) { Terminer(0, false, "Pas assez de place sur " + disque.Name + " : il manque " + Client.Go(manque) + ". Rien n'a été copié.", "alerte"); return; }
            var arrete = Copie.Arret;
            var complet = !arrete && lot.Echecs.Count == 0 && lot.Copies == lot.Fichiers.Count && lot.Fichiers.Count > 0;
            var resume = lot.Copies + " fichier(s) sur " + lot.Fichiers.Count + " copiés et vérifiés (" + Client.Go(lot.Octets) + " à copier) dans " + dossier;
            if (lot.EnLigne.Count > 0) resume += "\n" + lot.EnLigne.Count + " fichier(s) OneDrive sont uniquement en ligne : ils ne sont pas sur ce disque, à récupérer avec le compte du client.";
            if (lot.Echecs.Count > 0) resume += "\n" + lot.Echecs.Count + " élément(s) NON copié(s), détail dans rapport-sauvegarde.txt.";
            if (arrete) resume = "Sauvegarde ANNULÉE, elle est incomplète. " + resume;
            else if (lot.Fichiers.Count == 0) resume = "Aucun fichier trouvé dans les comptes choisis. " + resume;
            travaux.Add("Sauvegarde " + (complet ? "complète" : "INCOMPLÈTE") + " : " + lot.Copies + " fichiers sur " + lot.Fichiers.Count + " vérifiés (comptes : " + string.Join(", ", comptes.ToArray()) + ")" + (lot.EnLigne.Count > 0 ? ", " + lot.EnLigne.Count + " fichiers OneDrive restés en ligne" : "") + ".");
            Terminer(0, complet, resume, complet ? "fait" : "alerte");
        });
    }

    static void Rapport(string dossier, Lot lot)
    {
        var r = new StringBuilder("S.O.S INFO LUDO - sauvegarde du " + DateTime.Now.ToString("dd/MM/yyyy HH:mm") + "\r\n");
        r.AppendLine(lot.Copies + " fichiers sur " + lot.Fichiers.Count + " copiés et relus." + (Copie.Arret ? " ANNULÉE : copie incomplète." : ""));
        if (lot.Echecs.Count > 0) r.AppendLine("\r\nNON COPIÉS :\r\n" + string.Join("\r\n", lot.Echecs.ToArray()));
        if (lot.EnLigne.Count > 0) r.AppendLine("\r\nUNIQUEMENT EN LIGNE (OneDrive) :\r\n" + string.Join("\r\n", lot.EnLigne.ToArray()));
        Win.Creer(dossier);
        File.WriteAllText(dossier + @"\rapport-sauvegarde.txt", r.ToString(), Encoding.UTF8);
    }

    // ---- 2. Journaux ----

    void VoletJournaux(StackPanel p)
    {
        Ligne(p, "Lit le journal Système du disque du client : erreurs disque, arrêts brutaux, écrans bleus. Rien n'est modifié.", Discret, 12.5);
        ChoisirWindows(p, delegate(StackPanel suite, string racine)
        {
            Button go = null;
            go = Principal("Lire les journaux", delegate { LireJournaux(go, racine); });
            suite.Children.Add(go);
        });
    }

    void LireJournaux(Button bouton, string racine)
    {
        List<string> lignes = null; var alertes = new List<string>();
        Lancer(1, bouton, delegate(Action<string, double> avance)
        {
            avance("Lecture du journal…", 0.3);
            lignes = Journaux.Lire(racine + @"Windows\System32\winevt\Logs\System.evtx", alertes);
        }, delegate
        {
            MontrerJournaux(racine, lignes, alertes);
        });
    }

    public void MontrerJournaux(string racine, List<string> lignes, List<string> alertes)
    {
        journaux = lignes; alertesJournaux = alertes;
        travaux.Add("Journal Windows analysé (" + racine + ").");
        Terminer(1, true, "Journal de " + racine + "\n" + string.Join("\n", lignes.ToArray()), "fait");
        if (alertes.Count > 0) Bulle("alerte", string.Join("\n", alertes.ToArray()));
        if (Pret && !Occupe && lignes.Count > 1)
            Demander((alertes.Count > 0 ? "Le disque est en cause : commence par dire de sauvegarder les données. " : "") +
                "Pour chaque ligne du journal, dans l'ordre : deux phrases courtes au plus, la cause probable puis quoi vérifier avec les outils de la clé. Ni introduction ni conclusion. Ne parle que de ce qui est écrit.",
                "Journal :\n" + string.Join("\n", lignes.Skip(1).Where(l => !l.StartsWith("Autres erreurs")).ToArray()));   // le reste est surtout du bruit
    }

    // ---- 3. Pilotes ----

    void VoletPilotes(StackPanel p)
    {
        Ligne(p, "Met de côté les pilotes ajoutés au Windows du client (réseau, son, carte graphique…) avant une réinstallation.", Discret, 12.5);
        ChoisirWindows(p, delegate(StackPanel suite, string racine)
        {
            Rubrique(suite, "Vers quel disque");
            var disques = Client.Destinations(racine, true);
            if (disques.Count == 0) { Ligne(suite, "Aucun disque de destination.", Ambre, 13); Actualiser(suite); return; }
            var cible = Choix(suite, disques.Select(Client.Libelle).ToList(), false, false, null);
            Actualiser(suite);
            Button go = null;
            go = Principal("Exporter les pilotes", delegate
            {
                if (cible.Count == 0) { Ligne(suite, "Choisis un disque.", Rouge, 13); return; }
                ExporterPilotes(go, racine, disques[cible.First()].Name);
            });
            suite.Children.Add(go);
        });
    }

    void ExporterPilotes(Button bouton, string racine, string disque)
    {
        var dossier = Client.Nouveau(disque, "Pilotes", client);
        var code = 0; var dernier = ""; var nombre = 0;
        Lancer(2, bouton, delegate(Action<string, double> avance)
        {
            var brouillon = dossier + @"\tmp";   // la mémoire de WinPE est trop petite pour DISM
            Directory.CreateDirectory(brouillon);
            try
            {
                var i = new ProcessStartInfo(Environment.SystemDirectory + @"\dism.exe",
                    "/Image:" + racine + " /ScratchDir:\"" + brouillon + "\" /Export-Driver /Destination:\"" + dossier + "\"")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage) };
                using (var dism = Process.Start(i))
                {
                    string l;
                    while ((l = dism.StandardOutput.ReadLine()) != null)
                    {
                        if (Copie.Arret) { dism.Kill(); break; }
                        if (l.Trim().Length == 0) continue;
                        dernier = l.Trim();
                        avance(dernier, 0.5);
                    }
                    dism.WaitForExit();
                    code = dism.ExitCode;
                }
            }
            finally
            {
                try { Directory.Delete(brouillon, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            nombre = Directory.GetDirectories(dossier).Count(d => !d.EndsWith(@"\tmp"));
        }, delegate
        {
            if (Copie.Arret) { Terminer(2, false, "Export des pilotes annulé : " + dossier + " est incomplet.", "alerte"); return; }
            if (code != 0) { Terminer(2, false, "DISM a échoué (code " + code + ") : " + dernier, "alerte"); return; }
            travaux.Add("Pilotes exportés : " + nombre + " (" + dossier + ").");
            Terminer(2, true, nombre + " pilote(s) exporté(s) dans " + dossier + (nombre == 0 ? "\nAucun pilote ajouté : ceux de Windows suffisent à ce PC." : "\nAprès réinstallation : pnputil /add-driver \"<dossier>\\*.inf\" /subdirs /install"), "fait");
        });
    }

    // ---- 4. Fiche ----

    void VoletFiche(StackPanel p)
    {
        Ligne(p, "PDF à ton nom avec la configuration du PC, les problèmes trouvés et ce qui a été fait pendant cette session.", Discret, 12.5);
        Rubrique(p, "Nom du client");
        Champ(p, client, 36, delegate(string s) { client = s; });
        Rubrique(p, "Observations et travaux réalisés");
        Champ(p, observations, 120, delegate(string s) { observations = s; });
        Ligne(p, travaux.Count == 0 ? "Aucune étape faite pour l'instant : la fiche contiendra la configuration et tes observations." : "Repris automatiquement :\n· " + string.Join("\n· ", travaux.ToArray()), Discret, 12);
        Button go = null;
        go = Principal("Créer la fiche PDF", delegate { CreerFiche(go); });
        p.Children.Add(go);
    }

    void CreerFiche(Button bouton)
    {
        var faits = new List<string>(); var alertes = new List<string>();
        Lancer(3, bouton, delegate(Action<string, double> avance)
        {
            avance("Relevé du PC…", 0.4);
            Releve.Lire(faits, alertes);
        }, delegate
        {
            var dossier = Path.Combine(Directory.GetParent(Outils.Dossier.TrimEnd('\\')).FullName, "Rapports");
            string chemin;
            try
            {
                Directory.CreateDirectory(dossier);
                chemin = Client.Nouveau(dossier + "\\", "Fiche", client) + ".pdf";
                EcrireFiche(chemin, faits, alertes);
            }
            catch (Exception e) { Terminer(3, false, "Fiche non enregistrée : " + e.Message, "alerte"); return; }
            Terminer(3, true, "Fiche enregistrée : " + chemin, "fait");
            var lecteur = Perso(Client.Cle + @"Outils-portables\", "SumatraPDF");
            if (lecteur != null && File.Exists(lecteur)) Process.Start(lecteur, "\"" + chemin + "\"");
        });
    }

    public void EcrireFiche(string chemin, List<string> faits, List<string> alertes)
    {
        var encre = P("#141B28"); var gris = P("#5A6780"); var bleu = P("#0E6E93");
        var entreprise = Outils.Dossier + @"marque\entreprise.txt";
        var coordonnees = File.Exists(entreprise) ? File.ReadAllLines(entreprise).Where(l => l.Trim().Length > 0).ToArray() : new[] { "S.O.S INFO LUDO" };

        var blocs = new List<FrameworkElement>();
        Action<string, double, Brush, FontFamily, FontWeight, double> bloc = delegate(string t, double taille, Brush couleur, FontFamily police, FontWeight poids, double avant)
        {
            var b = T(t, taille, couleur, police, poids); b.Margin = new Thickness(0, avant, 0, 4);
            blocs.Add(b);
        };
        Action<string, IEnumerable<string>> partie = delegate(string nom, IEnumerable<string> lignes)
        {
            bloc(nom, 12, bleu, titre, FontWeights.SemiBold, 18);
            foreach (var l in lignes) bloc(l, 12.5, encre, corps, FontWeights.Normal, 0);
        };
        bloc("Fiche d'intervention", 22, encre, titre, FontWeights.ExtraBold, 0);
        bloc((client.Trim().Length > 0 ? "Client : " + client.Trim() + "  ·  " : "") + DateTime.Now.ToString("dd/MM/yyyy 'à' HH:mm"), 13, gris, corps, FontWeights.SemiBold, 4);
        partie("Configuration du PC", faits);
        var tous = alertes.Concat(alertesJournaux).ToArray();
        partie("Points d'alerte", tous.Length > 0 ? tous : new[] { "Aucune alerte relevée par les contrôles effectués." });
        if (journaux.Count > 0) partie("Journal Windows", journaux);
        if (travaux.Count > 0) partie("Opérations réalisées avec la clé", travaux);
        if (observations.Trim().Length > 0) partie("Observations du technicien", observations.Replace("\r", "").Split('\n'));

        var pages = new List<byte[]>();
        var rang = 0;
        while (rang < blocs.Count)
        {
            var page = new Grid { Width = 794, Height = 1123, Background = P("#FCFDFE") };
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(118) });
            page.RowDefinitions.Add(new RowDefinition());
            page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(56) });

            var bandeau = new DockPanel { Background = new SolidColorBrush(Nuit) };
            var droite = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 44, 0) };
            foreach (var l in coordonnees.Skip(1)) { var c = T(l, 10.5, P("#C6D2E4"), corps, FontWeights.Normal); c.TextAlignment = TextAlignment.Right; droite.Children.Add(c); }
            DockPanel.SetDock(droite, Dock.Right); bandeau.Children.Add(droite);
            var marque = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(44, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var logo = Outils.Dossier + @"marque\logo.png";
            if (File.Exists(logo))
            {
                var source = new BitmapImage(); source.BeginInit(); source.CacheOption = BitmapCacheOption.OnLoad; source.UriSource = new Uri(logo); source.EndInit();
                var image = new Image { Source = source, Height = 56, Margin = new Thickness(0, 0, 14, 0) };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                marque.Children.Add(image);
            }
            var nom = T(coordonnees[0], 20, Brushes.White, titre, FontWeights.ExtraBold); nom.VerticalAlignment = VerticalAlignment.Center;
            marque.Children.Add(nom); bandeau.Children.Add(marque);
            page.Children.Add(bandeau);

            var texte = new StackPanel { Margin = new Thickness(48, 30, 48, 0), VerticalAlignment = VerticalAlignment.Top };
            Grid.SetRow(texte, 1); page.Children.Add(texte);
            while (rang < blocs.Count)
            {
                texte.Children.Add(blocs[rang]);
                texte.Measure(new Size(794, double.PositiveInfinity));
                if (texte.DesiredSize.Height > 1123 - 118 - 56 && texte.Children.Count > 1) { texte.Children.Remove(blocs[rang]); break; }
                rang++;
            }
            var pied = T("Page " + (pages.Count + 1), 10, gris, corps, FontWeights.Normal);
            pied.Margin = new Thickness(48, 0, 48, 0); pied.HorizontalAlignment = HorizontalAlignment.Right; pied.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRow(pied, 2); page.Children.Add(pied);

            page.Measure(new Size(794, 1123)); page.Arrange(new Rect(0, 0, 794, 1123)); page.UpdateLayout();
            var rendu = new RenderTargetBitmap(1240, 1754, 150, 150, PixelFormats.Pbgra32);
            rendu.Render(page);
            var jpeg = new JpegBitmapEncoder { QualityLevel = 92 };
            jpeg.Frames.Add(BitmapFrame.Create(rendu));
            using (var m = new MemoryStream()) { jpeg.Save(m); pages.Add(m.ToArray()); }
            texte.Children.Clear();
        }
        using (var f = new FileStream(chemin, FileMode.CreateNew)) Pdf.Ecrire(f, pages, 1240, 1754);
    }
}
