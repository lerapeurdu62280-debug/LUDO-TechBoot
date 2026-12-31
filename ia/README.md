# Assistant IA

Un assistant de dépannage qui tourne dans le Windows Live de la clé, **sans Internet**, avec un
modèle local. Claude est facultatif : il donne un second avis, avec **ton propre compte**.

![Sauvegarde client](../docs/images/assistant.png)

## Ce qu'il fait

- Analyse le PC et explique les alertes ; fiches écrites à la main pour les pannes courantes.
- **Sauvegarder** : Bureau, Documents, Images, Vidéos, Musique, Téléchargements, OneDrive et favoris
  vers un autre disque, chaque fichier relu et comparé. Jamais sur le disque du client, rien d'écrasé.
  Les mots de passe, les e-mails rangés dans AppData et les programmes ne sont pas copiés.
- **Journaux** : erreurs disque, arrêts brutaux et écrans bleus du Windows en panne, commentés par l'IA.
- **Pilotes** : export (DISM) avant réinstallation.
- **Fiche client** : PDF à ton nom, enregistré dans `Rapports` sur la clé.
- **Vérification de fin d'installation** (`Verifier.cmd`, depuis le Windows installé).

Le modèle est petit : il peut se tromper. Il n'exécute aucune commande.

## Installer sur la clé

1. Compiler : `powershell -ExecutionPolicy Bypass -File menu\construire.ps1` (Windows, Python avec
   Pillow). Le résultat est dans `menu\sortie`.
2. Créer un dossier `IA` à la racine de la clé, et y mettre :

```
IA\LudoIA.exe                     menu\sortie\LudoIA.exe
IA\marque\fond.jpg, logo.png      menu\sortie
IA\marque\polices\*.ttf           menu\sortie\polices
IA\marque\entreprise.txt          ton en-tête (voir marque\entreprise.exemple.txt)
IA\llama\                         llama.cpp pour Windows x64 (CPU), avec les DLL Visual C++
IA\<modele>.gguf                  un modèle GGUF, par exemple Qwen3.5-4B en Q4_K_M
IA\Verifier.ps1, Verifier.cmd, Relier-Claude.cmd      ce dossier
```

llama.cpp : [releases officielles](https://github.com/ggml-org/llama.cpp/releases). Prévoir 8 Go de
RAM sur le PC dépanné. Reconstruire le menu de la clé avec LUDO TechBoot ajoute l'entrée
« Assistant IA » en tête du menu de démarrage (il faut l'image `LUDO-Live-11.iso`).

## Relier Claude (facultatif)

1. Copier `claude.exe` (Claude Code, [installation officielle](https://code.claude.com/docs/en/setup))
   dans `IA\`. Il n'est pas redistribué ici.
2. Lancer `IA\Relier-Claude.cmd` et coller **au choix** :
   - avec un abonnement Claude : le jeton donné par `claude setup-token` ;
   - sans abonnement : une clé API (`sk-ant-api…`), facturée à la consommation.
3. Choisir une phrase secrète. Le jeton ou la clé est chiffré dans `IA\claude-jeton.dat` et la phrase
   est demandée à chaque utilisation.

Chacun relie **son** compte. Ne prête pas une clé USB reliée. Si tu la perds, révoque le jeton ou la
clé depuis ton compte Anthropic. Claude ne reçoit que la discussion ou les résultats affichés, donc
des informations sur le PC du client : préviens-le.
