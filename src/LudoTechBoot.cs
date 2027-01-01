using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Management;
using System.Net.Http;
using System.Net.Http.Json;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;

[assembly: CompilationRelaxations(8)]
[assembly: RuntimeCompatibility(WrapNonExceptionThrows = true)]
[assembly: Debuggable(DebuggableAttribute.DebuggingModes.IgnoreSymbolStoreSequencePoints)]
[assembly: TargetFramework(".NETCoreApp,Version=v10.0", FrameworkDisplayName = ".NET 10.0")]
[assembly: AssemblyCompany("LudoTechBoot")]
[assembly: AssemblyConfiguration("Release")]
[assembly: AssemblyFileVersion("3.3.0.0")]
[assembly: AssemblyInformationalVersion("3.3.0")]
[assembly: AssemblyProduct("LudoTechBoot")]
[assembly: AssemblyTitle("LudoTechBoot")]
[assembly: TargetPlatform("Windows7.0")]
[assembly: SupportedOSPlatform("Windows7.0")]
[assembly: AssemblyVersion("3.3.0.0")]
namespace TechBoot;

public sealed class Engine
{
	private record PackImage(string name, string relative, long bytes, string sha256);

	private record ApprovedPortableFile(string relative, long bytes, string sha256);

	private record Image(string file, long size);

	private record Group(string folder, string title, string detail, string examples, List<Image> files);

	private record Manifest(string file, long bytes, string sha256);

	private record Usb(string letter, string identity, string model, long size, long free, string label, string fs, int disk, bool ready, string reason);

	private record PortableEntry(string name, string executable, bool ready, string category, string description);

	private record Physical(int disk, string identity, string model, long size, string letters, bool ventoy);

	private record AuditItem(string path, string type, string state);

	private record WorkshopTarget(string id, string category, string description, string scope, string mode, string? page, string? kitPath);

	private record WorkshopState(string id, string status, string? sourceSha256);

	private record WorkshopFunctional(string id, string sourceSha256, string winpe10, string winpe11, string test);

	private const string MenuMarker = "# LUDO TechBoot - catalogue gere 2.2";

	private static readonly PackImage[] BootModules = new PackImage[2]
	{
		new PackImage("ventoy_wimboot.img", "ventoy/ventoy_wimboot.img", 2924544L, "05E3AADD3374737546A8545C29405933CFF5325B0E26CC605DA942BF41A93137"),
		new PackImage("ventoy_vhdboot.img", "ventoy/ventoy_vhdboot.img", 2105344L, "6161D63520EB72BD1D5CB99AA9A771CC8B93AD9718DE637B7D2195911DD224EF")
	};

	private static readonly Dictionary<string, string> ExpectedLiveImages = new Dictionary<string, string>
	{
		["WinRE-Windows-10-x64.wim"] = "ISO/02-Windows-PE/Windows-10/WinRE-Windows-10-x64.wim",
		["WinRE-Windows-11-x64.wim"] = "ISO/02-Windows-PE/Windows-11/WinRE-Windows-11-x64.wim",
		["LUDO-Live-10.iso"] = "ISO/02-Windows-Live/LUDO-Live-10.iso",
		["LUDO-Live-11.iso"] = "ISO/02-Windows-Live/LUDO-Live-11.iso",
		["supergrub2-classic-2.06s4-multiarch-CD.iso"] = "ISO/03-Boot/supergrub2-classic-2.06s4-multiarch-CD.iso",
		["gparted-live-1.8.1-6-amd64.iso"] = "ISO/06-Disques/gparted-live-1.8.1-6-amd64.iso",
		["shredos-2025.11_32_x86-64_v0.43.1_20261010.iso"] = "ISO/06-Disques/shredos-2025.11_32_x86-64_v0.43.1_20261010.iso",
		["clonezilla-live-3.3.5-12-amd64.iso"] = "ISO/07-Clonage/clonezilla-live-3.3.5-12-amd64.iso",
		["systemrescue-13.04-amd64.iso"] = "ISO/10-Linux/systemrescue-13.04-amd64.iso",
		["chromeos_16868.39.0_reven_recovery_stable-channel_RevenMPKeys-v11.bin.zip"] = "ISO/11-Windows/ChromeOS-Flex/chromeos_16868.39.0_reven_recovery_stable-channel_RevenMPKeys-v11.bin.zip",
		["lineage-21.0-20260331-UNOFFICIAL-x86_64_tv-signed.iso"] = "ISO/11-Windows/lineage-21.0-20260331-UNOFFICIAL-x86_64_tv-signed.iso",
		["linuxmint-27-cinnamon-64bit.iso"] = "ISO/11-Windows/linuxmint-27-cinnamon-64bit.iso"
	};

	private static readonly PackImage[] LocalPack = LoadLivePack();

	public Window? Window;

	public WebApplication? Server;

	public readonly string Data;

	private string source = "";

	private readonly string baseDir = AppContext.BaseDirectory;

	private readonly object gate = new object();

	private bool running;

	private string status = "Prêt";

	private string error = "";

	private long done;

	private long total;

	private string current = "";

	private static readonly string[] Folders = new string[13]
	{
		"01-Studio", "02-Windows-PE", "03-Boot", "04-RAM", "05-Hardware", "06-Disques", "07-Clonage", "08-Donnees", "09-Antivirus", "10-Linux",
		"11-Windows", "12-Perso", "02-Windows-Live"
	};

	private static readonly string[] Titles = new string[13]
	{
		"Démarrer LUDO TechBoot", "Récupération Windows", "Réparation du démarrage", "Test mémoire (Memtest86+)", "Diagnostic matériel", "Disques et partitions", "Sauvegarde et clonage", "Récupération de données", "Antivirus hors ligne", "Systèmes Linux live",
		"Installation de systèmes", "Mes images ISO", "Windows Live"
	};

	private static readonly Dictionary<string, string> Tools = new Dictionary<string, string>
	{
		["system"] = "msinfo32.exe",
		["events"] = "eventvwr.msc",
		["tasks"] = "Taskmgr.exe",
		["devices"] = "devmgmt.msc",
		["monitor"] = "resmon.exe",
		["directx"] = "dxdiag.exe",
		["reliability"] = "perfmon.exe /rel",
		["volumes"] = "diskmgmt.msc",
		["files"] = "explorer.exe",
		["sound"] = "mmsys.cpl",
		["settings"] = "control.exe",
		["perf"] = "perfmon.exe"
	};

	private static readonly string[] Extensions = new string[7] { ".iso", ".img", ".efi", ".vhd", ".vhdx", ".wim", ".vtoy" };

	private static readonly string[] LiveNames = new string[4] { "LUDO-TechBoot-Live-10-x64.wim", "LUDO-TechBoot-Live-11-x64.iso", "LUDO-TechBoot-Live-11-x64.wim", "LUDO-TechBoot-Live-10-x64.iso" };

	private static readonly (string name, string path, string category, string description, string? dependency)[] BuiltInPortables = new(string, string, string, string, string)[10]
	{
		("7-Zip", "7Zip/7zFM.exe", "Fichiers et archives", "Lire et extraire des archives.", "7Zip/7z.dll"),
		("Explorer++", "ExplorerPP/Explorer++.exe", "Fichiers et archives", "Parcourir les supports et copier des fichiers.", null),
		("Notepad++", "NotepadPP/notepad++.exe", "Fichiers et archives", "Lire et éditer textes, configurations et journaux.", null),
		("CrystalDiskInfo", "CrystalDiskInfo/DiskInfo.exe", "Diagnostic matériel", "Consulter les informations SMART du stockage.", null),
		("WinDirStat", "WinDirStat/WinDirStat.exe", "Disques et stockage", "Visualiser l'occupation du disque.", null),
		("TestDisk", "TestDisk/testdisk_win.exe", "Récupération de données", "Analyser les partitions et rechercher des volumes perdus.", null),
		("PhotoRec", "TestDisk/qphotorec_win.exe", "Récupération de données", "Récupérer des fichiers vers une autre destination.", null),
		("wimlib", "Wimlib/wimlib-imagex.exe", "Sauvegarde et images", "Capturer, vérifier et restaurer des images WIM/ESD en ligne de commande.", "Wimlib/libwim-15.dll"),
		("LUDO Intégrité", "Workshop/LudoWorkshop.exe", "Sauvegarde et images", "Calcul SHA-256, comparaison de fichiers, inventaire de volumes et vérification WIM.", null),
		("Rufus", "Rufus/rufus-4.10p.exe", "Supports de démarrage", "Créer un support USB. Peut effacer la cible.", null)
	};

	private const string PhysicalScript = "$ErrorActionPreference='Stop'\r\n[Console]::OutputEncoding=[System.Text.UTF8Encoding]::new($false)\r\n$a=@()\r\nforeach($d in @(Get-Disk | Where-Object {$_.BusType -eq 'USB' -and -not $_.IsBoot -and -not $_.IsSystem -and -not $_.IsOffline -and -not $_.IsReadOnly -and $_.Size -ge 1GB})){\r\n if([string]::IsNullOrWhiteSpace([string]$d.UniqueId) -and [string]::IsNullOrWhiteSpace([string]$d.SerialNumber)){continue}\r\n $parts=@()\r\n if($d.PartitionStyle -ne 'RAW'){try{$parts=@(Get-Partition -DiskNumber $d.Number -ErrorAction Stop)}catch{continue}}\r\n if(@($parts|Where-Object {$_.IsBoot -or $_.IsSystem}).Count -gt 0){continue}\r\n $id=[string]$d.UniqueId+'|'+[string]$d.SerialNumber+'|'+[string]$d.Size\r\n $letters=@($parts|Where-Object DriveLetter|ForEach-Object {[string]$_.DriveLetter+':'})\r\n $efi=$false\r\n foreach($p in $parts){if($p.PartitionNumber -eq 2 -and $p.Size -ge 30MB -and $p.Size -le 34MB){try{$v=Get-Volume -Partition $p -ErrorAction Stop;if($v.FileSystemLabel -eq 'VTOYEFI' -and $v.FileSystem -in @('FAT','FAT32','FAT16')){$efi=$true}}catch{}}}\r\n $a += [pscustomobject]@{disk=[int]$d.Number;identity=$id;model=[string]$d.FriendlyName;size=[long]$d.Size;letters=($letters -join ', ');ventoy=$efi}\r\n}\r\nConvertTo-Json -InputObject $a -Compress";

	private readonly object usbSelectionGate = new object();

	private string selectedUsb = "";

	private bool hadSelection;

	private static readonly string[] DataFolders = new string[22]
	{
		"Documents", "Documents/Procedures", "Rapports", "Rapports/Diagnostics", "Rapports/Integrite", "Sauvegardes", "Sauvegardes/Fichiers", "Sauvegardes/Images-disque", "Sauvegardes/Anciennes-images-LUDO", "Pilotes",
		"Pilotes/Reseau", "Pilotes/Stockage", "Pilotes/Stockage/NVMe", "Pilotes/Stockage/RAID-VMD", "Pilotes/USB", "Pilotes/Graphique", "Journaux", "Outils-portables", "Outils-portables/Personnels", "System",
		"System/LUDO", "ventoy"
	};

	private static readonly string[] RecoveryFolders = new string[2] { "02-Windows-PE/Windows-10", "02-Windows-PE/Windows-11" };

	public bool Running
	{
		get
		{
			lock (gate)
			{
				return running;
			}
		}
	}

	private static string GrubQuote(string text)
	{
		if (text.Any(char.IsControl))
		{
			throw new IOException("Nom de fichier incompatible avec le menu GRUB.");
		}
		return "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("$", "\\$")
			.Replace("`", "\\`") + "\"";
	}

	// Noms affichés au démarrage : l'atelier lit « Windows 11 Live », pas un nom de fichier.
	private static readonly (string Debut, string Titre)[] NomsDemarrage =
	{
		("LUDO-Live-11", "Windows 11 Live  ·  tous les outils"),
		("lubuntu", "Lubuntu  ·  Téléphones et tablettes"),
		("linuxmint", "Linux Mint  ·  installer Linux"),
		("lineage", "Android TV  ·  l'installer sur un PC"),
		("LUDO-Live-10", "Windows 10 Live  ·  PC plus anciens"),
		("WinRE-Windows-11", "Windows 11  ·  réparation Microsoft"),
		("WinRE-Windows-10", "Windows 10  ·  réparation Microsoft"),
		("supergrub2", "Super GRUB2  ·  relancer un système"),
		("grub-memtest", "Memtest86+  ·  tester la mémoire"),
		("gparted", "GParted  ·  partitions"),
		("shredos", "ShredOS  ·  effacement définitif"),
		("clonezilla", "Clonezilla  ·  cloner un disque"),
		("rescuezilla", "Rescuezilla  ·  sauvegarde et clonage"),
		("systemrescue", "SystemRescue  ·  mot de passe Windows oublié (chntpw)"),
		("Kaspersky", "Kaspersky Rescue Disk  ·  antivirus")
	};

	private static string MenuTitle(string file)
	{
		string name = Path.GetFileName(file);
		return NomsDemarrage.FirstOrDefault(n => name.StartsWith(n.Debut, StringComparison.OrdinalIgnoreCase)).Titre ?? name;
	}

	private static bool IsLudoLive(string file)
	{
		return Path.GetFileName(file).StartsWith("LUDO-", StringComparison.OrdinalIgnoreCase);
	}

	private static string BuildBootMenu(string root, IReadOnlyList<Group> groups)
	{
		StringBuilder b = new StringBuilder();
		Line("# LUDO TechBoot - catalogue gere 2.2");
		Line("unset timeout");
		Line("set default=0");
		// L'assistant IA est le coeur de la clé : première entrée du menu quand il est posé sur la clé (dossier IA).
		if (File.Exists(Path.Combine(root, "IA", "LudoIA.exe")))
		{
			foreach (Image live in groups.SelectMany((Group x) => x.files).Where((Image f) => f.size >= 512 && f.file.EndsWith("/LUDO-Live-11.iso", StringComparison.OrdinalIgnoreCase)).Take(1))
			{
				Line("menuentry \"Assistant IA S.O.S INFO LUDO  ·  diagnostic et dépannage\" --class=vtoyiso {");
				Line(" if vt_ext_select_img_path " + GrubQuote("/" + live.file) + "; then");
				Line("  iso_common_menuentry");
				Line(" else");
				Line("  echo \"Image non disponible dans Ventoy. Verifiez le fichier et les modules requis.\"");
				Line("  sleep 3");
				Line(" fi");
				Line("}");
			}
		}
		// Rubrique « Démarrer » sans image propre : elle propose les Windows Live, qu'on ne répète pas plus bas.
		bool liveEnTete = groups.Any((Group x) => x.folder == "01-Studio" && x.files.Count == 0);
		foreach (int item in Enumerable.Range(0, groups.Count))
		{
			Group g = groups[item];
			bool liveDejaListes = liveEnTete && g.folder == "02-Windows-Live";
			if (liveDejaListes && g.files.Count > 0 && g.files.All((Image f) => IsLudoLive(f.file)))
			{
				continue;
			}
			string value = "outil" + ((item == 12) ? 2 : (item + 1)).ToString("00");
			Line($"submenu {GrubQuote(g.title)} --class={value} {{");
			if (g.folder == "02-Windows-PE")
			{
				string[] array = new string[2] { "Windows-10", "Windows-11" };
				foreach (string version in array)
				{
					Line(" submenu " + GrubQuote(version.Replace('-', ' ') + " - WinRE") + " --class=outil02 {");
					Entries(g.files.Where((Image f) => f.file.StartsWith("ISO/" + g.folder + "/" + version + "/", StringComparison.OrdinalIgnoreCase)));
					Back();
					Line(" }");
				}
				Image[] array2 = g.files.Where((Image f) => !RecoveryFolders.Any((string r) => f.file.StartsWith("ISO/" + r + "/", StringComparison.OrdinalIgnoreCase))).ToArray();
				if (array2.Length != 0)
				{
					Entries(array2);
				}
			}
			else if (g.folder == "01-Studio" && g.files.Count == 0)
			{
				// Rubrique « Démarrer » : sans image propre, elle propose directement les Windows Live.
				Entries(groups.Where((Group x) => x.folder == "02-Windows-Live").SelectMany((Group x) => x.files).Where((Image f) => IsLudoLive(f.file)));
			}
			else
			{
				Entries(g.files.Where((Image f) => !liveDejaListes || !IsLudoLive(f.file)));
			}
			Back();
			Line("}");
		}
		Line("menuentry \"Menu Ventoy complet\" --class=vtoyret VTOY_RET { echo Retour; }");
		return b.ToString();
		void Back()
		{
			Line(" menuentry \"Retour\" --class=vtoyret VTOY_RET { echo Retour; }");
		}
		void Entries(IEnumerable<Image> source)
		{
			Image[] array3 = source.Where((Image f) => f.size >= 512).OrderBy<Image, string>((Image f) => f.file.Replace("LUDO-Live-11", "LUDO-Live-0"), StringComparer.OrdinalIgnoreCase).ToArray();
			if (array3.Length == 0)
			{
				Line(" menuentry \"Aucune image - ajouter depuis LUDO TechBoot\" --class=vtoydir { echo \"Aucune image disponible\"; sleep 1; }");
			}
			else
			{
				Image[] array4 = array3;
				int num2 = 0;
				while (num2 < array4.Length)
				{
					Image image = array4[num2];
					string text = Path.GetExtension(image.file).ToLowerInvariant();
					string text2;
					if (text != null)
					{
						int length = text.Length;
						if (length != 4)
						{
							if (length == 5)
							{
								char c = text[2];
								if (c != 'h')
								{
									if (c == 't' && text == ".vtoy")
									{
										text2 = "vtoy";
										goto IL_01a5;
									}
								}
								else if (text == ".vhdx")
								{
									goto IL_018c;
								}
							}
						}
						else
						{
							switch (text[2])
							{
							case 's':
								break;
							case 'i':
								goto IL_0105;
							case 'm':
								goto IL_0118;
							case 'f':
								goto IL_0128;
							case 'h':
								goto IL_0138;
							default:
								goto IL_019e;
							}
							if (text == ".iso")
							{
								text2 = "iso";
								goto IL_01a5;
							}
						}
					}
					goto IL_019e;
					IL_0118:
					if (!(text == ".img"))
					{
						goto IL_019e;
					}
					text2 = "img";
					goto IL_01a5;
					IL_018c:
					text2 = "vhd";
					goto IL_01a5;
					IL_0138:
					if (text == ".vhd")
					{
						goto IL_018c;
					}
					goto IL_019e;
					IL_0128:
					if (!(text == ".efi"))
					{
						goto IL_019e;
					}
					text2 = "efi";
					goto IL_01a5;
					IL_01a5:
					string text3 = text2;
					if (!(text3 == ""))
					{
						string value2 = ((text3 == "vtoy") ? "vtoyvhd" : ("vtoy" + text3));
						string text4 = GrubQuote("/" + image.file);
						string value3 = GrubQuote(MenuTitle(image.file));
						Line($" menuentry {value3} --class={value2} {{");
						if (text3 == "efi")
						{
							Line("  if [ \"$grub_platform\" != \"efi\" ]; then echo \"Cette image necessite UEFI\"; sleep 3; return; fi");
						}
						Line("  if vt_ext_select_img_path " + text4 + "; then");
						Line("   " + text3 + "_common_menuentry");
						Line("  else");
						Line("   echo \"Image non disponible dans Ventoy. Verifiez le fichier et les modules requis.\"");
						Line("   sleep 3");
						Line("  fi");
						Line(" }");
					}
					num2++;
					continue;
					IL_019e:
					text2 = "";
					goto IL_01a5;
					IL_0105:
					if (!(text == ".wim"))
					{
						goto IL_019e;
					}
					text2 = "wim";
					goto IL_01a5;
				}
			}
		}
		void Line(string s)
		{
			b.Append(s).Append('\n');
		}
	}

