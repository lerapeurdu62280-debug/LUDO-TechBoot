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
| `menu/theme_demarrage.py` | Génère le thème du menu de boot Ventoy (police, tuiles, `theme.txt`) |
| `marque/accroche-live.py` | Injecte le menu Démarrer custom et la marque dans une image Live PhoenixPE (via wimlib) |
| `marque/essai-vm.py`, `marque/essai-ventoy.py` | Banc de test QEMU headless : menu Ventoy → Windows Live → menu Démarrer |
| `outils/maj-outils.py` + `Catalogue-Objectif-180.json` | Téléchargement des 180+ outils portables depuis leurs éditeurs officiels |
| `ventoy/ludo-v2/` | Thème de démarrage Ventoy (fond, police, tuiles de sélection) |
| `docs/ANALYSE-MEDICAT.md` | Notes de conception, comparaison avec MediCat USB |

## Ce que ce dépôt ne contient pas

Par respect des licences de chacun, rien de ceci n'est dans le dépôt : le script le télécharge
pour vous, depuis la source officielle de chaque éditeur.

- **Windows**, ni aucune image Live déjà construite (`.iso`/`.wim`) : propriété Microsoft.
- **Ventoy** lui-même (`ventoy-*-windows.zip`) : à récupérer sur [ventoy.net](https://www.ventoy.net/)
  ou son [GitHub](https://github.com/ventoy/Ventoy/releases) (GPLv3).
- **Les outils portables** (Sysinternals, NirSoft, etc.) : certains sont gratuits pour un usage
  personnel seulement — voir le champ `scope` de chaque entrée du catalogue avant un usage
  professionnel.

## Construire sa clé

1. **Build** : `dotnet build -c Release` (SDK .NET 10, Windows, pour WPF/WebView2).
2. **Outils** : `python outils/maj-outils.py` (remplit `Portables-Atelier/`).
3. **Live** : récupérer Ventoy officiel et PhoenixPE, construire les images Live Windows avec PhoenixPE.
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

## Licence

Code de ce dépôt sous licence **MIT**, voir [`LICENSE`](LICENSE) — qui précise aussi ce qui n'est
pas couvert (Windows, Ventoy, outils tiers téléchargés).

---

<div align="center"><sub>S.O.S INFO LUDO</sub></div>
