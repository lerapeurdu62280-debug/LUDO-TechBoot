<div align="center">

<img src="docs/images/logo.png" width="120" alt="LUDO TechBoot">

# LUDO TechBoot

**La clé USB de technicien : Ventoy + vrais Windows Live + 180 outils libres.**
**Rien de piraté, rien de redistribué sans droit.**

[![Licence](https://img.shields.io/badge/licence-MIT-60a5fa.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10-512bd4.svg)](LudoTechBoot.csproj)
[![Windows](https://img.shields.io/badge/plateforme-Windows-0078d6.svg)](#)
[![Ventoy](https://img.shields.io/badge/boot-Ventoy-00a86b.svg)](https://www.ventoy.net/)

</div>

---

Outil pour fabriquer sa propre clé USB de technicien, bâtie sur [Ventoy](https://www.ventoy.net/) :
plusieurs vrais Windows Live (10 et 11, construits avec [PhoenixPE](https://github.com/PhoenixPE/PhoenixPE)),
un menu de démarrage personnalisable, et plus de 180 outils portables gratuits ou open-source,
téléchargés depuis leurs sources officielles et rangés par catégorie.

Pensé pour remplacer des compilations comme MediCat USB par quelque chose de plus clair sur ce
qu'il contient vraiment.

<div align="center">
<img src="docs/images/menu-demarrage.png" width="760" alt="Menu de démarrage LUDO TechBoot">
<br><sub>Menu de démarrage Ventoy personnalisé (thème <code>ventoy/ludo-v2</code>)</sub>
</div>

## Nouveau : assistant IA de dépannage

Dans le Live, sans Internet : analyse du PC, **sauvegarde client vérifiée**, lecture des journaux du
Windows en panne, export des pilotes et fiche d'intervention en PDF. Claude en option, avec **ton
propre** abonnement ou ta clé API. Installation : [`ia/README.md`](ia/README.md).

<div align="center">
<img src="docs/images/assistant.png" width="760" alt="Assistant IA : sauvegarde client">
</div>

## Installation de systèmes : trois outils intégrés

Dans le menu Démarrer du Live, la rubrique « Installation de systèmes » réunit trois outils. Chacun
ouvre à côté de lui un guide pas à pas pour le technicien.

### 1. Installer Windows

**WinDeploy Studio**, mon application : image ISO/WIM/ESD, disque de destination, pilotes,
personnalisation et profils. Il s'appuie sur WinNTSetup, aussi proposé seul dans la rubrique.

<div align="center">
<img src="docs/images/outil-windows.png" width="760" alt="WinDeploy Studio dans le Windows Live">
</div>

### 2. Amorce (Android TV)

Prépare une clé Android TV avec les applications, le Wi-Fi et le logo du client. Amorce est
[gratuit et disponible à part](https://github.com/lerapeurdu62280-debug/Amorce-Download).

<div align="center">
<img src="docs/images/outil-android-tv.png" width="760" alt="Amorce : composer une clé Android TV">
<br><sub>Capture avec des données d'exemple</sub>
</div>

### 3. Installer ChromeOS et Linux

Ouvre Rufus sur l'image **ChromeOS Flex** rangée sur la clé, pour l'écrire sur une deuxième clé, et
guide l'installation de **Linux Mint 27**.

<div align="center">
<img src="docs/images/outil-chromeos-linux.png" width="760" alt="Guide d'installation de ChromeOS Flex et Linux">
</div>

### Les mettre sur sa clé : une seule commande

Les trois outils sont **fournis**, rien à aller chercher à la main. Sur une clé LUDO déjà préparée :

```
python outils/outils-installation.py --cle E:
```

(remplacer `E:` par la lettre de la clé ; il faut Python 3 et le SDK .NET 10)

| Outil | D'où il vient |
|---|---|
| WinDeploy Studio | compilé depuis [`studio/`](studio/), son code est dans ce dépôt |
| WinNTSetup 5.4.2 (JFX) | archive distribuée par [PhoenixPE](https://github.com/PhoenixPE/PhoenixPE), SHA-256 vérifié |
| Amorce | dernière version de [Amorce-Download](https://github.com/lerapeurdu62280-debug/Amorce-Download), SHA-256 vérifié |
| Rufus | dernière version officielle sur [GitHub](https://github.com/pbatard/rufus), SHA-256 vérifié |
| ChromeOS Flex | image officielle de Google (1,3 Go), SHA-256 vérifié |

Le menu de démarrage de la clé propose aussi Linux Mint et **Android TV** (LineageOS TV 21, version
communautaire non officielle). Les adresses et les empreintes SHA-256 des images sont dans la liste
`IMAGES` de [`outils/maj-outils.py`](outils/maj-outils.py).

## Catalogue d'outils

| Catégorie | Outils |
|---|---:|
| Disques et stockage | 23 |
| Diagnostic matériel | 20 |
| Diagnostic système | 20 |
| Réseau et Internet | 18 |
| Fichiers et archives | 17 |
| Journaux et analyse | 17 |
| Sécurité | 14 |
| Maintenance Windows | 12 |
| Sauvegarde et images | 10 |
| Mobiles et USB | 8 |
| Pilotes | 8 |
| Récupération de données | 7 |
| Documents et rapports | 5 |
| Supports de démarrage | 1 |

Chaque entrée de [`Catalogue-Objectif-180.json`](Catalogue-Objectif-180.json) précise sa source
officielle et sa licence d'usage (`scope`).

## Ce dépôt contient

| Dossier / fichier | Rôle |
|---|---|
| `src/LudoTechBoot.cs`, `LudoTechBoot.csproj` | Application WPF/WebView2 qui prépare la clé (C#, .NET 10) |
| `Web/` | Interface de l'application (HTML/CSS/JS, WebView2) |
| `menu/LudoMenu.cs` | Menu Démarrer custom lancé dans le Windows Live |
| `menu/LudoIA.cs`, `menu/Intervention*.cs`, `ia/` | Assistant IA et vérification de fin d'installation |
| `menu/theme_demarrage.py` | Génère le thème du menu de boot Ventoy (police, tuiles, `theme.txt`) |
| `marque/accroche-live.py` | Injecte le menu Démarrer custom et la marque dans une image Live PhoenixPE (via wimlib) |
| `marque/essai-vm.py`, `marque/essai-ventoy.py` | Banc de test QEMU headless : menu Ventoy → Windows Live → menu Démarrer |
| `studio/` | **WinDeploy Studio** : installation de Windows (WPF, .NET 10) |
| `outils/outils-installation.py`, `outils/guides/` | Met les outils d'installation et leurs guides sur la clé |
| `outils/maj-outils.py` + `Catalogue-Objectif-180.json` | Téléchargement des 180+ outils portables depuis leurs éditeurs officiels |
| `ventoy/ludo-v2/` | Thème de démarrage Ventoy (fond, police, tuiles de sélection) |
| `docs/ANALYSE-MEDICAT.md` | Notes de conception, comparaison avec MediCat USB |

## Ce que ce dépôt ne contient pas

Par respect des licences de chacun, ces fichiers sont à ajouter soi-même :

- **Windows**, ni aucune image Live déjà construite (`.iso`/`.wim`) : propriété Microsoft.
- **Ventoy** : `ventoy-1.1.19-windows.zip`, à télécharger sur le
  [GitHub de Ventoy](https://github.com/ventoy/Ventoy/releases) (GPLv3) et à poser à côté de
  `LudoTechBoot.exe`.
- **Les outils intégrés**, dans `Kit/Outils-portables/` : `7Zip/`, `CrystalDiskInfo/`,
  `ExplorerPP/`, `NotepadPP/`, `Rufus/rufus-4.10p.exe`, `TestDisk/`, `Wimlib/`, `WinDirStat/`.
  Les chemins attendus sont dans `src/LudoTechBoot.cs` (`BuiltInPortables`).
- **Les outils d'atelier** (Sysinternals, NirSoft, etc.) : certains sont gratuits pour un usage
  personnel seulement, voir le champ `scope` du catalogue avant un usage professionnel.
- `LudoWorkshop.exe` et `LudoLauncher.exe` : deux petits programmes compilés dont les sources ne
  sont pas publiées ici.

L'application compile sans ces fichiers, mais `LudoTechBoot.exe --self-test` échoue alors avec
`Missing integrated workshop file`.

## Construire sa clé

1. **Build** : `dotnet build -c Release` (SDK .NET 10, Windows, pour WPF/WebView2).
2. **Outils** : ajouter les fichiers ci-dessus. `python outils/maj-outils.py` met à jour un atelier
   `Portables-Atelier/` déjà installé ; il ne le crée pas (il lui faut un `LudoLauncher.exe`).
3. **Pack** : réunir dans un dossier `LivePack/`, à côté de `LudoTechBoot.exe` et sans sous-dossiers,
   tous les fichiers listés dans `LivePack-3.0.json` (images Live, WinRE, ISO libres, ChromeOS) et les
   deux modules `ventoy_wimboot.img` et `ventoy_vhdboot.img` de Ventoy. Construire les images Live
   Windows avec PhoenixPE, puis mettre leurs tailles et SHA-256 dans `LivePack-3.0.json` : celles du
   dépôt sont les miennes, les vôtres seront refusées sans cette mise à jour.
4. **Clé** : lancer `LudoTechBoot.exe` et préparer une clé USB.

> ⚠️ La préparation de la clé écrase le lecteur choisi : vérifiez le bon lecteur avant de valider.

Les chemins par défaut pointent vers l'installation d'origine
(`D:\Logiciels_SOSINFOLUDO\LUDO TechBoot`) ; pour les changer, définissez les variables
d'environnement `LUDO_TECHBOOT_APP`, `LUDO_TECHBOOT_VENTOY` et `LUDO_TECHBOOT_WIMLIB`.

## Personnaliser pour sa propre marque

- Remplacer `Kit/LUDO-TechBoot.ico`, les images de `Web/` et `ventoy/ludo-v2/` par ses propres visuels.
- `menu/theme_demarrage.py` régénère le thème du menu de démarrage Ventoy à partir de nouvelles
  polices/images.
- `Catalogue-Objectif-180.json` peut être réduit ou complété librement.

## Crédits

Développé par S.O.S INFO LUDO avec l'aide de **Claude** (Anthropic), via Claude Code.

Photo de Boulogne-sur-Mer : Woodwalker, Wikimedia Commons,
[CC BY 3.0](https://creativecommons.org/licenses/by/3.0/), recadrée. Polices Manrope et Unbounded :
SIL Open Font License. WinNTSetup est un logiciel gratuit de JFX, Rufus un logiciel libre (GPLv3) de
Pete Batard : ils sont téléchargés chez l'utilisateur, pas recopiés dans ce dépôt.

## Licence

Code de ce dépôt sous licence **MIT**, voir [`LICENSE`](LICENSE) — qui précise aussi ce qui n'est
pas couvert (Windows, Ventoy, outils tiers téléchargés).

---

<div align="center"><sub>S.O.S INFO LUDO</sub></div>
