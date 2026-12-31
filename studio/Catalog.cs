using System;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using DiscUtils;
using DiscUtils.Udf;
using DiscUtils.Iso9660;

record Edition(int Index, string Name, string Details, long Bytes)
{
    public string Label => $"{Index}   ·   {Name}" + (Details == "" ? "" : "   ·   " + Details);
}
record Catalog(string Inner, Edition[] Items)
{
    public static Catalog Load(string path)
    {
        using var input = File.OpenRead(path);
        if (!path.EndsWith(".iso", StringComparison.OrdinalIgnoreCase)) return new("", Read(input));
        var udf = UdfReader.Detect(input); input.Position = 0;
        using DiscFileSystem fs = udf ? new UdfReader(input) : new CDReader(input, true, true);
        foreach (var folder in new[] { @"sources", "SOURCES", "Sources", "" })
        {
            if (folder != "" && !fs.DirectoryExists(folder)) continue;
            var found = fs.GetFiles(folder).Where(p => new[] { "install.wim", "install.esd", "install.swm" }.Contains(Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)).ToArray();
            if (found.Length == 0) continue;
            if (found.Length > 1) throw new IOException("Plusieurs images trouvées. Choisissez directement le fichier voulu.");
            var inside = found.Single().TrimStart('\\');
            if (inside.Split('\\').Length > 2 || inside.Contains("..") || inside.Contains(':')) throw new IOException("Chemin interne inattendu.");
            using var w = fs.OpenFile(inside, FileMode.Open, FileAccess.Read);
            return new(inside, Read(w));
        }
        throw new IOException("Sélectionnez directement le fichier WIM, ESD ou SWM.");
    }
    static Edition[] Read(Stream w)
    {
        // WIM header: image count at 44, XML resource descriptor at 72.
        byte[] h = new byte[96]; w.ReadExactly(h);
        if (!h.AsSpan(0, 8).SequenceEqual("MSWIM\0\0\0"u8)) throw new IOException("Signature WIM absente.");
        int count = BitConverter.ToInt32(h, 44);
        long len = BitConverter.ToInt64(h, 72) & 0x00ffffffffffffffL, off = BitConverter.ToInt64(h, 80);
        if (count is < 1 or > 2048 || len is < 8 or > 16777216 || off < 96 || off > w.Length - len || BitConverter.ToInt64(h, 88) != len) throw new IOException("Catalogue WIM absent, compressé ou incomplet.");
        w.Position = off; var bytes = new byte[len]; w.ReadExactly(bytes);
        using var reader = XmlReader.Create(new StringReader(Encoding.Unicode.GetString(bytes).Trim('\uFEFF', '\0')), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 16777216 });
        var root = XElement.Load(reader);
        var items = root.Elements("IMAGE").Select(e =>
        {
            int id = (int)e.Attribute("INDEX"); var os = e.Element("WINDOWS");
            string arch = (string)os?.Element("ARCH") switch { "0" => "x86", "9" => "x64", "12" => "ARM64", "5" => "ARM", _ => "" };
            string language = (string)os?.Element("LANGUAGES")?.Element("DEFAULT");
            string build = (string)os?.Element("VERSION")?.Element("BUILD");
            var desc = string.Join("   •   ", new[] { arch, language, build == null ? null : "Build " + build }.Where(s => !string.IsNullOrEmpty(s)));
            var name = new[] { (string)e.Element("DISPLAYNAME"), (string)e.Element("NAME"), "Image " + id }.First(s => !string.IsNullOrWhiteSpace(s));
            return new Edition(id, name.Replace('\n', ' ').Replace('\r', ' '), desc, (long?)e.Element("TOTALBYTES") ?? 0);
        }).OrderBy(i => i.Index).ToArray();
        if (!items.Select(i => i.Index).SequenceEqual(Enumerable.Range(1, count))) throw new IOException("Index WIM incohérents.");
        return items;
    }
}

public partial class Studio
{
    Button editions;
    Catalog catalog;
    Edition selected;
    string catalogError = "";
    bool scanning;
    void ResetEditions()
    {
        scanning = false; catalog = null; selected = null; catalogError = "";
        editions.Visibility = Visibility.Collapsed;
    }
    void ChooseEdition()
    {
        if (catalog == null) { Info("Lecture des éditions", catalogError); return; }
        int i = Menu("Édition de Windows", Path.GetFileName(file) + "  •  " + catalog.Items.Length + " édition(s)\nSélectionnez l’index à déployer.", catalog.Items.Select(e => (e == selected ? "✓   " : "") + e.Label).ToArray());
        if (i >= 0) SelectEdition(catalog.Items[i]);
    }
    void SelectEdition(Edition e)
    {
        selected = e;
        mode = "NT6";
        headline.FontSize = e?.Name.Length > 25 ? 33 : 41;
        Set(headline, e?.Name ?? "Choisir une édition");
        Set(sub, e == null ? $"{catalog.Items.Length} éditions disponibles" : $"Index {e.Index}   •   " + (e.Details == "" ? "Image Windows" : e.Details));
        Label(editions, e == null ? "Éditions (" + catalog.Items.Length + ")" : "Édition " + e.Index + " / " + catalog.Items.Length);
        UpdateState();
    }
}