	private static void InstallBootMenu(string root, Action validate)
	{
		validate();
		string text = Safe(root, "ventoy/ventoy_grub.cfg");
		string text2 = (File.Exists(text) ? File.ReadAllText(text) : null);
		if (text2 != null && !text2.StartsWith("# LUDO TechBoot - catalogue gere 2.2", StringComparison.Ordinal))
		{
			throw new IOException("Un menu F6 personnalisé existe déjà. Il a été conservé; renommez-le avant d'appliquer le menu LUDO TechBoot.");
		}
		string text3 = BuildBootMenu(root, CatalogAt(root));
		if (text3 == text2)
		{
			return;
		}
		string text4 = text + "." + Guid.NewGuid().ToString("N") + ".part";
		try
		{
			File.WriteAllText(text4, text3, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			validate();
			if (text2 != null)
			{
				if (File.ReadAllText(text) != text2)
				{
					throw new IOException("Le menu a changé pendant la préparation.");
				}
				File.Move(text4, text, overwrite: true);
			}
			else
			{
				File.Move(text4, text, overwrite: false);
			}
		}
		finally
		{
			if (File.Exists(text4))
			{
				File.Delete(text4);
			}
		}
	}

	private static bool BootMenuSynced(string root, List<Group> groups)
	{
		try
		{
			return JsonNode.Parse(File.ReadAllText(Safe(root, "ventoy/ventoy.json")))?["control"] is JsonArray jsonArray && jsonArray.Any((JsonNode n) => n?["VTOY_DEFAULT_IMAGE"]?.GetValue<string>() == "F6>0") && File.ReadAllText(Safe(root, "ventoy/ventoy_grub.cfg")) == BuildBootMenu(root, groups);
		}
		catch
		{
			return false;
		}
	}

	private static void BootMenuSelfTest(string root)
	{
		List<Group> list = CatalogAt(root);
		string menu = BuildBootMenu(root, list);
		if (list.Count != 13 || Titles.Any((string t) => !menu.Contains("submenu " + GrubQuote(t), StringComparison.Ordinal)))
		{
			throw new Exception("Missing fixed category");
		}
		if (!menu.Contains("Aucune image") || !menu.Contains("Windows 10 - WinRE") || !menu.Contains("Windows 11 - WinRE") || !menu.Contains("iso_common_menuentry") || !menu.Contains("/ISO/01-Studio/qa-image.iso") || !BootMenuSynced(root, list))
		{
			throw new Exception("Fixed boot menu incomplete");
		}
		if (GrubQuote("a$test.iso") != "\"a\\$test.iso\"")
		{
			throw new Exception("Unsafe GRUB quoting");
		}
	}

	private static PackImage[] LoadLivePack()
	{
		try
		{
			string path = Path.Combine(AppContext.BaseDirectory, "LivePack-3.0.json");
			if (!File.Exists(path))
			{
				return BootModules;
			}
			PackImage[] array = JsonSerializer.Deserialize<PackImage[]>(File.ReadAllText(path));
			if (array == null || array.Length != ExpectedLiveImages.Count || array.Select((PackImage x) => x.name).Distinct<string>(StringComparer.Ordinal).Count() != array.Length || array.Any((PackImage x) => !ExpectedLiveImages.TryGetValue(x.name, out string value) || value != x.relative || x.bytes < 512 || !Regex.IsMatch(x.sha256, "^[A-Fa-f0-9]{64}$")))
			{
				return BootModules;
			}
			return BootModules.Concat(array).ToArray();
		}
		catch
		{
			return BootModules;
		}
	}

	private static string ModuleState(string root, PackImage asset)
	{
		try
		{
			string text = Safe(root, asset.relative);
			if (!File.Exists(text))
			{
				return "missing";
			}
			return (new FileInfo(text).Length == asset.bytes && Hash(text).Equals(asset.sha256, StringComparison.OrdinalIgnoreCase)) ? "verified" : "different";
		}
		catch
		{
			return "unreadable";
		}
	}

	private static string ModuleState(string root, string name)
	{
		return ModuleState(root, LocalPack.Single((PackImage a) => a.name == name));
	}

	private static List<PackImage> PlanPack(string sourceFolder, string root, IEnumerable<PackImage> assets, Action validate)
	{
		List<PackImage> list = new List<PackImage>();
		foreach (PackImage asset in assets)
		{
			validate();
			string text = Safe(sourceFolder, asset.name);
			if (!File.Exists(text))
			{
				throw new IOException("Image source absente : " + asset.name);
			}
			if (new FileInfo(text).Length != asset.bytes || !Hash(text).Equals(asset.sha256, StringComparison.OrdinalIgnoreCase))
			{
				throw new IOException("Image locale modifiée ou incomplète : " + asset.name);
			}
			string text2 = Safe(root, asset.relative);
			if (Directory.Exists(text2))
			{
				throw new IOException("Dossier en conflit : " + asset.relative);
			}
			if (File.Exists(text2))
			{
				if (new FileInfo(text2).Length != asset.bytes || !Hash(text2).Equals(asset.sha256, StringComparison.OrdinalIgnoreCase))
				{
					throw new IOException("Image différente déjà présente : " + asset.relative + ". Aucun écrasement.");
				}
			}
			else
			{
				list.Add(asset);
			}
		}
		return list;
	}

	private string PackFolder()
	{
		if (LocalPack.Length != BootModules.Length + ExpectedLiveImages.Count)
		{
			throw new IOException("Pack Windows Live 3.0 incomplet ou non validé. Préparation suspendue avant tout formatage.");
		}
		string path = Path.Combine(Data, "live-pack.txt");
		string text = (File.Exists(path) ? File.ReadAllText(path).Trim() : "");
		string text2 = (File.Exists(Path.Combine(baseDir, "source-hint.txt")) ? File.ReadAllText(Path.Combine(baseDir, "source-hint.txt")).Trim() : "");
		string[] obj = new string[5]
		{
			text,
			Path.Combine(baseDir, "LivePack"),
			null,
			null,
			null
		};
		obj[2] = Path.Combine(source, "..", "LUDO_TechBoot_Live", "V3", "Pack-Bureau-Candidat");
		obj[3] = Path.Combine(text2, "..", "LUDO_TechBoot_Live", "V3", "Pack-Bureau-Candidat");
		obj[4] = "C:\\Users\\Utilisateur\\Documents\\Codex\\2026-12-26\\new-chat-3\\LUDO_TechBoot_Live\\V3\\Pack-Bureau-Candidat";
		string text3 = obj.FirstOrDefault(Complete);
		if (text3 == null)
		{
			text3 = Window.Dispatcher.Invoke(delegate
			{
				OpenFolderDialog openFolderDialog = new OpenFolderDialog
				{
					Title = "Localiser le pack Windows Live LUDO TechBoot (3.0)"
				};
				return (openFolderDialog.ShowDialog(Window) != true) ? "" : openFolderDialog.FolderName;
			});
			if (!Complete(text3))
			{
				throw new IOException("Pack Windows Live incomplet ou absent. Aucun formatage effectué.");
			}
		}
		return Path.GetFullPath(text3);
		static bool Complete(string f)
		{
			if (!string.IsNullOrWhiteSpace(f) && Directory.Exists(f))
			{
				return LocalPack.All((PackImage a) => File.Exists(Safe(f, a.name)) && new FileInfo(Safe(f, a.name)).Length == a.bytes);
			}
			return false;
		}
	}

	private static void ValidatePackLocation(string folder, Physical device)
	{
		string fullPath = Path.GetFullPath(folder);
		string root = Path.GetPathRoot(fullPath);
		if (root.StartsWith("\\\\") || device.letters.Split(',').Any((string l) => string.Equals(l.Trim(), root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)))
		{
			throw new IOException("Le pack doit rester sur le PC, pas sur la clé à préparer.");
		}
		if (new DriveInfo(root).DriveType != DriveType.Fixed)
		{
			throw new IOException("Le pack doit être sur un disque fixe du PC.");
		}
		string text = fullPath;
		while (!string.Equals(text, root, StringComparison.OrdinalIgnoreCase))
		{
			if ((File.GetAttributes(text) & FileAttributes.ReparsePoint) != FileAttributes.None)
			{
				throw new IOException("Lien de dossier interdit pour le pack Windows Live.");
			}
			text = Path.GetDirectoryName(text);
		}
	}

	private static void ValidatePackSource(string folder, IEnumerable<PackImage> assets, Action validate)
	{
		foreach (PackImage asset in assets)
		{
			validate();
			string text = Safe(folder, asset.name);
			if (!File.Exists(text) || new FileInfo(text).Length != asset.bytes || !Hash(text).Equals(asset.sha256, StringComparison.OrdinalIgnoreCase))
			{
				throw new IOException("Image locale absente ou altérée : " + asset.name + ". Aucun formatage effectué.");
			}
		}
	}

	private static int ArchiveSupersededLive(string root, Action validate)
	{
		PackImage[] obj = new PackImage[6]
		{
			new PackImage("LUDO-TechBoot-Live-10-Bureau-Candidat-x64.iso", "ISO/02-Windows-Live/LUDO-TechBoot-Live-10-Bureau-Candidat-x64.iso", 523440128L, "4B3888BDEB24BAAA614C8F81209B2F07FCD8423C02167682B156AD133F9CEA05"),
			new PackImage("LUDO-TechBoot-Live-11-Bureau-Candidat-x64.iso", "ISO/02-Windows-Live/LUDO-TechBoot-Live-11-Bureau-Candidat-x64.iso", 691578880L, "FBE7B395DFA3145D723778B175D5C80916B77205522A6E680FF8FC7EF23972E5"),
			new PackImage("LUDO-TechBoot-Live-10-3.0-x64.iso", "ISO/02-Windows-Live/LUDO-TechBoot-Live-10-3.0-x64.iso", 521623552L, "0300DDB9E7B4D881ECC88206BB8260D8D3A332E0B5AC8AC6CB53217706B976DF"),
			new PackImage("LUDO-TechBoot-Live-11-3.0-RC5-x64.iso", "ISO/02-Windows-Live/LUDO-TechBoot-Live-11-3.0-RC5-x64.iso", 689498112L, "E46F903613FAEC41CCA42AA5026BA3B834EC5EC3CAC2E0CF2D10452043C69A55"),
			new PackImage("LUDO-TechBoot-Live-10-2.0-x64.wim", "ISO/02-Windows-Live/LUDO-TechBoot-Live-10-2.0-x64.wim", 1235491513L, "0ED217572A9F24C3AB46E7BFA5092D8AFA4721B237FB5D45EE7A1ED885EBAAA5"),
			new PackImage("LUDO-TechBoot-Live-11-2.0-x64.iso", "ISO/02-Windows-Live/LUDO-TechBoot-Live-11-2.0-x64.iso", 681138176L, "7FBC384C782FFC17F945780D876901973C3384C903B85A4CD0A8675C6FAD89BC")
		};
		string path = Safe(root, "ventoy/ventoy.json");
		string text = (File.Exists(path) ? File.ReadAllText(path) : "");
		int num = 0;
		PackImage[] array = obj;
		foreach (PackImage packImage in array)
		{
			validate();
			if (!text.Contains(packImage.relative, StringComparison.OrdinalIgnoreCase) && !(ModuleState(root, packImage) != "verified"))
			{
				string text2 = Safe(root, "Sauvegardes/Anciennes-images-LUDO/" + packImage.name);
				if (!File.Exists(text2) && !Directory.Exists(text2))
				{
					Directory.CreateDirectory(Path.GetDirectoryName(text2));
					validate();
					File.Move(Safe(root, packImage.relative), text2);
					num++;
				}
			}
		}
		return num;
	}

	private void LocalImagePackSelfTest()
	{
		if (LocalPack.Length != BootModules.Length + ExpectedLiveImages.Count || LocalPack.Count((PackImage p) => p.name == "LUDO-Live-11.iso") != 1)
		{
			throw new Exception("Live pack manifest mismatch");
		}
		string path = Path.Combine(Data, "local-pack-test-" + Guid.NewGuid().ToString("N"));
		string text = Path.Combine(path, "source");
		string text2 = Path.Combine(path, "usb");
		Directory.CreateDirectory(text);
		Directory.CreateDirectory(text2);
		string text3 = Path.Combine(text, "fixture.wim");
		File.WriteAllBytes(text3, new byte[1024]);
		PackImage packImage = new PackImage("fixture.wim", "ISO/02-Windows-Live/fixture.wim", 1024L, Hash(text3));
		if (ModuleState(text2, packImage) != "missing")
		{
			throw new Exception("Missing state wrong");
		}
		ValidatePackSource(text, new PackImage[1] { packImage }, delegate
		{
		});
		try
		{
			ValidatePackSource(text, new PackImage[1] { packImage with
			{
				sha256 = new string('0', 64)
			} }, delegate
			{
			});
			throw new Exception("Preflight accepted wrong SHA");
		}
		catch (IOException)
		{
		}
		if (PlanPack(text, text2, new PackImage[1] { packImage }, delegate
		{
		}).Count != 1)
		{
			throw new Exception("Pack plan missing");
		}
		CopyVerifiedFile(text3, text2, packImage.relative, delegate
		{
		}, delegate
		{
		}, packImage.sha256);
		if (ModuleState(text2, packImage) != "verified")
		{
			throw new Exception("Verified state wrong");
		}
		if (PlanPack(text, text2, new PackImage[1] { packImage }, delegate
		{
		}).Count != 0)
		{
			throw new Exception("Pack duplicate not skipped");
		}
		File.WriteAllBytes(Safe(text2, packImage.relative), new byte[128]);
		if (ModuleState(text2, packImage) != "different")
		{
			throw new Exception("Different state wrong");
		}
		try
		{
			PlanPack(text, text2, new PackImage[1] { packImage }, delegate
			{
			});
			throw new Exception("Pack overwrite allowed");
		}
		catch (IOException)
		{
		}
		try
		{
			CopyVerifiedFile(text3, text2, "ISO/02-Windows-Live/bad.wim", delegate
			{
			}, delegate
			{
			}, new string('0', 64));
			throw new Exception("Bad hash accepted");
		}
		catch (IOException)
		{
		}
		if (File.Exists(Safe(text2, "ISO/02-Windows-Live/bad.wim")))
		{
			throw new Exception("Bad image published");
		}
	}

	private static List<(string src, string rel, string hash, long size)> ReadApprovedPortables(string livePackFolder, Action validate)
	{
		string text = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(livePackFolder)), "Portables-Atelier");
		string text2 = Path.Combine(text, "APPROUVES.json");
		List<(string, string, string, long)> list = new List<(string, string, string, long)>();
		if (!File.Exists(text2))
		{
			return list;
		}
		if ((File.GetAttributes(text) & FileAttributes.ReparsePoint) != FileAttributes.None || (File.GetAttributes(text2) & FileAttributes.ReparsePoint) != FileAttributes.None)
		{
			throw new IOException("Catalogue portable lié : refusé.");
		}
		if (new FileInfo(text2).Length > 20971520)
		{
			throw new IOException("Catalogue portable trop volumineux.");
		}
		ApprovedPortableFile[] array = JsonSerializer.Deserialize<ApprovedPortableFile[]>(File.ReadAllText(text2)) ?? throw new IOException("Catalogue portable illisible.");
		if (array.Length > 100000 || array.Select((ApprovedPortableFile f) => f.relative).Distinct<string>(StringComparer.OrdinalIgnoreCase).Count() != array.Length)
		{
			throw new IOException("Catalogue portable invalide.");
		}
		ApprovedPortableFile[] array2 = array;
		foreach (ApprovedPortableFile approvedPortableFile in array2)
		{
			validate();
			if (!approvedPortableFile.relative.StartsWith("Outils-portables/Personnels/", StringComparison.Ordinal) || approvedPortableFile.bytes < 0 || approvedPortableFile.bytes > 2147483648u || !Regex.IsMatch(approvedPortableFile.sha256 ?? "", "^[A-Fa-f0-9]{64}$"))
			{
				throw new IOException("Entrée portable invalide.");
			}
			string text3 = Safe(text, approvedPortableFile.relative);
			if (!File.Exists(text3) || new FileInfo(text3).Length != approvedPortableFile.bytes || !Hash(text3).Equals(approvedPortableFile.sha256, StringComparison.OrdinalIgnoreCase))
			{
				throw new IOException("Portable approuvé modifié ou absent : " + approvedPortableFile.relative);
			}
			list.Add((text3, approvedPortableFile.relative, approvedPortableFile.sha256.ToUpperInvariant(), approvedPortableFile.bytes));
		}
		if (list.Sum<(string, string, string, long)>(((string src, string rel, string hash, long size) f) => f.size) > 21474836480L)
		{
			throw new IOException("Lot portable trop volumineux.");
		}
		return list;
	}

	private void ApprovedPortablesSelfTest()
	{
		string path = Path.Combine(Data, "approved-test-" + Guid.NewGuid().ToString("N"));
		string text = Path.Combine(path, "Pack-RC5");
		string text2 = Path.Combine(path, "Portables-Atelier");
		Directory.CreateDirectory(text);
		if (ReadApprovedPortables(text, delegate
		{
		}).Count != 0)
		{
			throw new Exception("Absent pack not empty");
		}
		string relative = "Outils-portables/Personnels/Fixture/tool.exe";
		string text3 = Safe(text2, relative);
		Directory.CreateDirectory(Path.GetDirectoryName(text3));
		File.WriteAllText(text3, "fixture");
		File.WriteAllText(Path.Combine(text2, "APPROUVES.json"), JsonSerializer.Serialize(new ApprovedPortableFile[1]
		{
			new ApprovedPortableFile(relative, new FileInfo(text3).Length, Hash(text3))
		}));
		if (ReadApprovedPortables(text, delegate
		{
		}).Count != 1)
		{
			throw new Exception("Approved pack count wrong");
		}
		File.WriteAllText(text3, "altered");
		try
		{
			ReadApprovedPortables(text, delegate
			{
			});
			throw new Exception("Altered portable accepted");
		}
		catch (IOException)
		{
		}
	}

	private static string WritePreparationReport(string root, Action validate, int disk, bool formatted, string outcome, int copiedAndVerified, string? error)
	{
		validate();
		Directory.CreateDirectory(Safe(root, "Rapports"));
		string text = "Rapports/Preparation-LUDO-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N") + ".json";
		string path = Safe(root, text);
		var value = new
		{
			date = DateTimeOffset.Now,
			disque = disk,
			operation = (formatted ? "creation_avec_formatage" : "mise_a_jour_sans_formatage"),
			resultat = outcome,
			fichiers_copies_et_verifies_sha256 = copiedAndVerified,
			erreur = error,
			demarrage_physique = "non teste",
			secure_boot = "non teste"
		};
		validate();
		using FileStream fileStream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
		JsonSerializer.Serialize(fileStream, value, new JsonSerializerOptions
		{
			WriteIndented = true
		});
		fileStream.Flush(flushToDisk: true);
		return text;
	}

	private void PreparationReportSelfTest()
	{
		string text = Path.Combine(Data, "report-fixture-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(text);
		try
		{
			string text2 = WritePreparationReport(text, delegate
			{
			}, 7, formatted: false, "echec", 2, "erreur de test");
			string text3 = WritePreparationReport(text, delegate
			{
			}, 7, formatted: false, "termine", 3, null);
			if (text2 == text3)
			{
				throw new Exception("Report overwritten");
			}
			using JsonDocument jsonDocument = JsonDocument.Parse(File.ReadAllText(Safe(text, text2)));
			JsonElement rootElement = jsonDocument.RootElement;
			if (rootElement.GetProperty("resultat").GetString() != "echec" || rootElement.GetProperty("fichiers_copies_et_verifies_sha256").GetInt32() != 2 || rootElement.GetProperty("secure_boot").GetString() != "non teste")
			{
				throw new Exception("Invalid preparation report");
			}
			try
			{
				WritePreparationReport(text, delegate
				{
					throw new IOException("volume changed");
				}, 7, formatted: false, "echec", 0, null);
				throw new Exception("Unvalidated report accepted");
			}
			catch (IOException)
			{
			}
			if (Directory.GetFiles(Safe(text, "Rapports")).Length != 2)
			{
				throw new Exception("Unexpected report written");
			}
		}
		finally
		{
			Directory.Delete(text, recursive: true);
		}
	}

	public Engine(bool qa)
	{
		Data = (qa ? Path.Combine(baseDir, "test-data") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LUDO TechBoot"));
		Directory.CreateDirectory(Data);
		string path = Path.Combine(Data, "source.txt");
		if (File.Exists(path))
		{
			source = File.ReadAllText(path).Trim();
		}
		string[] array = new string[4]
		{
			source,
			Path.Combine(baseDir, "LUDO_TechBoot_USB"),
			Path.Combine(baseDir, "..", "LUDO_TechBoot_USB"),
			File.Exists(Path.Combine(baseDir, "source-hint.txt")) ? File.ReadAllText(Path.Combine(baseDir, "source-hint.txt")).Trim() : ""
		};
		foreach (string text in array)
		{
			if (Directory.Exists(Path.Combine(text, "ISO")))
			{
				source = Path.GetFullPath(text);
				break;
			}
		}
		if (!Directory.Exists(Path.Combine(source, "ISO")))
		{
			source = Path.Combine(Data, "Media");
			Directory.CreateDirectory(Path.Combine(source, "ISO"));
		}
	}

	private static string Safe(string root, string relative)
	{
		relative = relative.Replace('/', Path.DirectorySeparatorChar);
		if (Path.IsPathRooted(relative) || relative.Split(Path.DirectorySeparatorChar).Any((string x) => string.IsNullOrEmpty(x) || x == "." || x == ".." || x.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || x.EndsWith('.') || x.EndsWith(' ')))
		{
			throw new IOException("Chemin refusé.");
		}
		string fullPath = Path.GetFullPath(Path.Combine(root, relative));
		string value = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
		if (!fullPath.StartsWith(value, StringComparison.OrdinalIgnoreCase))
		{
			throw new IOException("Chemin refusé.");
		}
		string path = fullPath;
		while (!string.Equals(Path.TrimEndingDirectorySeparator(path), Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)), StringComparison.OrdinalIgnoreCase))
		{
			if ((File.Exists(path) || Directory.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != FileAttributes.None)
			{
				throw new IOException("Lien refusé.");
			}
			path = Path.GetDirectoryName(path);
		}
		return fullPath;
	}

	private List<Group> Catalog()
	{
		return CatalogAt(null);
	}

	private static string Hash(string path)
	{
		using FileStream fileStream = File.OpenRead(path);
		return Convert.ToHexString(SHA256.HashData(fileStream));
	}

	private List<Manifest> ManifestList()
	{
		return JsonSerializer.Deserialize<List<Manifest>>(File.ReadAllText(Path.Combine(baseDir, "INVENTAIRE-IMAGES.json")), new JsonSerializerOptions
		{
			PropertyNameCaseInsensitive = true
		}) ?? new List<Manifest>();
	}

	private static string Str(JsonElement d, string k)
	{
		if (!d.TryGetProperty(k, out var value) || value.ValueKind != JsonValueKind.String)
		{
			return "";
		}
		return value.GetString() ?? "";
	}

	public async Task<string> Start()
	{
		WebApplicationBuilder webApplicationBuilder = WebApplication.CreateSlimBuilder();
		webApplicationBuilder.Logging.ClearProviders();
		webApplicationBuilder.WebHost.UseUrls("http://127.0.0.1:0");
		webApplicationBuilder.WebHost.ConfigureKestrel(delegate(KestrelServerOptions o)
		{
			o.Limits.MaxRequestBodySize = 68719476736L;
		});
		WebApplication s = (Server = webApplicationBuilder.Build());
		string text = Guid.NewGuid().ToString("N");
		string prefix = "/" + text + "/";
		s.Run(async delegate(HttpContext c)
		{
			string text2 = c.Request.Path.Value ?? "";
			if (!text2.StartsWith(prefix, StringComparison.Ordinal) || c.Request.Host.Host != "127.0.0.1")
			{
				c.Response.StatusCode = 404;
			}
			else
			{
				string key = text2.Substring(prefix.Length);
				c.Response.Headers.CacheControl = "no-store";
				c.Response.Headers["X-Content-Type-Options"] = "nosniff";
				c.Response.Headers["Content-Security-Policy"] = "default-src 'self'; connect-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'; base-uri 'none'; object-src 'none'";
				if (c.Request.Method == "GET")
				{
					if (key == "")
					{
						key = "index.html";
					}
					string text3;
					switch (key)
					{
					case "index.html":
						text3 = "text/html; charset=utf-8";
						break;
					case "style.css":
						text3 = "text/css";
						break;
					case "app.js":
					case "usb.js":
					case "qr.js":
						text3 = "text/javascript; charset=utf-8";
						break;
					case "objets.png":
					case "phare.png":
					case "boot-v2.png":
					case "boot-icons.png":
						text3 = "image/png";
						break;
					default:
						text3 = "";
						break;
					}
					string text4 = text3;
					if (text4 == "")
					{
						c.Response.StatusCode = 404;
					}
					else
					{
						c.Response.ContentType = text4;
						await c.Response.SendFileAsync(Path.Combine(baseDir, "Web", key));
					}
				}
				else if (c.Request.Method != "POST" || c.Request.Headers["X-Rescue"] != "local" || c.Request.Headers.Origin != "http://" + c.Request.Host)
				{
					c.Response.StatusCode = 403;
				}
				else
				{
					try
					{
						if (key == "import")
						{
							throw new IOException("Use direct USB import.");
						}
						long? contentLength = c.Request.ContentLength;
						if ((!contentLength.HasValue || contentLength.GetValueOrDefault() > 16000) ? true : false)
						{
							throw new IOException("Requête invalide.");
						}
						object value;
						using (JsonDocument doc = await JsonDocument.ParseAsync(c.Request.Body))
						{
							value = await Call(key, doc.RootElement);
						}
						await c.Response.WriteAsJsonAsync(new { value });
					}
					catch (Exception ex)
					{
						c.Response.StatusCode = 400;
						await c.Response.WriteAsJsonAsync(new
						{
							error = ex.Message
						});
					}
				}
			}
		});
		await s.StartAsync();
		return s.Urls.Single() + prefix;
	}

	private async Task<object?> Call(string key, JsonElement d)
	{
		switch (key)
		{
		case "ping":
			return true;
		case "info":
			return new
			{
				version = "3.3.0",
				tools = Tools.Keys,
				win = true,
				live = false,
				media = source
			};
		case "media":
			return Catalog();
		case "metrics":
			return Metrics();
		case "scan":
			return Scan();
		case "hash":
		{
			string f = Str(d, "file");
			if (!Catalog().SelectMany((Group g) => g.files).Any((Image i) => i.file == f))
			{
				throw new IOException("Image absente.");
			}
			return await Task.Run(() => Hash(Safe(source, f)));
		}
		case "tool":
		{
			string key2 = Str(d, "id");
			if (!Tools.TryGetValue(key2, out string value2))
			{
				throw new IOException("Outil indisponible.");
			}
			string[] array = value2.Split(' ', 2);
			Process.Start(new ProcessStartInfo(array[0], (array.Length > 1) ? array[1] : "")
			{
				UseShellExecute = true
			});
			return true;
		}
		case "models":
			return await Models();
		case "help":
			return await Help(Str(d, "model"), Str(d, "text"));
		case "quit":
			if (Running)
			{
				throw new IOException("Copie en cours.");
			}
			Window?.Dispatcher.BeginInvoke((Action)delegate
			{
				Window.Close();
			});
			return true;
		case "workshopCatalogue":
			return await Task.Run((Func<object>)WorkshopCatalogue);
		case "workshopAudit":
			return await Task.Run(() => WorkshopAudit(Str(d, "identity"), Str(d, "export") == "yes"));
		case "workshopSource":
			return OpenWorkshopSource(Str(d, "id"));
		case "usbReclassify":
			return ReclassifyLive(Str(d, "identity"));
		case "usbPortables":
			return ListPortable(Str(d, "identity"));
		case "usbImportPortable":
			return ImportPortable(Str(d, "identity"));
		case "usbLibrary":
			return await Task.Run((Func<object>)UsbLibrary);
		case "usbSelect":
			return SelectUsb(Str(d, "identity"));
		case "usbOpen":
			return OpenUsbFolder(Str(d, "identity"), Str(d, "relative"));
		case "usbPick":
			return PickUsbImages(Str(d, "identity"), Str(d, "category"));
		case "usbTheme":
			return UpdateUsbTheme(Str(d, "identity"));
		case "usbFolders":
			return PrepareUsbFolders(Str(d, "identity"));
		case "usbHash":
		{
			Usb u = RequireSelected(Str(d, "identity"));
			string hr = PinnedRoot(u);
			string hf = Str(d, "file");
			if (!CatalogAt(hr).SelectMany((Group g) => g.files).Any((Image x) => x.file == hf))
			{
				throw new IOException("Image absente.");
			}
			return await Task.Run(() => Hash(Safe(hr, hf)));
		}
		case "usbPhysical":
			return new
			{
				devices = PhysicalList(),
				kit = Directory.Exists(Path.Combine(baseDir, "Kit"))
			};
		case "usbPrepare":
		{
			int @int = d.GetProperty("disk").GetInt32();
			string id = Str(d, "identity");
			string confirmation = Str(d, "confirm");
			JsonElement value;
			bool format = d.TryGetProperty("format", out value) && value.ValueKind == JsonValueKind.True;
			StartUsbPreparation(@int, id, confirmation, format);
			return true;
		}
		case "usbStatus":
			return new
			{
				source = source,
				images = from m in ManifestList()
					select new
					{
						file = m.file.Replace('\\', '/'),
						bytes = m.bytes,
						present = (File.Exists(Safe(source, m.file)) && new FileInfo(Safe(source, m.file)).Length == m.bytes)
					},
				devices = UsbList()
			};
		case "usbSource":
			if (Running)
			{
				throw new IOException("Copie en cours.");
			}
			return Window.Dispatcher.Invoke(delegate
			{
				OpenFolderDialog openFolderDialog = new OpenFolderDialog
				{
					Title = "Choisir le dossier LUDO_TechBoot_USB"
				};
				if (openFolderDialog.ShowDialog(Window) == true && Directory.Exists(Path.Combine(openFolderDialog.FolderName, "ISO")))
				{
					source = openFolderDialog.FolderName;
					File.WriteAllText(Path.Combine(Data, "source.txt"), source);
				}
				return source;
			});
		case "usbVentoy":
			if (Running)
			{
				throw new IOException("Copie en cours.");
			}
			return await Task.Run((Func<object>)OpenVentoy);
		case "usbCopy":
		{
			string letter = Str(d, "letter");
			string identity = Str(d, "identity");
			if (Str(d, "confirm") != "CREER " + letter)
			{
				throw new IOException("Confirmation incorrecte.");
			}
			Usb usb = UsbList().SingleOrDefault((Usb x) => x.letter == letter && x.identity == identity);
			if (usb == null || !usb.ready)
			{
				throw new IOException(usb?.reason ?? "Clé USB non reconnue.");
			}
			lock (gate)
			{
				if (running)
				{
					throw new IOException("Copie en cours.");
				}
				running = true;
				status = "Contrôle des sources";
				error = "";
				done = (total = 0L);
				current = "";
			}
			_ = Task.Run(delegate
			{
				CopyUsb(letter, identity);
			});
			return true;
		}
		case "usbProgress":
			lock (gate)
			{
				return new { running, status, error, current, done, total };
			}
		default:
			throw new IOException("Action inconnue.");
		}
	}

	private async Task<object> Import(HttpContext c)
	{
		if (Running)
		{
			throw new IOException("Copie USB en cours.");
		}
		string text = c.Request.Headers["X-Category"].ToString();
		string text2 = Uri.UnescapeDataString(c.Request.Headers["X-Filename"].ToString());
		string expected = c.Request.Headers["X-SHA256"].ToString();
		long size = c.Request.ContentLength.GetValueOrDefault();
		if (!((ReadOnlySpan<string>)Folders).Contains(text) || Path.GetFileName(text2) != text2 || !((ReadOnlySpan<string>)Extensions).Contains(Path.GetExtension(text2).ToLowerInvariant()) || size < 512 || size > 68719476736L || (!string.IsNullOrEmpty(expected) && !Regex.IsMatch(expected, "^[A-Fa-f0-9]{64}$")))
		{
			throw new IOException("Fichier refusé.");
		}
		string rel = "ISO/" + text + "/" + text2;
		string dest = Safe(source, rel);
		Directory.CreateDirectory(Path.GetDirectoryName(dest));
		string temp = dest + "." + Guid.NewGuid().ToString("N") + ".part";
		try
		{
			await using (FileStream output = new FileStream(temp, FileMode.CreateNew))
			{
				await c.Request.Body.CopyToAsync(output);
			}
			string text3 = Hash(temp);
			if (new FileInfo(temp).Length != size || (!string.IsNullOrEmpty(expected) && !text3.Equals(expected, StringComparison.OrdinalIgnoreCase)))
			{
				throw new IOException("Contrôle SHA-256 ou taille échoué.");
			}
			File.Move(temp, dest);
			return new
			{
				file = rel,
				sha256 = text3,
				verified = (expected.Length > 0)
			};
		}
		finally
		{
			if (File.Exists(temp))
			{
				File.Delete(temp);
			}
		}
	}

	private object OpenVentoy()
	{
		string text = Path.Combine(baseDir, "ventoy-1.1.19-windows.zip");
		if (Hash(text) != "08C5B2FFABCB81DA89EB24FC3607842CB58ADA3EE67579F16682208AEF685B00")
		{
			throw new IOException("Archive Ventoy altérée.");
		}
		string text2 = Path.Combine(Data, "Ventoy", Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(text2);
		ZipFile.ExtractToDirectory(text, text2);
		string text3 = Directory.GetFiles(text2, "Ventoy2Disk.exe", SearchOption.AllDirectories).Single();
		Process.Start(new ProcessStartInfo(text3)
		{
			UseShellExecute = true,
			WorkingDirectory = Path.GetDirectoryName(text3)
		});
		return true;
	}

	private List<Usb> UsbList()
	{
		try
		{
			using Process process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"), "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes("$ErrorActionPreference = 'Stop'\r\n[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)\r\n$a = @()\r\nforeach ($d in @(Get-Disk | Where-Object { $_.BusType -eq 'USB' -and -not $_.IsBoot -and -not $_.IsSystem -and -not $_.IsReadOnly -and -not $_.IsOffline })) {\r\n  $parts = @(Get-Partition -DiskNumber $d.Number -ErrorAction SilentlyContinue | Sort-Object Offset)\r\n  $efi = @()\r\n  foreach ($p in $parts) {\r\n    if ($p.PartitionNumber -ne 2 -or $p.Size -lt 30MB -or $p.Size -gt 34MB) { continue }\r\n    try {\r\n      $v = Get-Volume -Partition $p -ErrorAction Stop\r\n      if ($v.FileSystemLabel -eq 'VTOYEFI' -and $v.FileSystem -in @('FAT','FAT32','FAT16')) { $efi += $p }\r\n    } catch { }\r\n  }\r\n  foreach ($p in $parts) {\r\n    if (-not $p.DriveLetter -or $p.PartitionNumber -ne 1 -or $p.Size -lt 1GB -or $p.IsBoot -or $p.IsSystem -or $p.IsReadOnly) { continue }\r\n    try { $v = Get-Volume -DriveLetter $p.DriveLetter -ErrorAction Stop } catch { continue }\r\n    if ($v.FileSystemLabel -eq 'VTOYEFI') { continue }\r\n    $id = [string]$d.UniqueId + '|' + [string]$d.SerialNumber + '|' + [string]$d.Size + '|' + [string]$p.Offset + '|' + [string]$p.Size\r\n    $hasIdentity = -not [string]::IsNullOrWhiteSpace([string]$d.UniqueId) -or -not [string]::IsNullOrWhiteSpace([string]$d.SerialNumber)\r\n    $ready = $hasIdentity -and $efi.Count -eq 1 -and $v.FileSystem -in @('exFAT','NTFS') -and $efi[0].Offset -gt $p.Offset\r\n    $reason = if (-not $hasIdentity) {'Identite du disque non verifiable'} elseif ($efi.Count -ne 1) {'Partition VTOYEFI non confirmee; verifier Ventoy'} elseif ($v.FileSystem -notin @('exFAT','NTFS')) {'Partition de donnees NTFS ou exFAT requise'} elseif (-not $ready) {'Disposition de partitions non reconnue'} else {'Ventoy reconnu; volume de donnees'}\r\n    $a += [pscustomobject]@{letter=([string]$p.DriveLetter+':');identity=$id;model=[string]$d.FriendlyName;size=[long]$v.Size;free=[long]$v.SizeRemaining;label=[string]$v.FileSystemLabel;fs=[string]$v.FileSystem;disk=[int]$d.Number;ready=[bool]$ready;reason=$reason}\r\n  }\r\n}\r\nConvertTo-Json -InputObject $a -Compress")))
			{
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				StandardOutputEncoding = Encoding.UTF8
			}) ?? throw new IOException("Impossible de lancer la détection des clés USB.");
			Task<string> task = process.StandardOutput.ReadToEndAsync();
			_ = process.StandardError.ReadToEndAsync();
			if (!process.WaitForExit(15000))
			{
				process.Kill();
				throw new IOException("La détection des clés USB a dépassé le délai. Actualisez pour réessayer.");
			}
			return DecodeUsbScan(process.ExitCode, task.GetAwaiter().GetResult());
		}
		catch (IOException)
		{
			throw;
		}
		catch (Exception ex)
		{
			throw new IOException("La détection des clés USB est indisponible. Actualisez pour réessayer.", ex);
		}
	}

	private static List<Usb> DecodeUsbScan(int exitCode, string output)
	{
		if (exitCode != 0)
			throw new IOException("La détection des clés USB a échoué. Vérifiez l'accès aux disques et réessayez.");
		try
		{
			return JsonSerializer.Deserialize<List<Usb>>(output.Trim(), new JsonSerializerOptions
			{
				PropertyNameCaseInsensitive = true
			}) ?? throw new IOException("La détection USB a renvoyé un résultat vide ou invalide.");
		}
		catch (JsonException ex)
		{
			throw new IOException("La détection USB a renvoyé un résultat illisible.", ex);
		}
	}

	private static void UsbScanSelfTest()
	{
		if (DecodeUsbScan(0, "[]").Count != 0) throw new Exception("Empty USB scan failed");
		List<Usb> fixture = DecodeUsbScan(0, "[{\"letter\":\"E:\",\"identity\":\"fixture\",\"model\":\"Test\",\"size\":1024,\"free\":512,\"label\":\"TEST\",\"fs\":\"exFAT\",\"disk\":3,\"ready\":true,\"reason\":\"test\"}]");
		if (fixture.Count != 1 || fixture[0].identity != "fixture" || !fixture[0].ready) throw new Exception("USB fixture scan failed");
		foreach ((int code, string output) in new[] { (1, "[]"), (0, "null"), (0, "invalid") })
		{
			bool rejected = false;
			try { DecodeUsbScan(code, output); }
			catch (IOException) { rejected = true; }
			if (!rejected) throw new Exception("Invalid USB scan accepted");
		}
	}

	private void CopyUsb(string letter, string identity)
	{
		try
		{
			Usb target = Target();
			string root = PinnedRoot(target);
			long checkedAt = Environment.TickCount64;
			List<(string, string, string, long)> list = new List<(string, string, string, long)>();
			foreach (Manifest item2 in ManifestList())
			{
				string text = Safe(source, item2.file);
				if (!File.Exists(text) || new FileInfo(text).Length != item2.bytes)
				{
					throw new IOException("Image requise absente : " + item2.file);
				}
				list.Add((text, item2.file, item2.sha256, item2.bytes));
			}
			string[] files = Directory.GetFiles(Path.Combine(baseDir, "ventoy"), "*", SearchOption.AllDirectories);
			foreach (string text2 in files)
			{
				list.Add((text2, Path.GetRelativePath(baseDir, text2), Hash(text2), new FileInfo(text2).Length));
			}
			List<(string, string, string, long)> list2 = new List<(string, string, string, long)>();
			foreach (var item3 in list)
			{
				Validate();
				lock (gate)
				{
					current = item3.Item2;
				}
				if (Hash(item3.Item1) != item3.Item3)
				{
					throw new IOException("Source modifiée : " + item3.Item2);
				}
				string path = Safe(root, item3.Item2);
				if (File.Exists(path))
				{
					if (Hash(path) != item3.Item3)
					{
						throw new IOException("Conflit : " + item3.Item2 + " (aucun écrasement).");
					}
				}
				else
				{
					list2.Add(item3);
				}
			}
			if (list2.Sum<(string, string, string, long)>(((string src, string rel, string hash, long size) tuple2) => tuple2.size) > Target().free)
			{
				throw new IOException("Espace USB insuffisant.");
			}
			lock (gate)
			{
				total = list2.Sum<(string, string, string, long)>(((string src, string rel, string hash, long size) tuple2) => tuple2.size);
				status = "Copie et vérification";
			}
			foreach (var item4 in list2)
			{
				Validate();
				lock (gate)
				{
					current = item4.Item2;
				}
				CopyVerifiedFile(item4.Item1, root, item4.Item2, Validate, delegate(int n)
				{
					lock (gate)
					{
						done += n;
					}
				}, item4.Item3);
			}
			lock (gate)
			{
				status = "Tous les fichiers prévus copiés et vérifiés. Démarrage réel à tester.";
				current = "";
			}
			void Validate()
			{
				CheckVolume(target, root);
				if (Environment.TickCount64 - checkedAt > 12000)
				{
					Target();
					checkedAt = Environment.TickCount64;
				}
			}
		}
		catch (Exception ex)
		{
			lock (gate)
			{
				status = "Échec";
				error = ex.Message;
			}
		}
		finally
		{
			lock (gate)
			{
				running = false;
			}
		}
		Usb Target()
		{
			Usb usb = UsbList().SingleOrDefault((Usb x) => x.letter == letter && x.identity == identity);
			if (usb == null || !Regex.IsMatch(letter, "^[A-Z]:$"))
			{
				throw new IOException("Clé USB absente ou identité modifiée. Actualisez les clés.");
			}
			if (!usb.ready)
			{
				throw new IOException(usb.reason);
			}
			return usb;
		}
	}

	private static List<Dictionary<string, object?>> Query(string sql)
	{
		try
		{
			using ManagementObjectSearcher managementObjectSearcher = new ManagementObjectSearcher(sql);
			using ManagementObjectCollection managementObjectCollection = managementObjectSearcher.Get();
			return (from ManagementObject x in managementObjectCollection
				select x.Properties.Cast<PropertyData>().ToDictionary((PropertyData p) => p.Name, (PropertyData p) => p.Value)).ToList();
		}
		catch
		{
			return new List<Dictionary<string, object>>();
		}
	}

	private static string Field(string sql, string key)
	{
		return Query(sql).FirstOrDefault()?.GetValueOrDefault(key)?.ToString() ?? "";
	}

	private static double Number(object? x)
	{
		if (!double.TryParse(x?.ToString(), out var result))
		{
			return 0.0;
		}
		return result;
	}

	private static Dictionary<string, object?> Metrics()
	{
		Dictionary<string, object?>? dictionary = Query("SELECT TotalVisibleMemorySize,FreePhysicalMemory FROM Win32_OperatingSystem").FirstOrDefault();
		double num = Number(dictionary?.GetValueOrDefault("TotalVisibleMemorySize"));
		double num2 = Number(dictionary?.GetValueOrDefault("FreePhysicalMemory"));
		return new Dictionary<string, object>
		{
			["cpuLoad"] = Number(Field("SELECT LoadPercentage FROM Win32_Processor", "LoadPercentage")),
			["ramLoad"] = ((num > 0.0) ? Math.Round(100.0 * (num - num2) / num) : 0.0),
			["ramFree"] = Math.Round(num2 / 1048576.0, 1),
			["uptime"] = Environment.TickCount64 / 1000
		};
	}

	[DllImport("kernel32.dll")]
	private static extern bool GetFirmwareType(out int type);

	private static object Scan()
	{
		Dictionary<string, object> dictionary = Metrics();
		List<object> list = new List<object>();
		List<string> list2 = new List<string>();
		DriveInfo[] drives = DriveInfo.GetDrives();
		foreach (DriveInfo driveInfo in drives)
		{
			try
			{
				if (driveInfo.IsReady && driveInfo.DriveType == DriveType.Fixed)
				{
					double num = Math.Round(100.0 * (1.0 - (double)driveInfo.AvailableFreeSpace / (double)driveInfo.TotalSize), 1);
					list.Add(new
					{
						name = driveInfo.Name,
						fs = driveInfo.DriveFormat,
						size = Math.Round((double)driveInfo.TotalSize / 1073741824.0, 1),
						free = Math.Round((double)driveInfo.AvailableFreeSpace / 1073741824.0, 1),
						pct = num
					});
					if (num >= 90.0)
					{
						list2.Add(driveInfo.Name + " : moins de 10 % libres.");
					}
				}
			}
			catch
			{
			}
		}
		dictionary["os"] = Environment.OSVersion.VersionString;
		dictionary["architecture"] = RuntimeInformation.OSArchitecture.ToString();
		dictionary["cores"] = Number(Field("SELECT NumberOfCores FROM Win32_Processor", "NumberOfCores"));
		dictionary["threads"] = Environment.ProcessorCount;
		dictionary["ram"] = Math.Round(Number(Field("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem", "TotalPhysicalMemory")) / 1073741824.0, 1);
		dictionary["cpu"] = Field("SELECT Name FROM Win32_Processor", "Name");
		dictionary["gpu"] = from x in Query("SELECT Name FROM Win32_VideoController")
			select x["Name"]?.ToString();
		dictionary["firmware"] = GetFirmwareType(out int firmware) ? (firmware == 2 ? "UEFI" : firmware == 1 ? "BIOS" : "") : "";
		dictionary["secure"] = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled", null) is int secure ? (secure == 1 ? "Activé" : "Désactivé") : "";
		dictionary["model"] = Field("SELECT Model FROM Win32_ComputerSystem", "Model");
		dictionary["maker"] = Field("SELECT Manufacturer FROM Win32_ComputerSystem", "Manufacturer");
		dictionary["board"] = Field("SELECT Product FROM Win32_BaseBoard", "Product");
		dictionary["bios"] = Field("SELECT SMBIOSBIOSVersion FROM Win32_BIOS", "SMBIOSBIOSVersion");
		dictionary["drives"] = from x in Query("SELECT Model,Size FROM Win32_DiskDrive")
			select new
			{
				name = x["Model"],
				size = Math.Round(Number(x["Size"]) / 1073741824.0, 1),
				health = "Non vérifié",
				alert = false,
				source = "WMI"
			};
		dictionary["volumes"] = list;
		dictionary["links"] = Array.Empty<object>();
		dictionary["temperatures"] = Array.Empty<object>();
		dictionary["battery"] = null;
		dictionary["notices"] = list2;
		dictionary["time"] = DateTimeOffset.Now.ToString("o");
		return dictionary;
	}

	private static async Task<string[]> Models()
	{
		try
		{
			using HttpClient h = new HttpClient
			{
				Timeout = TimeSpan.FromSeconds(3L)
			};
			using JsonDocument jsonDocument = JsonDocument.Parse(await h.GetStringAsync("http://127.0.0.1:11434/api/tags"));
			return (from m in jsonDocument.RootElement.GetProperty("models").EnumerateArray()
				select m.GetProperty("name").GetString()).ToArray();
		}
		catch
		{
			return Array.Empty<string>();
		}
	}

	private static async Task<string> Help(string model, string text)
	{
		if (!((ReadOnlySpan<string>)(await Models())).Contains(model) || text.Length > 12000)
		{
			throw new IOException("Modèle local Ollama indisponible.");
		}
		using HttpClient h = new HttpClient
		{
			Timeout = TimeSpan.FromMinutes(3L)
		};
		HttpResponseMessage obj = await h.PostAsJsonAsync("http://127.0.0.1:11434/api/generate", new
		{
			model = model,
			prompt = text,
			stream = false
		});
		obj.EnsureSuccessStatusCode();
		using JsonDocument jsonDocument = JsonDocument.Parse(await obj.Content.ReadAsStringAsync());
		return jsonDocument.RootElement.GetProperty("response").GetString() ?? "";
	}

	public void SelfTest()
	{
		UsbScanSelfTest();
		PreparationReportSelfTest();
		UsbLibrarySelfTest();
		ProSelfTest();
		LocalImagePackSelfTest();
		ApprovedPortablesSelfTest();
		WorkshopCatalogueSelfTest();
		WorkshopAuditSelfTest();
		if (ManifestList().Count < 5 || Catalog().Count != Folders.Length || !File.Exists(Path.Combine(baseDir, "Web", "index.html")))
		{
			throw new Exception("Inventaire incomplet");
		}
		try
		{
			Safe(Data, "../escape");
			throw new Exception("Traversée acceptée");
		}
		catch (IOException)
		{
		}
		string result = Start().GetAwaiter().GetResult();
		using HttpClient httpClient = new HttpClient();
		HttpRequestMessage httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, result + "info")
		{
			Content = new StringContent("{}", Encoding.UTF8, "application/json")
		};
		httpRequestMessage.Headers.Add("Origin", new Uri(result).GetLeftPart(UriPartial.Authority));
		httpRequestMessage.Headers.Add("X-Rescue", "local");
		httpClient.Send(httpRequestMessage).EnsureSuccessStatusCode();
		Server.StopAsync().GetAwaiter().GetResult();
	}

	private static int MoveKnownLive(string root, Action validate)
	{
		List<(string, string)> list = new List<(string, string)>();
		string path = Safe(root, "ventoy/ventoy.json");
		string text = (File.Exists(path) ? File.ReadAllText(path) : "");
		string[] array = new string[2] { "01-Studio", "02-Windows-PE" };
		foreach (string text2 in array)
		{
			string[] liveNames = LiveNames;
			foreach (string text3 in liveNames)
			{
				string text4 = "ISO/" + text2 + "/" + text3;
				string text5 = Safe(root, text4);
				if (File.Exists(text5))
				{
					if (text.Contains(text4, StringComparison.OrdinalIgnoreCase))
					{
						throw new IOException("Configuration Ventoy personnalisée référence " + text3 + ". Déplacement annulé pour préserver cette configuration.");
					}
					string dst = Safe(root, "ISO/02-Windows-Live/" + text3);
					if (File.Exists(dst) || Directory.Exists(dst) || list.Any<(string, string)>(((string src, string dst) x) => x.dst.Equals(dst, StringComparison.OrdinalIgnoreCase)))
					{
						throw new IOException("Conflit de noms : " + text3 + ". Aucun écrasement.");
					}
					list.Add((text5, dst));
				}
			}
		}
		validate();
		Directory.CreateDirectory(Safe(root, "ISO/02-Windows-Live"));
		int num = 0;
		try
		{
			foreach (var item in list)
			{
				validate();
				File.Move(item.Item1, item.Item2);
				num++;
			}
			return num;
		}
		catch (Exception ex)
		{
			throw new IOException($"{num} image(s) déplacée(s) avant interruption. Aucune image supprimée. " + ex.Message, ex);
		}
	}

	private object ReclassifyLive(string identity)
	{
		Usb u = RequireSelected(identity);
		string volume = PinnedRoot(u);
		BeginUsb("Reclassement des images Live", 0L);
		try
		{
			int num = MoveKnownLive(volume, delegate
			{
				CheckVolume(u, volume);
			});
			InstallTheme(volume, delegate
			{
				CheckVolume(u, volume);
			});
			return num;
		}
		finally
		{
			EndUsb();
		}
	}

	private static List<PortableEntry> PortableAt(string root)
	{
		List<PortableEntry> list = BuiltInPortables.Select(((string name, string path, string category, string description, string dependency) p) => new PortableEntry(p.name, p.path, File.Exists(Safe(root, "Outils-portables/" + p.path)) && (p.dependency == null || File.Exists(Safe(root, "Outils-portables/" + p.dependency))), p.category, p.description)).ToList();
		string path = Safe(root, "Outils-portables/Personnels");
		if (Directory.Exists(path))
		{
			foreach (string item in Directory.EnumerateDirectories(path, "*", new System.IO.EnumerationOptions
			{
				AttributesToSkip = FileAttributes.ReparsePoint,
				IgnoreInaccessible = true
			}))
			{
				string fileName = Path.GetFileName(item);
				string text = Safe(root, "Outils-portables/Personnels/" + fileName + "/ludo-tool.ini");
				if (!File.Exists(text) || new FileInfo(text).Length > 16384)
				{
					continue;
				}
				string[] fields = File.ReadAllLines(text);
				string text2 = Read("Exe");
				if (text2.Length != 0 && !(Path.GetFileName(text2) != text2) && text2.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
				{
					string text3 = "Personnels/" + fileName + "/" + text2;
					string text4 = Read("CategoryLabel");
					if (text4.Length == 0 || text4.Length > 80)
					{
						text4 = "Logiciels personnels";
					}
					string text5 = Read("Description");
					if (text5.Length == 0 || text5.Length > 300)
					{
						text5 = "Logiciel importé par le technicien.";
					}
					list.Add(new PortableEntry(fileName, text3, File.Exists(Safe(root, "Outils-portables/" + text3)), text4, text5));
				}
				string Read(string key)
				{
					return fields.FirstOrDefault((string l) => l.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase))?.Substring(key.Length + 1).Trim() ?? "";
				}
			}
		}
		return list;
	}

	private object ListPortable(string identity)
	{
		return PortableAt(PinnedRoot(RequireSelected(identity)));
	}

	private object ImportPortable(string identity)
	{
		if (Running)
		{
			throw new IOException("Opération USB en cours.");
		}
		Usb u = RequireSelected(identity);
		string volume = PinnedRoot(u);
		string picked = Window.Dispatcher.Invoke(delegate
		{
			OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Title = "Choisir l'EXE principal du dossier portable à copier intégralement",
				Filter = "Programme Windows portable|*.exe",
				CheckFileExists = true,
				Multiselect = false
			};
			return (openFileDialog.ShowDialog(Window) != true) ? "" : openFileDialog.FileName;
		});
		if (picked.Length == 0)
		{
			return false;
		}
		string sourceFolder = Path.GetDirectoryName(picked);
		string fileName = Path.GetFileName(sourceFolder);
		string executable = Path.GetFileName(picked);
		if (string.IsNullOrWhiteSpace(fileName) || !Regex.IsMatch(fileName, "^[\\p{L}\\p{N} _().-]{1,80}$") || fileName.EndsWith('.') || fileName.EndsWith(' '))
		{
			throw new IOException("Nom de dossier incompatible. Renommez le dossier portable.");
		}
		if (Path.GetPathRoot(sourceFolder).Equals(MountedRoot(u), StringComparison.OrdinalIgnoreCase) || string.Equals(sourceFolder, Path.GetPathRoot(sourceFolder), StringComparison.OrdinalIgnoreCase))
		{
			throw new IOException("Choisissez un dossier portable dédié, hors de la clé cible.");
		}
		string target = "Outils-portables/Personnels/" + fileName;
		string destination = Safe(volume, target);
		if (Directory.Exists(destination) || File.Exists(destination))
		{
			throw new IOException("Dossier portable déjà présent. Aucun écrasement.");
		}
		(string path, string rel, long size)[] items = (from p in Directory.EnumerateFiles(sourceFolder, "*", new System.IO.EnumerationOptions
			{
				RecurseSubdirectories = true,
				AttributesToSkip = FileAttributes.ReparsePoint,
				IgnoreInaccessible = false
			})
			select (path: p, rel: Path.GetRelativePath(sourceFolder, p), size: new FileInfo(p).Length)).ToArray();
		if (items.Length == 0 || items.Length > 20000 || !items.Any(((string path, string rel, long size) p) => p.path.Equals(picked, StringComparison.OrdinalIgnoreCase)) || items.Any(((string path, string rel, long size) p) => p.rel.Equals("ludo-tool.ini", StringComparison.OrdinalIgnoreCase)))
		{
			throw new IOException("Dossier portable non valide ou trop volumineux.");
		}
		long size = items.Sum(((string path, string rel, long size) p) => p.size);
		if (size > u.free)
		{
			throw new IOException("Espace USB insuffisant.");
		}
		if (Window.Dispatcher.Invoke(() => MessageBox.Show($"Copier le dossier complet suivant sur {u.letter} ?\n{sourceFolder}\n{items.Length} fichiers, {(double)size / 1048576.0:F1} Mio.\n\nUtilisez uniquement des logiciels provenant de sources fiables.", "LUDO TechBoot — ajout portable", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)) != MessageBoxResult.Yes)
		{
			return false;
		}
		BeginUsb("Copie du logiciel portable", size);
		Task.Run(delegate
		{
			try
			{
				Validate();
				Directory.CreateDirectory(destination);
				(string, string, long)[] array = items;
				for (int i = 0; i < array.Length; i++)
				{
					(string, string, long) tuple = array[i];
					lock (gate)
					{
						current = tuple.Item2;
					}
					CopyVerifiedFile(tuple.Item1, volume, target + "/" + tuple.Item2, Validate, delegate(int n)
					{
						lock (gate)
						{
							done += n;
						}
					});
				}
				Validate();
				using (FileStream stream = new FileStream(Safe(volume, target + "/ludo-tool.ini"), FileMode.CreateNew))
				{
					using StreamWriter streamWriter = new StreamWriter(stream, Encoding.Unicode);
					streamWriter.WriteLine("[Tool]\r\nExe=" + executable);
				}
				FinishUsb("Logiciel portable ajouté, fichiers vérifiés. Compatibilité WinPE à tester.");
			}
			catch (Exception e)
			{
				FailUsb(e);
			}
			finally
			{
				EndUsb();
			}
		});
		return true;
		void Validate()
		{
			CheckVolume(u, volume);
		}
	}

	private void ProSelfTest()
	{
		string text = Path.Combine(Data, "pro-fixture-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(text);
		EnsureFolders(text);
		string path = Safe(text, "ISO/02-Windows-PE/" + LiveNames[0]);
		File.WriteAllText(path, "live fixture");
		if (MoveKnownLive(text, delegate
		{
		}) != 1 || File.Exists(path) || !File.Exists(Safe(text, "ISO/02-Windows-Live/" + LiveNames[0])))
		{
			throw new Exception("Live migration failed");
		}
		if (!Directory.Exists(Safe(text, "ISO/02-Windows-PE/Windows-11")) || !Directory.Exists(Safe(text, "ISO/02-Windows-PE/Windows-10")))
		{
			throw new Exception("WinRE folders missing");
		}
		string text2 = Safe(text, "Outils-portables/Personnels/Test");
		Directory.CreateDirectory(text2);
		File.WriteAllText(Path.Combine(text2, "test.exe"), "fixture");
		File.WriteAllText(Path.Combine(text2, "ludo-tool.ini"), "[Tool]\r\nExe=test.exe", Encoding.Unicode);
		if (!PortableAt(text).Any((PortableEntry x) => x.name == "Test" && x.ready))
		{
			throw new Exception("Portable index failed");
		}
	}

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern bool GetVolumeNameForVolumeMountPoint(string mount, StringBuilder volume, uint length);

	private static string VolumeId(string root)
	{
		StringBuilder stringBuilder = new StringBuilder(128);
		if (!GetVolumeNameForVolumeMountPoint(root, stringBuilder, (uint)stringBuilder.Capacity))
		{
			throw new IOException("Identité du volume USB non vérifiable.");
		}
		return stringBuilder.ToString();
	}

	private static List<Physical> PhysicalList()
	{
		using Process process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"), "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes("$ErrorActionPreference='Stop'\r\n[Console]::OutputEncoding=[System.Text.UTF8Encoding]::new($false)\r\n$a=@()\r\nforeach($d in @(Get-Disk | Where-Object {$_.BusType -eq 'USB' -and -not $_.IsBoot -and -not $_.IsSystem -and -not $_.IsOffline -and -not $_.IsReadOnly -and $_.Size -ge 1GB})){\r\n if([string]::IsNullOrWhiteSpace([string]$d.UniqueId) -and [string]::IsNullOrWhiteSpace([string]$d.SerialNumber)){continue}\r\n $parts=@()\r\n if($d.PartitionStyle -ne 'RAW'){try{$parts=@(Get-Partition -DiskNumber $d.Number -ErrorAction Stop)}catch{continue}}\r\n if(@($parts|Where-Object {$_.IsBoot -or $_.IsSystem}).Count -gt 0){continue}\r\n $id=[string]$d.UniqueId+'|'+[string]$d.SerialNumber+'|'+[string]$d.Size\r\n $letters=@($parts|Where-Object DriveLetter|ForEach-Object {[string]$_.DriveLetter+':'})\r\n $efi=$false\r\n foreach($p in $parts){if($p.PartitionNumber -eq 2 -and $p.Size -ge 30MB -and $p.Size -le 34MB){try{$v=Get-Volume -Partition $p -ErrorAction Stop;if($v.FileSystemLabel -eq 'VTOYEFI' -and $v.FileSystem -in @('FAT','FAT32','FAT16')){$efi=$true}}catch{}}}\r\n $a += [pscustomobject]@{disk=[int]$d.Number;identity=$id;model=[string]$d.FriendlyName;size=[long]$d.Size;letters=($letters -join ', ');ventoy=$efi}\r\n}\r\nConvertTo-Json -InputObject $a -Compress")))
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			StandardOutputEncoding = Encoding.UTF8
		}) ?? throw new IOException("Impossible de lire les disques USB.");
		Task<string> task = process.StandardOutput.ReadToEndAsync();
		process.StandardError.ReadToEndAsync();
		if (!process.WaitForExit(20000))
		{
			process.Kill();
			throw new IOException("Délai de détection USB dépassé.");
		}
		if (process.ExitCode != 0)
		{
			throw new IOException("Accès à l'inventaire USB impossible. Exécutez LUDO TechBoot normalement ou en administrateur.");
		}
		List<Physical> devices = JsonSerializer.Deserialize<List<Physical>>(task.GetAwaiter().GetResult().Trim(), new JsonSerializerOptions
		{
			PropertyNameCaseInsensitive = true
		}) ?? new List<Physical>();
		return devices.Where((Physical d) => !string.IsNullOrWhiteSpace(d.identity) && devices.Count((Physical x) => x.identity == d.identity) == 1).ToList();
	}

	private static Physical GetPhysical(int disk, string id)
	{
		Physical? physical = PhysicalList().SingleOrDefault((Physical x) => x.disk == disk && x.identity == id);
		if (physical == null)
		{
			throw new IOException("Le disque USB a changé ou n'est plus identifiable. Rebranchez puis actualisez.");
		}
		return physical;
	}

	private static string ExtractVentoy(string destination)
	{
		string text = Path.Combine(AppContext.BaseDirectory, "ventoy-1.1.19-windows.zip");
		if (Hash(text) != "08C5B2FFABCB81DA89EB24FC3607842CB58ADA3EE67579F16682208AEF685B00")
		{
			throw new IOException("Archive Ventoy altérée.");
		}
		Directory.CreateDirectory(destination);
		ZipFile.ExtractToDirectory(text, destination);
		return Directory.GetFiles(destination, "Ventoy2Disk.exe", SearchOption.AllDirectories).Single();
	}

	public static int InstallVentoyElevated(string diskArg, string encodedId, string confirmation)
	{
		string text = null;
		try
		{
			if (!int.TryParse(diskArg, out var result) || result < 0 || confirmation != "EFFACER DISQUE " + result)
			{
				throw new IOException("Confirmation invalide.");
			}
			string id = Encoding.UTF8.GetString(Convert.FromBase64String(encodedId));
			Physical physical = GetPhysical(result, id);
			double value = (double)physical.size / 1000000000.0;
			if (MessageBox.Show($"Toutes les données de ce disque USB seront effacées.\n\nDisque {physical.disk} — {physical.model}\nCapacité : {value:F1} Go\nLecteurs : {physical.letters}\n\nInstaller Ventoy sur ce disque uniquement ?", "LUDO TechBoot — Confirmation du formatage", MessageBoxButton.YesNo, MessageBoxImage.Exclamation, MessageBoxResult.No) != MessageBoxResult.Yes)
			{
				return 2;
			}
			text = Path.Combine(Path.GetTempPath(), "LUDO-TechBoot-Ventoy-" + Guid.NewGuid().ToString("N"));
			string text2 = ExtractVentoy(text);
			GetPhysical(result, id);
			ProcessStartInfo processStartInfo = new ProcessStartInfo(text2)
			{
				UseShellExecute = false,
				WorkingDirectory = Path.GetDirectoryName(text2),
				CreateNoWindow = true
			};
			string[] array = new string[4]
			{
				"VTOYCLI",
				"/I",
				"/PhyDrive:" + result,
				"/FS:EXFAT"
			};
			foreach (string item in array)
			{
				processStartInfo.ArgumentList.Add(item);
			}
			using Process process = Process.Start(processStartInfo) ?? throw new IOException("Impossible d'exécuter Ventoy.");
			process.WaitForExit();
			if (process.ExitCode != 0)
			{
				throw new IOException("Ventoy a retourné le code " + process.ExitCode + ". Aucun autre disque n'a été sélectionné.");
			}
			return 0;
		}
		catch (Exception ex)
		{
			MessageBox.Show(ex.Message, "LUDO TechBoot — Installation USB", MessageBoxButton.OK, MessageBoxImage.Exclamation);
			return 1;
		}
		finally
		{
			if (text != null && Directory.Exists(text))
			{
				try
				{
					Directory.Delete(text, recursive: true);
				}
				catch
				{
				}
			}
		}
	}

	private void StartUsbPreparation(int disk, string id, string confirmation, bool format)
	{
		Physical physical = GetPhysical(disk, id);
		if (confirmation != (format ? "EFFACER DISQUE " : "PREPARER DISQUE ") + disk)
		{
			throw new IOException("Confirmation incorrecte.");
		}
		if (!format && !physical.ventoy)
		{
			throw new IOException("Ventoy n'est pas confirmé. Choisissez créer et formater.");
		}
		if (!Directory.Exists(Path.Combine(baseDir, "Kit")))
		{
			throw new IOException("Le pack d'outils est absent. Installez la mise à jour complète.");
		}
		if (Running)
		{
			throw new IOException("Une opération USB est déjà en cours.");
		}
		string folder = PackFolder();
		ValidatePackLocation(folder, physical);
		lock (gate)
		{
			if (running)
			{
				throw new IOException("Une opération USB est déjà en cours.");
			}
			running = true;
			status = (format ? "Validation et installation Ventoy" : "Contrôle de la clé");
			error = "";
			done = (total = 0L);
			current = "";
		}
		Task.Run(delegate
		{
			PreparePhysical(disk, id, confirmation, format, folder);
		});
	}

	private void PreparePhysical(int disk, string id, string confirmation, bool format, string folder)
	{
		string text = null;
		Action action = null;
		int num = 0;
		try
		{
			Physical physical = GetPhysical(disk, id);
			lock (gate)
			{
				status = "Vérification du pack Windows Live avant préparation";
			}
			ValidatePackLocation(folder, physical);
			ValidatePackSource(folder, LocalPack, delegate
			{
				GetPhysical(disk, id);
			});
			File.WriteAllText(Path.Combine(Data, "live-pack.txt"), folder);
			List<(string src, string rel, string hash, long size)> items = new List<(string, string, string, long)>();
			AddTree(Path.Combine(baseDir, "Kit"), "");
			PackImage[] localPack = LocalPack;
			foreach (PackImage packImage in localPack)
			{
				items.Add((Safe(folder, packImage.name), packImage.relative, packImage.sha256, packImage.bytes));
			}
			items.AddRange(ReadApprovedPortables(folder, delegate
			{
				GetPhysical(disk, id);
			}));
			if (items.Select<(string, string, string, long), string>(((string src, string rel, string hash, long size) i) => i.rel.Replace('\\', '/')).Distinct<string>(StringComparer.OrdinalIgnoreCase).Count() != items.Count)
			{
				throw new IOException("Conflit de chemins dans les packs. Aucun formatage effectué.");
			}
			if (format && items.Sum<(string, string, string, long)>(((string src, string rel, string hash, long size) i) => i.size) + 134217728 > physical.size)
			{
				throw new IOException("Clé trop petite pour le pack complet. Aucun formatage effectué.");
			}
			string[] array;
			if (format)
			{
				ProcessStartInfo processStartInfo = new ProcessStartInfo(Path.Combine(baseDir, "LudoTechBoot.exe"))
				{
					UseShellExecute = true,
					Verb = "runas"
				};
				array = new string[4]
				{
					"--ventoy-install",
					disk.ToString(),
					Convert.ToBase64String(Encoding.UTF8.GetBytes(id)),
					confirmation
				};
				foreach (string item in array)
				{
					processStartInfo.ArgumentList.Add(item);
				}
				lock (gate)
				{
					status = "Ventoy : demande d'autorisation Windows, puis formatage";
				}
				using Process process = Process.Start(processStartInfo) ?? throw new IOException("Impossible de démarrer l'installation Ventoy.");
				process.WaitForExit();
				if (process.ExitCode == 2)
				{
					throw new IOException("Formatage annulé.");
				}
				if (process.ExitCode != 0)
				{
					throw new IOException("Échec de l'installation Ventoy.");
				}
			}
			lock (gate)
			{
				status = "Recherche de la partition de données Ventoy";
			}
			Usb usb = null;
			for (int num3 = 0; num3 < 20; num3++)
			{
				try
				{
					Physical d = GetPhysical(disk, id);
					usb = UsbList().SingleOrDefault((Usb x) => x.disk == d.disk && x.ready);
					if (usb != null)
					{
						break;
					}
				}
				catch
				{
				}
				Thread.Sleep(1500);
			}
			if (usb == null)
			{
				throw new IOException("Partition de données Ventoy non confirmée. Aucun fichier copié.");
			}
			string letter = usb.letter;
			string partitionId = usb.identity;
			string mountedRoot = letter + Path.DirectorySeparatorChar;
			string volume = VolumeId(mountedRoot);
			string root = volume;
			long lastCheck = Environment.TickCount64;
			text = volume;
			action = delegate
			{
				Check();
			};
			List<(string, string, string, long)> list = new List<(string, string, string, long)>();
			foreach (var item4 in items)
			{
				string path = Safe(root, item4.rel);
				if (Directory.Exists(path))
				{
					throw new IOException("Dossier en conflit : " + item4.rel);
				}
				if (File.Exists(path))
				{
					if (Hash(path) != item4.hash)
					{
						throw new IOException("Fichier existant différent : " + item4.rel + " (aucun écrasement).");
					}
				}
				else
				{
					list.Add(item4);
				}
			}
			if (list.Sum<(string, string, string, long)>(((string src, string rel, string hash, long size) i) => i.size) > Check().free)
			{
				throw new IOException("Espace USB insuffisant.");
			}
			Check();
			EnsureFolders(root);
			array = new string[6] { "Documents", "Rapports", "Sauvegardes", "Pilotes", "Journaux", "Outils-portables" };
			foreach (string relative in array)
			{
				Directory.CreateDirectory(Safe(root, relative));
			}
			lock (gate)
			{
				total = list.Sum<(string, string, string, long)>(((string src, string rel, string hash, long size) i) => i.size);
				done = 0L;
				status = "Installation des modules Ventoy, outils, Windows Live et WinRE";
			}
			foreach (var item5 in list)
			{
				lock (gate)
				{
					current = item5.Item2;
				}
				CopyVerifiedFile(item5.Item1, root, item5.Item2, ValidateFast, delegate(int n)
				{
					lock (gate)
					{
						done += n;
					}
				}, item5.Item3);
				num++;
			}
			int num4 = ArchiveSupersededLive(root, ValidateFast);
			InstallTheme(volume, delegate
			{
				Check();
			});
			lock (usbSelectionGate)
			{
				selectedUsb = partitionId;
				hadSelection = true;
			}
			string text2 = "";
			try
			{
				Check();
				DriveInfo driveInfo = new DriveInfo(mountedRoot);
				if (format || driveInfo.VolumeLabel.Equals("Ventoy", StringComparison.OrdinalIgnoreCase))
				{
					Check();
					driveInfo.VolumeLabel = "LUDOBOOT";
				}
			}
			catch
			{
				text2 = " Le nom du volume reste inchangé.";
			}
			string text3 = "";
			try
			{
				WritePreparationReport(text, action, disk, format, "termine", num, null);
			}
			catch (Exception ex)
			{
				text3 = " Rapport non enregistré : " + ex.Message;
			}
			lock (gate)
			{
				status = "Clé préparée : Windows Live 10 et 11, WinRE 10 et 11, outils et menu installés. Wimboot et VHDboot vérifiés. " + num4 + " ancienne(s) image(s) LUDO archivée(s), fichiers personnels conservés. Démarrage réel à tester." + text2 + text3;
				current = "";
			}
			void AddTree(string tree, string prefix)
			{
				foreach (string item6 in Directory.EnumerateFiles(tree, "*", new System.IO.EnumerationOptions
				{
					RecurseSubdirectories = true,
					AttributesToSkip = FileAttributes.ReparsePoint
				}))
				{
					string item3 = Path.Combine(prefix, Path.GetRelativePath(tree, item6));
					items.Add((item6, item3, Hash(item6), new FileInfo(item6).Length));
				}
			}
			Usb Check()
			{
				GetPhysical(disk, id);
				return UsbList().SingleOrDefault((Usb x) => x.disk == disk && x.letter == letter && x.identity == partitionId && x.ready) ?? throw new IOException("La clé ou la partition a changé. Opération arrêtée.");
			}
			void ValidateFast()
			{
				if (!string.Equals(VolumeId(mountedRoot), volume, StringComparison.OrdinalIgnoreCase))
				{
					throw new IOException("Le volume USB a changé.");
				}
				if (Environment.TickCount64 - lastCheck > 12000)
				{
					Check();
					lastCheck = Environment.TickCount64;
				}
			}
		}
		catch (Exception ex2)
		{
			string text4 = "";
			if (text != null && action != null)
			{
				try
				{
					WritePreparationReport(text, action, disk, format, "echec", num, ex2.Message);
				}
				catch (Exception ex3)
				{
					text4 = " Rapport non enregistré : " + ex3.Message;
				}
			}
			lock (gate)
			{
				status = "Échec";
				error = ex2.Message + text4;
			}
		}
		finally
		{
			lock (gate)
			{
				running = false;
			}
		}
	}

	private Usb? ResolveSelected(List<Usb> devices)
	{
		lock (usbSelectionGate)
		{
			List<Usb> list = devices.Where((Usb x) => x.ready).ToList();
			if (!hadSelection && list.Count == 1)
			{
				selectedUsb = list[0].identity;
				hadSelection = true;
			}
			return list.SingleOrDefault((Usb x) => x.identity == selectedUsb);
		}
	}

	private Usb RequireSelected(string id)
	{
		Usb usb = ResolveSelected(UsbList());
		if (usb == null || usb.identity != id || !Regex.IsMatch(usb.letter, "^[A-Z]:$"))
		{
			throw new IOException("Clé USB sélectionnée absente ou modifiée. Actualisez et sélectionnez-la de nouveau.");
		}
		return usb;
	}

	private static string MountedRoot(Usb u)
	{
		return u.letter + "\\";
	}

	private static string PinnedRoot(Usb u)
	{
		return VolumeId(MountedRoot(u));
	}

	private static void CheckVolume(Usb u, string volume)
	{
		if (!string.Equals(VolumeId(MountedRoot(u)), volume, StringComparison.OrdinalIgnoreCase))
		{
			throw new IOException("La clé a été retirée ou remplacée.");
		}
	}

	private static List<Group> CatalogAt(string? root)
	{
		return Folders.Select(delegate(string f, int i)
		{
			List<Image> list = new List<Image>();
			if (root != null)
			{
				string path = Safe(root, "ISO/" + f);
				if (Directory.Exists(path))
				{
					foreach (string item in Directory.EnumerateFiles(path, "*", new System.IO.EnumerationOptions
					{
						RecurseSubdirectories = true,
						AttributesToSkip = FileAttributes.ReparsePoint,
						IgnoreInaccessible = true
					}))
					{
						if (((ReadOnlySpan<string>)Extensions).Contains(Path.GetExtension(item).ToLowerInvariant()))
						{
							list.Add(new Image(Path.GetRelativePath(root, item).Replace('\\', '/'), new FileInfo(item).Length));
						}
					}
				}
			}
			return new Group(f, Titles[i], Titles[i], "Images officielles ou personnelles", list);
		}).ToList();
	}

	private object UsbLibrary()
	{
		List<Usb> devices = UsbList();
		Usb usb = ResolveSelected(devices);
		if (usb == null)
		{
			return new
			{
				devices = devices,
				selected = usb,
				groups = CatalogAt(null),
				folders = Array.Empty<string>(),
				wimboot = false,
				wimbootState = "unknown",
				vhdbootState = "unknown",
				menuSynced = false
			};
		}
		string text = PinnedRoot(usb);
		string[] folders = (from n in Directory.EnumerateDirectories(text).Where(delegate(string p)
			{
				try
				{
					return (File.GetAttributes(p) & (FileAttributes.System | FileAttributes.ReparsePoint)) == 0;
				}
				catch
				{
					return false;
				}
			}).Select(Path.GetFileName)
			where !string.IsNullOrEmpty(n)
			select n).Cast<string>().OrderBy<string, string>((string n) => n, StringComparer.OrdinalIgnoreCase).ToArray();
		List<Group> groups = CatalogAt(text);
		string text2 = ModuleState(text, "ventoy_wimboot.img");
		string vhdbootState = ModuleState(text, "ventoy_vhdboot.img");
		return new
		{
			devices = devices,
			selected = usb,
			groups = groups,
			folders = folders,
			menuSynced = BootMenuSynced(text, groups),
			wimboot = (text2 == "verified"),
			wimbootState = text2,
			vhdbootState = vhdbootState
		};
	}

	private object SelectUsb(string identity)
	{
		if (Running)
		{
			throw new IOException("Opération USB en cours.");
		}
		Usb usb = UsbList().SingleOrDefault((Usb x) => x.ready && x.identity == identity) ?? throw new IOException("Clé non reconnue.");
		lock (usbSelectionGate)
		{
			selectedUsb = usb.identity;
			hadSelection = true;
		}
		return UsbLibrary();
	}

	private object OpenUsbFolder(string identity, string relative)
	{
		Usb u = RequireSelected(identity);
		string volume = PinnedRoot(u);
		string text = MountedRoot(u);
		string text2 = ((relative == "") ? text : Safe(text, relative));
		if (!Directory.Exists(text2))
		{
			throw new IOException("Dossier absent. Utilisez Préparer les dossiers.");
		}
		CheckVolume(u, volume);
		Process.Start(new ProcessStartInfo("explorer.exe")
		{
			UseShellExecute = true,
			ArgumentList = { text2 }
		});
		return true;
	}

	private void BeginUsb(string text, long bytes = 0L)
	{
		lock (gate)
		{
			if (running)
			{
				throw new IOException("Une opération USB est déjà en cours.");
			}
			running = true;
			status = text;
			error = "";
			current = "";
			done = 0L;
			total = bytes;
		}
	}

	private void FinishUsb(string text)
	{
		lock (gate)
		{
			status = text;
			current = "";
		}
	}

	private void FailUsb(Exception e)
	{
		lock (gate)
		{
			status = "Échec";
			error = e.Message;
		}
	}

	private void EndUsb()
	{
		lock (gate)
		{
			running = false;
		}
	}

	private static void EnsureFolders(string root)
	{
		foreach (string item in Folders.Concat(RecoveryFolders))
		{
			Directory.CreateDirectory(Safe(root, "ISO/" + item));
		}
		string[] dataFolders = DataFolders;
		foreach (string relative in dataFolders)
		{
			Directory.CreateDirectory(Safe(root, relative));
		}
		Directory.CreateDirectory(Safe(root, "Outils-portables/Personnels"));
	}

	private static bool ValidImage(string path)
	{
		if (((ReadOnlySpan<string>)Extensions).Contains(Path.GetExtension(path).ToLowerInvariant()))
		{
			return new FileInfo(path).Length >= 512;
		}
		return false;
	}

	private static void CopyVerifiedFile(string inputPath, string root, string relative, Action validate, Action<int> progress, string? expectedHash = null)
	{
		validate();
		string text = Safe(root, relative);
		if (File.Exists(text) || Directory.Exists(text))
		{
			throw new IOException("Fichier déjà présent : " + relative);
		}
		Directory.CreateDirectory(Path.GetDirectoryName(text));
		string text2 = text + "." + Guid.NewGuid().ToString("N") + ".part";
		try
		{
			string text3;
			using (FileStream fileStream = new FileStream(inputPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4194304, FileOptions.SequentialScan))
			{
				using FileStream fileStream2 = new FileStream(text2, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4194304, FileOptions.SequentialScan);
				using IncrementalHash incrementalHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
				byte[] array = new byte[4194304];
				int num;
				while ((num = fileStream.Read(array)) > 0)
				{
					validate();
					fileStream2.Write(array, 0, num);
					incrementalHash.AppendData(array, 0, num);
					progress(num);
				}
				fileStream2.Flush(flushToDisk: true);
				text3 = Convert.ToHexString(incrementalHash.GetHashAndReset());
			}
			validate();
			if (expectedHash != null && !text3.Equals(expectedHash, StringComparison.OrdinalIgnoreCase))
			{
				throw new IOException("Image source modifiée : " + relative);
			}
			if (Hash(text2) != text3)
			{
				throw new IOException("SHA-256 différent après copie : " + relative);
			}
			validate();
			File.Move(text2, text);
		}
		finally
		{
			if (File.Exists(text2))
			{
				File.Delete(text2);
			}
		}
	}

	private object PickUsbImages(string identity, string category)
	{
		if (!Folders.Concat(RecoveryFolders).Contains(category))
		{
			throw new IOException("Catégorie inconnue.");
		}
		if (Running)
		{
			throw new IOException("Opération USB en cours.");
		}
		Usb u = RequireSelected(identity);
		string volume = PinnedRoot(u);
		string[] array = Window.Dispatcher.Invoke(delegate
		{
			OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Title = "Ajouter les images directement sur " + u.letter,
				Multiselect = true,
				CheckFileExists = true,
				Filter = "Images de démarrage|*.iso;*.wim;*.img;*.efi;*.vhd;*.vhdx;*.vtoy"
			};
			return (openFileDialog.ShowDialog(Window) != true) ? Array.Empty<string>() : openFileDialog.FileNames;
		});
		if (array.Length == 0)
		{
			return false;
		}
		u = RequireSelected(identity);
		CheckVolume(u, volume);
		if (array.Any((string p) => !ValidImage(p)))
		{
			throw new IOException("Image vide ou extension non prise en charge.");
		}
		if (array.Select(Path.GetFileName).Distinct<string>(StringComparer.OrdinalIgnoreCase).Count() != array.Length)
		{
			throw new IOException("Des fichiers portent le même nom.");
		}
		(string path, string rel, long bytes)[] planned = array.Select((string p) => (path: p, rel: "ISO/" + category + "/" + Path.GetFileName(p), bytes: new FileInfo(p).Length)).ToArray();
		(string, string, long)[] array2 = planned;
		for (int num = 0; num < array2.Length; num++)
		{
			(string, string, long) tuple = array2[num];
			if (File.Exists(Safe(volume, tuple.Item2)))
			{
				throw new IOException("Fichier déjà présent : " + tuple.Item2);
			}
		}
		long num2 = planned.Sum(((string path, string rel, long bytes) p) => p.bytes);
		if (num2 > u.free)
		{
			throw new IOException("Espace USB insuffisant.");
		}
		BeginUsb("Copie directe vers " + u.letter, num2);
		Task.Run(delegate
		{
			try
			{
				long checkAt = Environment.TickCount64;
				(string, string, long)[] array3 = planned;
				for (int i = 0; i < array3.Length; i++)
				{
					(string, string, long) tuple2 = array3[i];
					lock (gate)
					{
						current = Path.GetFileName(tuple2.Item1);
						status = "Copie et vérification SHA-256";
					}
					CopyVerifiedFile(tuple2.Item1, volume, tuple2.Item2, Validate, delegate(int n)
					{
						lock (gate)
						{
							done += n;
						}
					});
				}
				InstallTheme(volume, Validate);
				FinishUsb("Images ajoutées et menu de démarrage synchronisé, SHA-256 vérifié.");
				void Validate()
				{
					CheckVolume(u, volume);
					if (Environment.TickCount64 - checkAt > 12000)
					{
						RequireSelected(identity);
						checkAt = Environment.TickCount64;
					}
				}
			}
			catch (Exception e)
			{
				FailUsb(e);
			}
			finally
			{
				EndUsb();
			}
		});
		return true;
	}

	private static JsonObject MergeTheme(JsonObject config, JsonObject template)
	{
		JsonObject jsonObject = ((config["theme"] is JsonObject jsonObject2) ? ((JsonObject)jsonObject2.DeepClone()) : new JsonObject());
		foreach (KeyValuePair<string, JsonNode> item in (JsonObject)template["theme"])
		{
			jsonObject[item.Key] = item.Value?.DeepClone();
		}
		config["theme"] = jsonObject;
		JsonArray jsonArray = (config["control"] as JsonArray) ?? new JsonArray();
		if (config["control"] != null && !(config["control"] is JsonArray))
		{
			throw new IOException("Configuration Ventoy personnalisée incompatible : control");
		}
		foreach (JsonObject item2 in (JsonArray)template["control"])
		{
			foreach (KeyValuePair<string, JsonNode> item3 in item2)
			{
				for (int num = jsonArray.Count - 1; num >= 0; num--)
				{
					if (jsonArray[num] is JsonObject jsonObject3 && jsonObject3.ContainsKey(item3.Key))
					{
						jsonArray.RemoveAt(num);
					}
				}
				jsonArray.Add(new JsonObject { [item3.Key] = item3.Value?.DeepClone() });
			}
		}
		config["control"] = jsonArray;
		string[] array = new string[2] { "menu_alias", "menu_class" };
		foreach (string text in array)
		{
			if (config[text] != null && !(config[text] is JsonArray))
			{
				throw new IOException("Configuration Ventoy personnalisée incompatible : " + text);
			}
			JsonArray jsonArray2 = (config[text] as JsonArray) ?? new JsonArray();
			foreach (JsonNode item4 in (JsonArray)template[text])
			{
				if (!(item4 is JsonObject jsonObject4))
				{
					continue;
				}
				string text2 = (string?)jsonObject4["dir"];
				if (text2 == null)
				{
					continue;
				}
				for (int num2 = jsonArray2.Count - 1; num2 >= 0; num2--)
				{
					if (jsonArray2[num2] is JsonObject jsonObject5 && (string?)jsonObject5["dir"] == text2)
					{
						jsonArray2.RemoveAt(num2);
					}
				}
				jsonArray2.Add(jsonObject4.DeepClone());
			}
			config[text] = jsonArray2;
		}
		return config;
	}

	private void InstallTheme(string root, Action validate)
	{
		validate();
		string text = Path.Combine(baseDir, "ventoy", "ludo-v2");
		JsonObject jsonObject = JsonNode.Parse(File.ReadAllText(Path.Combine(baseDir, "ventoy", "ventoy.json"))).AsObject();
		string text2 = Safe(root, "ventoy/ventoy.json");
		string text3 = (File.Exists(text2) ? File.ReadAllText(text2) : null);
		JsonObject jsonObject2 = ((text3 == null) ? jsonObject : MergeTheme(JsonNode.Parse(text3).AsObject(), jsonObject));
		string[] files = Directory.GetFiles(text, "*", SearchOption.AllDirectories);
		foreach (string text4 in files)
		{
			string text5 = "ventoy/ludo-v2/" + Path.GetRelativePath(text, text4);
			string path = Safe(root, text5);
			if (File.Exists(path))
			{
				if (Hash(path) != Hash(text4))
				{
					throw new IOException("Fichier du thème modifié : " + text5);
				}
			}
			else
			{
				CopyVerifiedFile(text4, root, text5, validate, delegate
				{
				});
			}
		}
		EnsureFolders(root);
		InstallBootMenu(root, validate);
		validate();
		string contents = jsonObject2.ToJsonString(new JsonSerializerOptions
		{
			WriteIndented = true,
			Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
		});
		string text6 = text2 + "." + Guid.NewGuid().ToString("N") + ".part";
		try
		{
			File.WriteAllText(text6, contents);
			validate();
			if (text3 != null)
			{
				if (File.ReadAllText(text2) != text3)
				{
					throw new IOException("Configuration Ventoy modifiée pendant l'opération.");
				}
				string destFileName = text2 + ".ludo-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
				File.Copy(text2, destFileName, overwrite: false);
				File.Move(text6, text2, overwrite: true);
			}
			else
			{
				File.Move(text6, text2, overwrite: false);
			}
		}
		finally
		{
			if (File.Exists(text6))
			{
				File.Delete(text6);
			}
		}
	}

	private object UpdateUsbTheme(string identity)
	{
		Usb u = RequireSelected(identity);
		string volume = PinnedRoot(u);
		BeginUsb("Installation du nouveau thème sans formatage", 0L);
		Task.Run(delegate
		{
			try
			{
				InstallTheme(volume, Validate);
				FinishUsb("Menu modernisé et dossiers préparés. ISO conservées.");
			}
			catch (Exception e)
			{
				FailUsb(e);
			}
			finally
			{
				EndUsb();
			}
		});
		return true;
		void Validate()
		{
			CheckVolume(u, volume);
		}
	}

	private object PrepareUsbFolders(string identity)
	{
		Usb u = RequireSelected(identity);
		string text = PinnedRoot(u);
		BeginUsb("Création des dossiers manquants", 0L);
		try
		{
			CheckVolume(u, text);
			EnsureFolders(text);
			FinishUsb("Tous les dossiers sont disponibles sur la clé.");
			return true;
		}
		finally
		{
			EndUsb();
		}
	}

	private void UsbLibrarySelfTest()
	{
		string temp = Path.Combine(Data, "usb-library-test-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(temp);
		EnsureFolders(temp);
		PinnedVolumeSelfTest(temp);
		if (Folders.Concat(RecoveryFolders).Any((string f) => !Directory.Exists(Safe(temp, "ISO/" + f))))
		{
			throw new Exception("Missing category");
		}
		if (DataFolders.Any((string f) => !Directory.Exists(Safe(temp, f))))
		{
			throw new Exception("Missing workshop folder");
		}
		string text = Path.Combine(temp, "qa-image.iso");
		File.WriteAllBytes(text, new byte[131072]);
		string relative = "ISO/01-Studio/qa-image.iso";
		long bytes = 0L;
		CopyVerifiedFile(text, temp, relative, delegate
		{
		}, delegate(int n)
		{
			bytes += n;
		});
		if (bytes != new FileInfo(text).Length || Hash(text) != Hash(Safe(temp, relative)) || CatalogAt(temp)[0].files.Count != 1)
		{
			throw new Exception("Copy verification");
		}
		try
		{
			CopyVerifiedFile(text, temp, relative, delegate
			{
			}, delegate
			{
			});
			throw new Exception("Overwrite allowed");
		}
		catch (IOException)
		{
		}
		JsonObject template = JsonNode.Parse(File.ReadAllText(Path.Combine(baseDir, "ventoy", "ventoy.json"))).AsObject();
		JsonObject jsonObject = MergeTheme(JsonNode.Parse("{\"control\":[{\"VTOY_DEFAULT_MENU_MODE\":\"1\"}],\"persistence\":[{\"image\":\"/ISO/x.iso\"}],\"theme\":{\"custom\":\"preserve\"},\"menu_class\":[{\"key\":\"custom\",\"class\":\"custom\"}]}").AsObject(), template);
		if (jsonObject["persistence"] == null || jsonObject["theme"]?["custom"]?.ToString() != "preserve" || ((JsonArray)jsonObject["menu_class"]).Count < 13)
		{
			throw new Exception("Config merge failed");
		}
		InstallTheme(temp, delegate
		{
		});
		string text2 = File.ReadAllText(Safe(temp, "ventoy/ventoy.json"));
		if (!text2.Contains("Démarrer LUDO TechBoot", StringComparison.Ordinal) || !text2.Contains("Test mémoire (Memtest86+)", StringComparison.Ordinal) || text2.Contains("\\u00E9", StringComparison.OrdinalIgnoreCase) || text2.Contains("\\u002B", StringComparison.OrdinalIgnoreCase))
		{
			throw new Exception("Ventoy UTF-8 menu aliases failed");
		}
		if (!File.Exists(Safe(temp, "ventoy/ludo-v2/theme.txt")))
		{
			throw new Exception("Theme missing");
		}
		InstallTheme(temp, delegate
		{
		});
		if (!Directory.EnumerateFiles(Safe(temp, "ventoy"), "*.bak").Any())
		{
			throw new Exception("Backup missing");
		}
		BootMenuSelfTest(temp);
	}

	private static void PinnedVolumeSelfTest(string fixture)
	{
		string? obj = Path.GetPathRoot(fixture) ?? throw new IOException("Racine de test absente.");
		string root = VolumeId(obj);
		string relative = Path.GetRelativePath(obj, fixture).Replace('\\', '/');
		string root2 = Safe(root, relative);
		string text = Path.Combine(fixture, "pinned-source.bin");
		File.WriteAllBytes(text, new byte[4] { 1, 2, 3, 4 });
		try
		{
			CopyVerifiedFile(text, root2, "pinned-copy.bin", delegate
			{
			}, delegate
			{
			});
			if (Hash(text) != Hash(Safe(root2, "pinned-copy.bin")))
			{
				throw new Exception("Pinned-volume copy mismatch");
			}
			int checks = 0;
			try
			{
				CopyVerifiedFile(text, root2, "interrupted.bin", delegate
				{
					if (++checks > 1)
					{
						throw new IOException("simulated volume change");
					}
				}, delegate
				{
				});
				throw new Exception("Volume change accepted");
			}
			catch (IOException)
			{
			}
			if (File.Exists(Safe(root2, "interrupted.bin")) || Directory.EnumerateFiles(fixture, "interrupted.bin.*.part").Any())
			{
				throw new Exception("Interrupted copy not cleaned up");
			}
		}
		finally
		{
			File.Delete(text);
			File.Delete(Path.Combine(fixture, "pinned-copy.bin"));
		}
	}

	private static AuditItem AuditFile(string root, string relative, string expectedHash, long bytes, string type)
	{
		try
		{
			string text = Safe(root, relative);
			if (!File.Exists(text))
			{
				return new AuditItem(relative, type, "missing");
			}
			if (new FileInfo(text).Length != bytes || !Hash(text).Equals(expectedHash, StringComparison.OrdinalIgnoreCase))
			{
				return new AuditItem(relative, type, "different");
			}
			return new AuditItem(relative, type, "verified");
		}
		catch
		{
			return new AuditItem(relative, type, "unreadable");
		}
	}

	private object WorkshopAudit(string identity, bool export)
	{
		Usb u = RequireSelected(identity);
		string root = PinnedRoot(u);
		BeginUsb("Vérification d’intégrité", 0L);
		try
		{
			List<AuditItem> list = new List<AuditItem>();
			PackImage[] localPack = LocalPack;
			foreach (PackImage packImage in localPack)
			{
				Validate();
				list.Add(AuditFile(root, packImage.relative, packImage.sha256, packImage.bytes, "Live / WinRE / boot"));
			}
			string[] array = new string[4] { "LUDO-Atelier.exe", "System/LUDO/Fond.bmp", "System/LUDO/Logo.bmp", "ATELIER-LUDO.txt" };
			foreach (string text in array)
			{
				Validate();
				string text2 = Safe(baseDir, "Kit/" + text);
				if (!File.Exists(text2))
				{
					list.Add(new AuditItem(text, "Atelier portable", "source-missing"));
				}
				else
				{
					list.Add(AuditFile(root, text, Hash(text2), new FileInfo(text2).Length, "Atelier portable"));
				}
			}
			(string, string, string, string, string)[] builtInPortables = BuiltInPortables;
			for (int i = 0; i < builtInPortables.Length; i++)
			{
				(string, string, string, string, string) tuple = builtInPortables[i];
				foreach (string item in new string[2] { tuple.Item2, tuple.Item5 }.OfType<string>().Distinct<string>(StringComparer.OrdinalIgnoreCase))
				{
					Validate();
					string text4 = Safe(baseDir, "Kit/Outils-portables/" + item);
					if (!File.Exists(text4))
					{
						list.Add(new AuditItem("Outils-portables/" + item, "Portable de base", "source-missing"));
					}
					else
					{
						list.Add(AuditFile(root, "Outils-portables/" + item, Hash(text4), new FileInfo(text4).Length, "Portable de base"));
					}
				}
			}
			string text5 = WorkshopSource();
			string extra = "none";
			if (text5 != null && File.Exists(Safe(text5, "Portables-Atelier/APPROUVES.json")))
			{
				extra = "checked";
				foreach (var item2 in ReadApprovedPortables(Path.Combine(text5, "Pack-3.0"), Validate))
				{
					Validate();
					list.Add(AuditFile(root, item2.rel, item2.hash, item2.size, "Portable approuvé"));
				}
			}
			Validate();
			int images = CatalogAt(root).Sum((Group x) => x.files.Count);
			int portableCount = PortableAt(root).Count((PortableEntry x) => x.ready);
			var anon = new
			{
				date = DateTimeOffset.Now,
				device = u.model,
				drive = u.letter,
				images = images,
				portableCount = portableCount,
				extra = extra,
				items = list,
				verified = list.Count((AuditItem x) => x.state == "verified"),
				issues = list.Count((AuditItem x) => x.state != "verified"),
				note = "Les fichiers personnels et le démarrage physique ne sont pas certifiés. Aucun fichier existant modifié."
			};
			string saved = null;
			if (export)
			{
				Validate();
				Directory.CreateDirectory(Safe(root, "Rapports"));
				string text6 = "Rapports/Audit-LUDO-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".json";
				string path = Safe(root, text6);
				Validate();
				using FileStream utf8Json = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
				JsonSerializer.Serialize(utf8Json, anon, new JsonSerializerOptions
				{
					WriteIndented = true
				});
				saved = text6;
			}
			FinishUsb("Vérification terminée");
			return new
			{
				result = anon,
				saved = saved
			};
		}
		catch (Exception e)
		{
			FailUsb(e);
			throw;
		}
		finally
		{
			EndUsb();
		}
		void Validate()
		{
			CheckVolume(u, root);
		}
	}

	private void WorkshopAuditSelfTest()
	{
		string text = Path.Combine(Data, "audit-fixture-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(text);
		string relative = "sample.bin";
		string text2 = Safe(text, relative);
		File.WriteAllText(text2, "fixture");
		string expectedHash = Hash(text2);
		long length = new FileInfo(text2).Length;
		if (AuditFile(text, relative, expectedHash, length, "test").state != "verified")
		{
			throw new Exception("Audit false negative");
		}
		File.WriteAllText(text2, "changed");
		if (AuditFile(text, relative, expectedHash, length, "test").state != "different")
		{
			throw new Exception("Audit failed changed detection");
		}
		if (AuditFile(text, "missing.bin", expectedHash, length, "test").state != "missing")
		{
			throw new Exception("Audit failed missing detection");
		}
		File.Delete(text2);
		Directory.Delete(text);
	}

	private WorkshopTarget[] WorkshopTargets()
	{
		string text = Safe(baseDir, "Catalogue-Objectif-180.json");
		if (!File.Exists(text) || new FileInfo(text).Length > 1048576)
		{
			throw new IOException("Catalogue atelier introuvable.");
		}
		WorkshopTarget[] array = JsonSerializer.Deserialize<WorkshopTarget[]>(File.ReadAllText(text)) ?? Array.Empty<WorkshopTarget>();
		if (array.Length != 180 || array.Select((WorkshopTarget x) => x.id).Distinct<string>(StringComparer.OrdinalIgnoreCase).Count() != 180 || array.Any(delegate(WorkshopTarget x)
		{
			bool flag = !Regex.IsMatch(x.id ?? "", "^[A-Za-z0-9_-]+$");
			if (!flag)
			{
				bool flag2;
				switch (x.mode)
				{
				case "integrated":
				case "automatic":
				case "manual":
					flag2 = true;
					break;
				default:
					flag2 = false;
					break;
				}
				flag = !flag2;
			}
			return flag || string.IsNullOrWhiteSpace(x.category) || string.IsNullOrWhiteSpace(x.description);
		}))
		{
			throw new IOException("Catalogue atelier invalide.");
		}
		return array;
	}

	private string? WorkshopSource()
	{
		string path = Path.Combine(baseDir, "source-hint.txt");
		string path2 = Path.Combine(Data, "live-pack.txt");
		string[] array = new string[5]
		{
			Path.Combine(source, "..", "LUDO_TechBoot_Live", "V3"),
			File.Exists(path) ? Path.Combine(File.ReadAllText(path).Trim(), "..", "LUDO_TechBoot_Live", "V3") : "",
			File.Exists(path2) ? (Path.GetDirectoryName(Path.GetFullPath(File.ReadAllText(path2).Trim())) ?? "") : "",
			"C:\\Users\\Utilisateur\\Documents\\Codex\\2026-12-26\\new-chat-3\\LUDO_TechBoot_Live\\V3",
			baseDir
		};
		foreach (string text in array)
		{
			if (string.IsNullOrWhiteSpace(text))
			{
				continue;
			}
			try
			{
				string fullPath = Path.GetFullPath(text);
				if (Directory.Exists(fullPath) && File.Exists(Safe(fullPath, "Catalogue-Objectif-180.json")))
				{
					return fullPath;
				}
			}
			catch
			{
			}
		}
		return null;
	}

	private static Dictionary<string, string> WorkshopStatuses(string? root, string relative)
	{
		if (root == null)
		{
			return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		}
		try
		{
			string text = Safe(root, relative);
			if (!File.Exists(text) || new FileInfo(text).Length > 31457280)
			{
				return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			}
			return (JsonSerializer.Deserialize<WorkshopState[]>(File.ReadAllText(text)) ?? Array.Empty<WorkshopState>()).Where((WorkshopState x) => !string.IsNullOrWhiteSpace(x.id) && !string.IsNullOrWhiteSpace(x.status)).GroupBy<WorkshopState, string>((WorkshopState x) => x.id, StringComparer.OrdinalIgnoreCase).ToDictionary<IGrouping<string, WorkshopState>, string, string>((IGrouping<string, WorkshopState> x) => x.Key, (IGrouping<string, WorkshopState> x) => x.First().status, StringComparer.OrdinalIgnoreCase);
		}
		catch
		{
			return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		}
	}

	private static Dictionary<string, WorkshopFunctional> WorkshopFunctionalResults(string? root)
	{
		Dictionary<string, WorkshopFunctional> dictionary = new Dictionary<string, WorkshopFunctional>(StringComparer.OrdinalIgnoreCase);
		if (root == null)
		{
			return dictionary;
		}
		try
		{
			string text = Safe(root, "Portables-Candidats/FUNCTIONAL-QA.json");
			if (!File.Exists(text) || new FileInfo(text).Length > 1048576)
			{
				return dictionary;
			}
			WorkshopFunctional[] array = JsonSerializer.Deserialize<WorkshopFunctional[]>(File.ReadAllText(text)) ?? Array.Empty<WorkshopFunctional>();
			foreach (WorkshopFunctional workshopFunctional in array)
			{
				bool flag = workshopFunctional.id == null || !Regex.IsMatch(workshopFunctional.id, "^[A-Za-z0-9_-]+$") || workshopFunctional.sourceSha256 == null || !Regex.IsMatch(workshopFunctional.sourceSha256, "^[A-Fa-f0-9]{64}$");
				if (!flag)
				{
					bool flag2;
					switch (workshopFunctional.winpe10)
					{
					case "pass":
					case "partial":
					case "fail":
					case "help":
					case "not-tested":
						flag2 = true;
						break;
					default:
						flag2 = false;
						break;
					}
					flag = !flag2;
				}
				bool flag3 = flag;
				if (!flag3)
				{
					bool flag2;
					switch (workshopFunctional.winpe11)
					{
					case "pass":
					case "partial":
					case "fail":
					case "help":
					case "not-tested":
						flag2 = true;
						break;
					default:
						flag2 = false;
						break;
					}
					flag3 = !flag2;
				}
				if (!flag3 && !string.IsNullOrWhiteSpace(workshopFunctional.test) && !dictionary.TryAdd(workshopFunctional.id, workshopFunctional))
				{
					throw new IOException("Duplicate functional result");
				}
			}
		}
		catch
		{
			dictionary.Clear();
		}
		return dictionary;
	}

	private static WorkshopFunctional? MatchFunctional(WorkshopFunctional? result, string? sha)
	{
		if (!(result != null) || sha == null || !result.sourceSha256.Equals(sha, StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		return result;
	}

	private static Dictionary<string, string> WorkshopCandidateHashes(string? root)
	{
		if (root == null)
		{
			return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		}
		try
		{
			string text = Safe(root, "Portables-Candidats/CANDIDATS.json");
			if (!File.Exists(text) || new FileInfo(text).Length > 31457280)
			{
				return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			}
			return (JsonSerializer.Deserialize<WorkshopState[]>(File.ReadAllText(text)) ?? Array.Empty<WorkshopState>()).Where((WorkshopState x) => x.id != null && x.sourceSha256 != null && Regex.IsMatch(x.sourceSha256, "^[A-Fa-f0-9]{64}$")).ToDictionary<WorkshopState, string, string>((WorkshopState x) => x.id, (WorkshopState x) => x.sourceSha256, StringComparer.OrdinalIgnoreCase);
		}
		catch
		{
			return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		}
	}

	private object WorkshopCatalogue()
	{
		WorkshopTarget[] array = WorkshopTargets();
		string text = WorkshopSource();
		Dictionary<string, string> initial = WorkshopStatuses(text, "Portables-Acquisition/ACQUISITION.json");
		foreach (KeyValuePair<string, string> item in WorkshopStatuses(text, "Portables-Acquisition-Final/ACQUISITION.json"))
		{
			initial[item.Key] = item.Value;
		}
		Dictionary<string, string> candidates = WorkshopStatuses(text, "Portables-Candidats/CANDIDATS.json");
		Dictionary<string, string> hashes = WorkshopCandidateHashes(text);
		Dictionary<string, WorkshopFunctional> functional = WorkshopFunctionalResults(text);
		Usb usb = ResolveSelected(UsbList());
		List<PortableEntry> usb2 = ((usb == null) ? new List<PortableEntry>() : PortableAt(PinnedRoot(usb)));
		return new
		{
			entries = array.Select(delegate(WorkshopTarget t)
			{
				bool num = t.mode == "integrated" && t.kitPath != null && File.Exists(Safe(baseDir, "Kit/Outils-portables/" + t.kitPath));
				bool onUsb = usb2.Any((PortableEntry x) => x.ready && (x.name.Equals(t.id, StringComparison.OrdinalIgnoreCase) || (t.kitPath != null && x.executable.Equals(t.kitPath, StringComparison.OrdinalIgnoreCase))));
				string text2;
				if (num)
				{
					text2 = "kit";
				}
				else
				{
					string text3;
					if (t.mode == "integrated")
					{
						text3 = "kit-missing";
					}
					else
					{
						string text4;
						if (t.mode == "manual")
						{
							text4 = "manual";
						}
						else
						{
							string text5;
							if (candidates.TryGetValue(t.id, out string value) && value == "extracted-test-required")
							{
								text5 = "static-reviewed";
							}
							else
							{
								bool flag = candidates.TryGetValue(t.id, out value);
								if (flag)
								{
									bool flag2 = ((value == "security-review-required" || value == "review-required") ? true : false);
									flag = flag2;
								}
								text5 = (flag ? "review" : ((initial.TryGetValue(t.id, out string value2) && value2.StartsWith("downloaded-", StringComparison.Ordinal)) ? "received" : ((initial.TryGetValue(t.id, out value2) && value2 == "error") ? "error" : "pending")));
							}
							text4 = text5;
						}
						text3 = text4;
					}
					text2 = text3;
				}
				string state = text2;
				WorkshopFunctional qa = MatchFunctional(functional.GetValueOrDefault(t.id), hashes.GetValueOrDefault(t.id));
				return new { t.id, t.category, t.description, t.scope, t.mode, t.page, state, onUsb, qa };
			}).ToArray(),
			usb = usb?.letter,
			sourceAvailable = (text != null)
		};
	}

	private object OpenWorkshopSource(string id)
	{
		if (!Uri.TryCreate((WorkshopTargets().SingleOrDefault((WorkshopTarget t) => t.id == id) ?? throw new IOException("Référence inconnue.")).page, UriKind.Absolute, out Uri result) || result.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(result.UserInfo))
		{
			throw new IOException("Page éditeur indisponible.");
		}
		Process.Start(new ProcessStartInfo(result.AbsoluteUri)
		{
			UseShellExecute = true
		});
		return true;
	}

	private void WorkshopCatalogueSelfTest()
	{
		WorkshopFunctional workshopFunctional = new WorkshopFunctional("fixture", new string('A', 64), "pass", "partial", "test");
		if (MatchFunctional(workshopFunctional, new string('a', 64)) != workshopFunctional || MatchFunctional(workshopFunctional, new string('B', 64)) != null || MatchFunctional(workshopFunctional, null) != null)
		{
			throw new Exception("Functional QA hash match failed");
		}
		WorkshopTarget[] array = WorkshopTargets();
		if (array.Count((WorkshopTarget x) => x.mode == "integrated") != 10 || array.Count((WorkshopTarget x) => x.mode == "automatic") != 135 || array.Count((WorkshopTarget x) => x.mode == "manual") != 35)
		{
			throw new Exception("Workshop catalogue count mismatch");
		}
		if (array.Where((WorkshopTarget x) => x.mode == "integrated").Any((WorkshopTarget x) => x.kitPath == null || !File.Exists(Safe(baseDir, "Kit/Outils-portables/" + x.kitPath))))
		{
			throw new Exception("Missing integrated workshop file");
		}
		if (array.Where((WorkshopTarget x) => x.mode != "integrated").Any((WorkshopTarget x) => !Uri.TryCreate(x.page, UriKind.Absolute, out Uri result) || result.Scheme != Uri.UriSchemeHttps))
		{
			throw new Exception("Invalid catalogue source");
		}
	}
}
public static class Program
{
	[STAThread]
	public static void Main(string[] args)
	{
		if (args.Length == 4 && args[0] == "--ventoy-install")
		{
			Environment.ExitCode = Engine.InstallVentoyElevated(args[1], args[2], args[3]);
			return;
		}
		bool smoke = ((ReadOnlySpan<string>)args).Contains("--smoke-ui");
		bool flag = ((ReadOnlySpan<string>)args).Contains("--self-test");
		Engine state = new Engine(flag || smoke);
		if (flag)
		{
			try
			{
				state.SelfTest();
				File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "self-test.txt"), "OK");
				return;
			}
			catch (Exception ex)
			{
				File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "self-test.txt"), ex.ToString());
				Environment.ExitCode = 1;
				return;
			}
		}
		Application application = new Application();
		Window window = new Window
		{
			Title = "LUDO TechBoot | S.O.S INFO LUDO",
			Width = 1440.0,
			Height = 900.0,
			MinWidth = 960.0,
			MinHeight = 680.0,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			Background = Brushes.Black
		};
		WebView2 web = new WebView2();
		window.Content = web;
		state.Window = window;
		window.Loaded += async delegate
		{
			_ = 2;
			try
			{
				string url = await state.Start();
				CoreWebView2Environment environment = await CoreWebView2Environment.CreateAsync(null, Path.Combine(state.Data, "WebView"));
				await web.EnsureCoreWebView2Async(environment);
				web.CoreWebView2.Settings.AreDevToolsEnabled = false;
				web.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
				web.CoreWebView2.NewWindowRequested += delegate(object? obj, CoreWebView2NewWindowRequestedEventArgs e)
				{
					e.Handled = true;
				};
				web.CoreWebView2.NavigationStarting += delegate(object? obj, CoreWebView2NavigationStartingEventArgs e)
				{
					if (!e.Uri.StartsWith(url, StringComparison.Ordinal))
					{
						e.Cancel = true;
					}
				};
				if (smoke)
				{
					web.CoreWebView2.NavigationCompleted += async delegate
					{
						_ = 2;
						try
						{
							await Task.Delay(1800);
							string contents = await web.CoreWebView2.ExecuteScriptAsync("JSON.stringify({title:document.title,body:document.body.innerText.slice(0,600),ready:!!document.querySelector('#stage')})");
							File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "ui-test.txt"), contents);
							using FileStream shot = File.Create(Path.Combine(AppContext.BaseDirectory, "ui-test.png"));
							await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, shot);
						}
						catch (Exception ex3)
						{
							File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "ui-test.txt"), ex3.ToString());
						}
						finally
						{
							window.Close();
						}
					};
				}
				web.Source = new Uri(url);
			}
			catch (Exception ex2)
			{
				if (smoke)
				{
					File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "ui-test.txt"), ex2.ToString());
					Environment.ExitCode = 1;
				}
				else
				{
					MessageBox.Show("Démarrage impossible : " + ex2.Message, "LUDO TechBoot");
				}
				window.Close();
			}
		};
		window.Closing += delegate(object? _, CancelEventArgs e)
		{
			if (state.Running)
			{
				e.Cancel = true;
				MessageBox.Show("Une copie USB est en cours. Attendez la fin.", "LUDO TechBoot");
			}
		};
		application.Run(window);
		state.Server?.StopAsync().GetAwaiter().GetResult();
	}
}
