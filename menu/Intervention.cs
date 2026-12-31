// Les quatre étapes d'une intervention : sauvegarde du client, journaux Windows, pilotes, fiche PDF.
// Règle : le disque du client est seulement lu ; rien n'est jamais écrasé sur la destination (CREATE_NEW).
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32.SafeHandles;

// API Windows directes : les chemins de plus de 260 caractères sont courants chez les clients.
static class Win
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
    public struct Entree
    {
        public uint Attributs;
        public long Creation, Acces, Ecriture;
        public uint TailleHaute, TailleBasse, Etiquette, Reserve;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Nom;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string NomCourt;
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] public static extern IntPtr FindFirstFileW(string motif, out Entree e);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool FindNextFileW(IntPtr h, out Entree e);
    [DllImport("kernel32")] public static extern bool FindClose(IntPtr h);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFileW(string chemin, uint acces, uint partage, IntPtr securite, uint mode, uint drapeaux, IntPtr modele);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateDirectoryW(string chemin, IntPtr securite);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern bool DeleteFileW(string chemin);
    [DllImport("kernel32", SetLastError = true)] public static extern bool SetFileTime(SafeFileHandle h, ref long creation, ref long acces, ref long ecriture);
    [DllImport("kernel32", SetLastError = true)] public static extern bool ReadFile(SafeFileHandle h, IntPtr tampon, int taille, out int lus, IntPtr recouvert);
    [DllImport("kernel32")] public static extern IntPtr VirtualAlloc(IntPtr adresse, UIntPtr taille, uint type, uint protection);
    [DllImport("kernel32")] public static extern bool VirtualFree(IntPtr adresse, UIntPtr taille, uint type);

    [DllImport("kernel32", SetLastError = true)] static extern bool DeviceIoControl(SafeFileHandle h, uint code, IntPtr entree, int tailleEntree, int[] sortie, int tailleSortie, out int lus, IntPtr recouvert);

    // Numéro du disque physique d'un volume « D:\ », ou -1 (disque en mémoire, réseau…). Sans WMI : il ne répond pas sous WinPE.
    public static int Disque(string racine)
    {
        using (var h = CreateFileW(@"\\.\" + racine.Substring(0, 2), 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
        {
            var r = new int[3];   // type, numéro de disque, partition
            int lus;
            return !h.IsInvalid && DeviceIoControl(h, 0x2D1080, IntPtr.Zero, 0, r, 12, out lus, IntPtr.Zero) && r[0] == 7 ? r[1] : -1;
        }
    }

    public static string Long(string chemin) { return chemin.StartsWith(@"\\") ? chemin : @"\\?\" + chemin; }

    public static SafeFileHandle Ouvrir(string chemin, bool ecrire, uint drapeaux)
    {
        var h = CreateFileW(Long(chemin), ecrire ? 0x40000000u : 0x80000000u, ecrire ? 0u : 7u, IntPtr.Zero, ecrire ? 1u : 3u, drapeaux, IntPtr.Zero);
        if (h.IsInvalid) throw new IOException(new Win32Exception(Marshal.GetLastWin32Error()).Message);
        return h;
    }

    public static void Creer(string dossier)
    {
        if (CreateDirectoryW(Long(dossier), IntPtr.Zero)) return;
        var erreur = Marshal.GetLastWin32Error();
        if (erreur == 183) return;   // existe déjà
        var coupe = dossier.LastIndexOf('\\');
        if (erreur != 3 || coupe < 3) throw new IOException(new Win32Exception(erreur).Message);
        Creer(dossier.Substring(0, coupe));
        if (!CreateDirectoryW(Long(dossier), IntPtr.Zero) && Marshal.GetLastWin32Error() != 183)
            throw new IOException(new Win32Exception(Marshal.GetLastWin32Error()).Message);
    }
}

class Element { public string Source, Relatif; public long Taille, Creation, Ecriture; public bool Nuage; }

class Lot
{
    public readonly List<Element> Fichiers = new List<Element>();
    public readonly List<string> Dossiers = new List<string>(), Echecs = new List<string>(), EnLigne = new List<string>();
    public long Octets;
    public int Copies;
}

static class Copie
{
    public static volatile bool Arret;

    // Un dossier ou un fichier ; absent = rien à copier.
    public static void Ajouter(Lot lot, string source, string relatif)
    {
        Win.Entree e;
        var h = Win.FindFirstFileW(Win.Long(source), out e);
        if (h == new IntPtr(-1))
        {
            var erreur = Marshal.GetLastWin32Error();
            if (erreur != 2 && erreur != 3) lot.Echecs.Add(source + " : " + new Win32Exception(erreur).Message);
            return;
        }
        Win.FindClose(h);
        Prendre(lot, source, relatif, e);
    }

    static void Prendre(Lot lot, string source, string relatif, Win.Entree e)
    {
        var point = (e.Attributs & 0x400) != 0;
        if (point && (e.Etiquette & 0x20000000) != 0) return;   // jonction ou lien : jamais suivi (boucles, doublons)
        if ((e.Attributs & 0x10) != 0) { lot.Dossiers.Add(relatif); Parcourir(lot, source, relatif); return; }
        if ((e.Attributs & 0x440000) != 0) { lot.EnLigne.Add(source); return; }   // OneDrive « en ligne seulement » : absent du disque
        var f = new Element
        {
            Source = source, Relatif = relatif, Taille = ((long)e.TailleHaute << 32) | e.TailleBasse, Creation = e.Creation, Ecriture = e.Ecriture,
            Nuage = point && (e.Etiquette & 0xFFFF0FFF) == 0x9000001A
        };
        lot.Fichiers.Add(f);
        lot.Octets += f.Taille;
    }

    static void Parcourir(Lot lot, string dossier, string relatif)
    {
        Win.Entree e;
        var h = Win.FindFirstFileW(Win.Long(dossier) + @"\*", out e);
        if (h == new IntPtr(-1)) { lot.Echecs.Add(dossier + " : " + new Win32Exception(Marshal.GetLastWin32Error()).Message); return; }
        try
        {
            bool encore = true;
            while (encore && !Arret)
            {
                if (e.Nom != "." && e.Nom != "..") Prendre(lot, dossier + "\\" + e.Nom, relatif + "\\" + e.Nom, e);
                encore = Win.FindNextFileW(h, out e);
                if (!encore && Marshal.GetLastWin32Error() != 18) lot.Echecs.Add(dossier + " : liste incomplète (" + new Win32Exception(Marshal.GetLastWin32Error()).Message + ")");
            }
        }
        finally { Win.FindClose(h); }
    }

    // Chaque fichier est copié puis relu sur le disque (sans le cache) et comparé à l'original.
    public static void Executer(Lot lot, string cible, Action<long> avance)
    {
        const int taille = 1 << 20;
        var tampon = new byte[taille];
        var aligne = Win.VirtualAlloc(IntPtr.Zero, (UIntPtr)taille, 0x3000, 4);
        try
        {
            Win.Creer(cible);
            foreach (var d in lot.Dossiers)
                try { Win.Creer(cible + "\\" + d); }
                catch (IOException ex) { lot.Echecs.Add(d + " : " + ex.Message); }
            foreach (var f in lot.Fichiers)
            {
                if (Arret) break;
                var vers = cible + "\\" + f.Relatif;
                var commence = false;
                try
                {
                    byte[] attendu;
                    Win.Creer(vers.Substring(0, vers.LastIndexOf('\\')));
                    using (var de = new FileStream(Win.Ouvrir(f.Source, false, f.Nuage ? 0x00200000u : 0), FileAccess.Read, 4096))
                    using (var sha = new SHA256Cng())
                    {
                        var poignee = Win.Ouvrir(vers, true, 0);
                        commence = true;
                        using (var a = new FileStream(poignee, FileAccess.Write, 4096))
                        {
                            int n;
                            while ((n = de.Read(tampon, 0, taille)) > 0)
                            {
                                if (Arret) throw new OperationCanceledException();
                                sha.TransformBlock(tampon, 0, n, null, 0);
                                a.Write(tampon, 0, n);
                                avance(n);
                            }
                            a.Flush(true);
                            long creation = f.Creation, ecriture = f.Ecriture;
                            Win.SetFileTime(poignee, ref creation, ref ecriture, ref ecriture);
                        }
                        sha.TransformFinalBlock(tampon, 0, 0);
                        attendu = sha.Hash;
                    }
                    if (!attendu.SequenceEqual(Relire(vers, tampon, aligne))) throw new IOException("la copie relue diffère de l'original");
                    lot.Copies++;
                }
                catch (OperationCanceledException) { if (commence) Win.DeleteFileW(Win.Long(vers)); break; }
                catch (Exception ex)
                {
                    if (commence) Win.DeleteFileW(Win.Long(vers));   // jamais de copie douteuse laissée en place
                    lot.Echecs.Add(f.Source + " : " + ex.Message);
                }
            }
        }
        finally { Win.VirtualFree(aligne, UIntPtr.Zero, 0x8000); }
    }

    static byte[] Relire(string chemin, byte[] tampon, IntPtr aligne)
    {
        SafeFileHandle h;
        try { h = Win.Ouvrir(chemin, false, 0x20000000); }        // sans cache : on lit ce qui est vraiment écrit
        catch (IOException) { h = Win.Ouvrir(chemin, false, 0); }
        using (h)
        using (var sha = new SHA256Cng())
        {
            int n;
            do
            {
                if (!Win.ReadFile(h, aligne, tampon.Length, out n, IntPtr.Zero)) throw new IOException("relecture impossible : " + new Win32Exception(Marshal.GetLastWin32Error()).Message);
                Marshal.Copy(aligne, tampon, 0, n);
                sha.TransformBlock(tampon, 0, n, null, 0);
            } while (n == tampon.Length);
            sha.TransformFinalBlock(tampon, 0, 0);
            return sha.Hash;
        }
    }
}

static class Client
{
    public static string Cle { get { return Path.GetPathRoot(Outils.Dossier); } }

    static IEnumerable<DriveInfo> Volumes()
    {
        return DriveInfo.GetDrives().Where(v => (v.DriveType == DriveType.Fixed || v.DriveType == DriveType.Removable) && v.Name != @"X:\" && v.IsReady);
    }

    public static List<string> Windows()
    {
        return Volumes().Where(v => v.Name != Cle && Directory.Exists(v.Name + @"Windows\System32\config")).Select(v => v.Name).ToList();
    }

    public static List<string> Verrouilles()
    {
        return DriveInfo.GetDrives().Where(v => v.DriveType == DriveType.Fixed && v.Name != @"X:\" && !v.IsReady).Select(v => v.Name).ToList();
    }

    public static List<string> Comptes(string racine)
    {
        var dossier = new DirectoryInfo(racine + "Users");
        if (!dossier.Exists) return new List<string>();
        return dossier.GetDirectories().Where(d => (d.Attributes & FileAttributes.ReparsePoint) == 0 && !d.Name.StartsWith("Default", StringComparison.OrdinalIgnoreCase) && d.Name != "All Users")
            .Select(d => d.Name).ToList();
    }

    // Vrais disques seulement (le disque en mémoire du Live s'efface au redémarrage), jamais celui du client ; la clé pour les pilotes.
    public static List<DriveInfo> Destinations(string source, bool cleAutorisee)
    {
        var disque = source == null ? -1 : Win.Disque(source);
        return Volumes().Where(v => v.Name != source && v.VolumeLabel != "VTOYEFI" && v.VolumeLabel != "Ramdisk"
                && (cleAutorisee || (v.Name != Cle && v.VolumeLabel != "LUDOBOOT")))
            .Where(v => { var d = Win.Disque(v.Name); return d >= 0 && d != disque; }).ToList();
    }

    public static string Libelle(DriveInfo v)
    {
        return v.Name + "  " + (v.VolumeLabel.Length > 0 ? v.VolumeLabel + " · " : "") + Go(v.AvailableFreeSpace) + " libres · " + v.DriveFormat;
    }

    public static string Go(long octets)
    {
        return octets >= 1L << 30 ? (octets / 1073741824.0).ToString("0.0") + " Go" : Math.Max(1, octets >> 20) + " Mo";
    }

    public static Lot Preparer(string racine, IEnumerable<string> comptes)
    {
        var lot = new Lot();
        foreach (var compte in comptes)
        {
            var profil = racine + @"Users\" + compte;
            foreach (var d in new[] { "Desktop", "Documents", "Pictures", "Videos", "Music", "Downloads", "Favorites", "Contacts" })
                Copie.Ajouter(lot, profil + "\\" + d, compte + "\\" + d);
            foreach (var d in Sous(profil).Where(x => x.StartsWith("OneDrive", StringComparison.OrdinalIgnoreCase)))
                Copie.Ajouter(lot, profil + "\\" + d, compte + "\\" + d);
            foreach (var n in new[] { new[] { "Chrome", @"Google\Chrome" }, new[] { "Edge", @"Microsoft\Edge" } })
            {
                var donnees = profil + @"\AppData\Local\" + n[1] + @"\User Data";
                foreach (var p in Sous(donnees))
                    Copie.Ajouter(lot, donnees + "\\" + p + @"\Bookmarks", compte + @"\Favoris navigateurs\" + n[0] + " " + p + @"\Bookmarks");
            }
            var firefox = profil + @"\AppData\Roaming\Mozilla\Firefox\Profiles";
            foreach (var p in Sous(firefox))
                Copie.Ajouter(lot, firefox + "\\" + p + @"\places.sqlite", compte + @"\Favoris navigateurs\Firefox " + p + @"\places.sqlite");
        }
        return lot;
    }

    static IEnumerable<string> Sous(string dossier)
    {
        try { return Directory.Exists(dossier) ? new DirectoryInfo(dossier).GetDirectories().Select(d => d.Name).ToList() : new List<string>(); }
        catch (UnauthorizedAccessException) { return new List<string>(); }
        catch (IOException) { return new List<string>(); }
    }

    // « Sauvegarde Dupont 2026-12-31 14h05 », avec (2), (3)… si le dossier existe.
    public static string Nouveau(string racine, string genre, string client)
    {
        var propre = new string(client.Where(c => !Path.GetInvalidFileNameChars().Contains(c)).ToArray()).Trim().TrimEnd('.');
        if (propre.Length > 40) propre = propre.Substring(0, 40).Trim();
        var nom = racine + genre + (propre.Length > 0 ? " " + propre : "") + " " + DateTime.Now.ToString("yyyy-MM-dd HH'h'mm");
        var essai = nom;
        for (var i = 2; Directory.Exists(essai) || File.Exists(essai + ".pdf"); i++) essai = nom + " (" + i + ")";
        return essai;
    }
}

// Lecture du journal Système du Windows en panne. Le sens de chaque événement est écrit ici, pas deviné par le modèle.
static class Journaux
{
    static readonly Dictionary<string, string> Sens = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "disk:7", "!Bloc défectueux sur un disque" }, { "disk:11", "!Erreur du contrôleur disque (disque, câble ou port)" },
        { "disk:51", "!Erreur d'accès au fichier d'échange" }, { "disk:153", "!Lecture ou écriture relancée, le disque répond mal" },
        { "stornvme:129", "!Disque bloqué, réinitialisé par Windows" }, { "storahci:129", "!Disque bloqué, réinitialisé par Windows" },
        { "Ntfs:55", "!Système de fichiers abîmé" }, { "Microsoft-Windows-Ntfs:55", "!Système de fichiers abîmé" },
        { "Microsoft-Windows-Kernel-Power:41", "Arrêt brutal (coupure, blocage ou plantage)" }, { "EventLog:6008", "Arrêt précédent inattendu" },
        { "Microsoft-Windows-WER-SystemErrorReporting:1001", "Écran bleu" }, { "Display:4101", "Pilote graphique planté puis relancé" },
        { "Microsoft-Windows-WHEA-Logger", "Erreur matérielle (processeur, mémoire ou carte)" }, { "volmgr:161", "Écran bleu non enregistré sur le disque" },
        { "Service Control Manager", "~Service Windows en échec" }, { "Microsoft-Windows-WindowsUpdateClient:20", "~Échec d'une mise à jour Windows" }
    };

    static readonly Dictionary<long, string> Codes = new Dictionary<long, string>
    {
        { 0x0A, "pilote ou mémoire" }, { 0x1A, "mémoire" }, { 0x24, "système de fichiers NTFS" }, { 0x3B, "pilote système" }, { 0x50, "mémoire ou pilote" },
        { 0x7A, "lecture du disque impossible" }, { 0x7B, "disque de démarrage inaccessible" }, { 0x7E, "pilote" }, { 0x9F, "pilote bloqué à la mise en veille" },
        { 0xC2, "pilote" }, { 0xD1, "pilote" }, { 0xEF, "processus système arrêté" }, { 0x116, "carte graphique" }, { 0x124, "matériel" }, { 0x133, "pilote trop lent" }, { 0x154, "disque" }
    };

    class Groupe { public string Texte, Source; public int Nombre, Rang; public DateTime Dernier; public readonly List<string> CodesVus = new List<string>(); }

    public static List<string> Lire(string fichier, List<string> alertes)
    {
        var requete = new EventLogQuery(fichier, PathType.FilePath, "*[System[Level=1 or Level=2 or EventID=41 or EventID=51 or EventID=129 or EventID=153 or EventID=4101 or EventID=6008 or EventID=1001]]") { ReverseDirection = true };
        var groupes = new Dictionary<string, Groupe>();
        DateTime? fin = null;
        var total = 0;
        using (var lecteur = new EventLogReader(requete))
        {
            EventRecord ev;
            while (total < 5000 && (ev = lecteur.ReadEvent()) != null)
                using (ev)
                {
                    var quand = ev.TimeCreated ?? DateTime.MinValue;
                    if (fin == null) fin = quand;
                    if (quand < fin.Value.AddDays(-90)) break;   // 90 jours avant le dernier événement : l'horloge du client peut être fausse
                    var source = ev.ProviderName ?? "?";
                    var cle = source + ":" + ev.Id;
                    string sens;
                    var connu = Sens.TryGetValue(cle, out sens) || Sens.TryGetValue(source, out sens);
                    if (!connu && !(ev.Level == 1 || ev.Level == 2)) continue;   // même numéro, autre source : sans intérêt
                    total++;
                    Groupe g;
                    var rang = !connu ? 3 : sens.StartsWith("!") ? 0 : sens.StartsWith("~") ? 2 : 1;   // disque, plantage, gêne, inconnu
                    var groupe = connu ? sens : cle;   // une même panne sous plusieurs numéros = une seule ligne
                    if (!groupes.TryGetValue(groupe, out g))
                    {
                        g = new Groupe
                        {
                            Source = source.Replace("Microsoft-Windows-", "") + " " + ev.Id, Dernier = quand,
                            Texte = connu ? sens.TrimStart('!', '~') : null, Rang = rang
                        };
                        groupes[groupe] = g;
                    }
                    g.Nombre++;
                    var code = CodeArret(ev, cle);
                    if (code != null && !g.CodesVus.Contains(code) && g.CodesVus.Count < 3) g.CodesVus.Add(code);
                }
        }

        var lignes = new List<string>();
        if (total == 0) { lignes.Add("Aucun événement grave dans le journal Système."); return lignes; }
        lignes.Add(total + " événement(s) grave(s) sur les 90 jours précédant le " + fin.Value.ToString("dd/MM/yyyy") + ".");
        foreach (var g in groupes.Values.Where(x => x.Rang < 3).OrderBy(x => x.Rang).ThenByDescending(x => x.Nombre).Take(9))
        {
            var t = g.Texte + " : " + g.Nombre + " fois, dernier le " + g.Dernier.ToString("dd/MM/yyyy") + (g.CodesVus.Count > 0 ? " (" + string.Join(", ", g.CodesVus.ToArray()) + ")" : "") + " [" + g.Source + "]";
            lignes.Add(t);
            if (g.Rang == 0) alertes.Add(t);
        }
        var autres = groupes.Values.Where(x => x.Rang == 3).OrderByDescending(x => x.Nombre).Take(5).Select(x => x.Source + " ×" + x.Nombre).ToArray();
        if (autres.Length > 0) lignes.Add("Autres erreurs : " + string.Join(", ", autres));
        if (alertes.Count > 0) alertes.Add("Sauvegarder les données avant toute réparation.");
        return lignes;
    }

    static string CodeArret(EventRecord ev, string cle)
    {
        var bleu = cle.EndsWith("SystemErrorReporting:1001");
        if (!bleu && !cle.EndsWith("Kernel-Power:41")) return null;
        if (ev.Properties.Count == 0) return null;
        var brut = Convert.ToString(ev.Properties[0].Value, CultureInfo.InvariantCulture);
        long code;
        var lu = brut.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? long.TryParse(brut.Substring(2).Split(' ')[0], NumberStyles.HexNumber, null, out code)
            : long.TryParse(brut, out code);
        if (!lu || code == 0) return null;
        string sens;
        return "code 0x" + code.ToString("X") + (Codes.TryGetValue(code, out sens) ? " : " + sens : "");
    }
}

// PDF minimal : une image JPEG par page A4, sans bibliothèque.
static class Pdf
{
    public static void Ecrire(Stream sortie, IList<byte[]> pages, int largeur, int hauteur)
    {
        var positions = new List<long>();
        Action<string> ecrire = delegate(string s) { var o = Encoding.ASCII.GetBytes(s); sortie.Write(o, 0, o.Length); };
        Action<string> objet = delegate(string corps) { positions.Add(sortie.Position); ecrire(positions.Count + " 0 obj\n" + corps + "\nendobj\n"); };
        ecrire("%PDF-1.4\n");
        objet("<</Type/Catalog/Pages 2 0 R>>");
        objet("<</Type/Pages/Count " + pages.Count + "/Kids[" + string.Join(" ", Enumerable.Range(0, pages.Count).Select(i => (3 + 3 * i) + " 0 R").ToArray()) + "]>>");
        for (var i = 0; i < pages.Count; i++)
        {
            var n = 3 + 3 * i;
            objet("<</Type/Page/Parent 2 0 R/MediaBox[0 0 595 842]/Resources<</XObject<</I " + (n + 1) + " 0 R>>>>/Contents " + (n + 2) + " 0 R>>");
            positions.Add(sortie.Position);
            ecrire(positions.Count + " 0 obj\n<</Type/XObject/Subtype/Image/Width " + largeur + "/Height " + hauteur + "/ColorSpace/DeviceRGB/BitsPerComponent 8/Filter/DCTDecode/Length " + pages[i].Length + ">>\nstream\n");
            sortie.Write(pages[i], 0, pages[i].Length);
            ecrire("\nendstream\nendobj\n");
            const string dessin = "q 595 0 0 842 0 0 cm /I Do Q";
            objet("<</Length " + dessin.Length + ">>\nstream\n" + dessin + "\nendstream");
        }
        var table = sortie.Position;
        ecrire("xref\n0 " + (positions.Count + 1) + "\n0000000000 65535 f \n");
        foreach (var p in positions) ecrire(p.ToString("0000000000") + " 00000 n \n");
        ecrire("trailer\n<</Size " + (positions.Count + 1) + "/Root 1 0 R>>\nstartxref\n" + table + "\n%%EOF\n");
    }
}

// LudoIA.exe /autotest : copie réelle avec chemin long, jonction et non-écrasement ; forme du PDF.
static class Essai
{
    public static bool Copie()
    {
        var racine = Path.GetTempPath() + "ludo-essai-" + Guid.NewGuid().ToString("N");
        var longue = new string('a', 120) + "\\" + new string('b', 120) + "\\" + new string('c', 60);
        var source = racine + @"\source"; var cible = racine + @"\cible";
        Win.Creer(source + "\\" + longue); Win.Creer(source + @"\vide"); Win.Creer(racine + @"\dehors");
        var contenu = new byte[3 * 1048576 + 17]; new Random(1).NextBytes(contenu);
        using (var f = new FileStream(Win.Ouvrir(source + "\\" + longue + @"\été.bin", true, 0), FileAccess.Write)) f.Write(contenu, 0, contenu.Length);
        File.WriteAllText(source + @"\zero.txt", "");
        File.WriteAllText(racine + @"\dehors\secret.txt", "hors sauvegarde");
        using (var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + source + "\\jonction\" \"" + racine + "\\dehors\"") { UseShellExecute = false, CreateNoWindow = true })) p.WaitForExit();

        var lot = new Lot(); global::Copie.Ajouter(lot, source, "s"); global::Copie.Ajouter(lot, racine + @"\absent", "x");
        global::Copie.Executer(lot, cible, delegate { });
        var copie = cible + @"\s\" + longue + @"\été.bin";
        var ok = Win.Disque(Path.GetPathRoot(Environment.SystemDirectory)) >= 0 && lot.Echecs.Count == 0 && lot.Fichiers.Count == 2 && lot.Copies == 2 && !Directory.Exists(cible + @"\s\jonction") && Directory.Exists(cible + @"\s\vide");
        using (var f = new FileStream(Win.Ouvrir(copie, false, 0), FileAccess.Read))
        {
            var relu = new MemoryStream(); f.CopyTo(relu); ok = ok && relu.ToArray().SequenceEqual(contenu);
        }
        var encore = new Lot(); global::Copie.Ajouter(encore, source, "s");
        global::Copie.Executer(encore, cible, delegate { });
        ok = ok && encore.Copies == 0 && encore.Echecs.Count == 2 && Win.Ouvrir(copie, false, 0) != null;   // jamais écrasé ni effacé

        using (var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c rmdir \"" + source + "\\jonction\" && rmdir /s /q \"\\\\?\\" + racine + "\"") { UseShellExecute = false, CreateNoWindow = true })) p.WaitForExit();
        return ok;
    }

    public static bool Pdf()
    {
        using (var m = new MemoryStream())
        {
            global::Pdf.Ecrire(m, new[] { new byte[] { 1, 2, 3 }, new byte[] { 4 } }, 2, 2);
            var t = Encoding.GetEncoding(28591).GetString(m.ToArray());
            var table = int.Parse(t.Substring(t.LastIndexOf("startxref\n") + 10).Split('\n')[0]);
            return t.StartsWith("%PDF-1.4") && t.Substring(table).StartsWith("xref\n0 9\n") && t.Contains("/Count 2");
        }
    }
}
