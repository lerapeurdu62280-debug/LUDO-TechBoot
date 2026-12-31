# LUDO TechBoot

Outil pour fabriquer sa propre clé USB de technicien, bâtie sur [Ventoy](https://www.ventoy.net/) :
plusieurs vrais Windows Live (10 et 11, construits avec [PhoenixPE](https://github.com/PhoenixPE/PhoenixPE)),
un menu de démarrage personnalisable, et plus de 180 outils portables gratuits ou open-source,
téléchargés depuis leurs sources officielles et rangés par catégorie (disques, réseau, sécurité,
récupération de données, pilotes, maintenance Windows...).

Pensé pour remplacer des compilations comme MediCat USB par quelque chose de plus clair sur ce
qu'il contient vraiment : rien n'est piraté, rien n'est redistribué sans droit.

## Ce dépôt contient

- `src/LudoTechBoot.cs` + `LudoTechBoot.csproj` : l'application WPF/WebView2 qui prépare la clé
  (C#, .NET 10, Windows).
- `Web/` : l'interface de l'application (HTML/CSS/JS, WebView2).
- `menu/LudoMenu.cs` : le menu Démarrer custom lancé dans le Windows Live, et
  `menu/theme_demarrage.py` qui génère le thème du menu de boot Ventoy (police, tuiles de
  sélection, `theme.txt`).
- `marque/accroche-live.py` : injecte le menu Démarrer custom et la marque dans une image Live
  PhoenixPE (via wimlib).
- `marque/essai-vm.py`, `marque/essai-ventoy.py` : banc de test QEMU headless pour valider la
  chaîne complète (menu Ventoy → Windows Live → menu Démarrer) sans toucher à une vraie clé.
- `outils/maj-outils.py` + `Catalogue-Objectif-180.json` : le script et le catalogue qui
  téléchargent les 180+ outils portables depuis leurs éditeurs officiels.
- `ventoy/ludo-v2/` : le thème de démarrage Ventoy (fond, police, tuiles de sélection).
- `docs/ANALYSE-MEDICAT.md` : notes de conception, comparaison avec MediCat USB.

## Ce que ce dépôt NE contient PAS

Par respect des licences de chacun, rien de ceci n'est dans le dépôt (le script le télécharge
pour vous) :
- Windows, ni aucune image Live déjà construite (`.iso`/`.wim`) : propriété Microsoft.
- Ventoy lui-même (`ventoy-*-windows.zip`) : téléchargez la version officielle sur
  [ventoy.net](https://www.ventoy.net/) ou son [GitHub](https://github.com/ventoy/Ventoy/releases).
- Les outils portables (Sysinternals, NirSoft, etc.) : `outils/maj-outils.py` les télécharge
  depuis leurs éditeurs officiels. Certains sont gratuits pour un usage personnel seulement
  (voir le champ `scope` de chaque entrée du catalogue) : à vérifier avant un usage professionnel.

## Construire sa clé

1. Build : `dotnet build -c Release` (nécessite le SDK .NET 10 et Windows, pour WPF/WebView2).
2. Télécharger les outils : `python outils/maj-outils.py` (remplit `Portables-Atelier/`).
3. Récupérer Ventoy officiel et PhoenixPE, construire les images Live Windows avec PhoenixPE.
4. Lancer `LudoTechBoot.exe` et préparer une clé USB (elle écrase la clé choisie : vérifiez le
   lecteur avant de valider).

Les chemins par défaut pointent vers l'installation d'origine
(`D:\Logiciels_SOSINFOLUDO\LUDO TechBoot`) ; pour les changer, définissez les variables
d'environnement `LUDO_TECHBOOT_APP`, `LUDO_TECHBOOT_VENTOY` et `LUDO_TECHBOOT_WIMLIB`.

## Personnaliser pour sa propre marque

- Remplacer `Kit/LUDO-TechBoot.ico`, les images de `Web/` et `ventoy/ludo-v2/` par ses propres
  visuels.
- `menu/theme_demarrage.py` régénère le thème du menu de démarrage Ventoy (police, couleurs,
  tuiles) à partir de nouvelles polices/images.
- `Catalogue-Objectif-180.json` peut être réduit ou complété librement : chaque entrée précise
  sa source et sa licence d'usage.

## Licence

Code de ce dépôt sous licence MIT, voir `LICENSE`. Le fichier `LICENSE` précise aussi ce qui
n'est pas couvert (Windows, Ventoy, outils tiers téléchargés).
