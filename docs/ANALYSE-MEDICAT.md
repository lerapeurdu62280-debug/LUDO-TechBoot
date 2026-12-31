# Analyse de MediCat USB (30/12/2026)

Doc publique et manifeste lus, archive non téléchargée. Rien n'a été démarré ni testé.

## Comment MediCat fonctionne
- Ventoy + partition NTFS, un dossier par catégorie (`Catégorie/Outil/Outil.wim|iso`).
- Mini Windows 10 (pas de Mini Windows 11 en v21.12) : Windows 10 2004 reconstruit avec WinBuilder, retouché avec NTLite.
- Le WIM est chargé en mémoire (`X:`). Les programmes restent sur la clé (`Programs\`, `PortableApps\`), trouvés grâce au fichier marqueur `CDUsb.y`.
- Personnalisation depuis la clé : `System\background.png`, scripts de `System\Startup\`, `Wifi.bat`.
- Contenu figé depuis décembre 2021. Secure Boot non confirmé, le guide de dépannage demande de le désactiver.
- Licences : MediCat reconnaît embarquer des logiciels commerciaux modifiés. Ne reprendre aucun de ses fichiers.

## Comment faire le nôtre
1. `LudoPE.wim` construit avec PhoenixPE (scripts MIT) depuis une ISO Windows officielle. https://github.com/PhoenixPE/PhoenixPE
2. Programmes hors du WIM, sur la clé, avec fichier marqueur et menu Démarrer rempli au lancement.
3. Wi-Fi, pilotes et scripts de démarrage depuis la clé.
4. WinRE officiels et ISO Linux libres à côté.
5. Secure Boot : médias signés avec la chaîne 2023, à tester sur clé physique.
6. Diffuser les scripts de construction, jamais le WIM ni les programmes propriétaires (licence Microsoft). Sysinternals et NirSoft : téléchargés par script, non redistribués.

## Dans TechBoot
Les noms des 4 images Live sont codés en dur (`ExpectedLiveImages`, `LocalImagePackSelfTest`) : à adapter quand les nouveaux WIM existeront.
