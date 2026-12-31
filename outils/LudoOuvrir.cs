// Lance le script d'un outil de la clé : TechBoot et le menu exigent un .exe, LudoLauncher refuse les .cmd.
//   Distribution\ouvrir.cmd présent : exécuté sans fenêtre. Sinon le premier .cmd, console laissée ouverte.
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

static class LudoOuvrir
{
    static void Main()
    {
        var dossier = Path.Combine(Application.StartupPath, "Distribution");
        var script = Path.Combine(dossier, "ouvrir.cmd");
        var cache = File.Exists(script);
        if (!cache)
        {
            var trouves = Directory.Exists(dossier) ? Directory.GetFiles(dossier, "*.cmd") : new string[0];
            if (trouves.Length == 0) { MessageBox.Show("Aucun script à lancer dans " + dossier, "LUDO TechBoot"); return; }
            script = trouves[0];
        }
        Process.Start(new ProcessStartInfo("cmd.exe", (cache ? "/d /s /c" : "/d /s /k") + " \"\"" + script + "\"\"")
        { UseShellExecute = false, CreateNoWindow = cache, WorkingDirectory = dossier });
    }
}
