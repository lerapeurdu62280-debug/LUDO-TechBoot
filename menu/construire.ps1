# Compile LudoMenu.exe et rassemble ce qu'il lui faut dans .\sortie (aucune installation requise).
#   .\construire.ps1
$ErrorActionPreference = 'Stop'
$ici = $PSScriptRoot
$marque = Join-Path $ici '..\marque'
$sortie = Join-Path $ici 'sortie'
$net = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Force "$sortie\polices" | Out-Null

# Icône du bouton Démarrer : le logo à la place de celui de Windows.
python -E -P -c "import sys; from PIL import Image; l=Image.open(sys.argv[1]).convert('RGBA'); l=l.crop(l.getbbox()); c=max(l.size); f=Image.new('RGBA',(c,c)); f.paste(l,((c-l.width)//2,(c-l.height)//2)); f.resize((256,256),Image.LANCZOS).save(sys.argv[2], sizes=[(16,16),(20,20),(24,24),(32,32),(40,40),(48,48),(64,64)])" "$marque\logo.png" "$sortie\demarrer.ico"
if ($LASTEXITCODE) { throw 'Icône en échec' }

$refs = "$net\WPF\PresentationFramework.dll", "$net\WPF\PresentationCore.dll", "$net\WPF\WindowsBase.dll", "$net\System.Xaml.dll", "$net\System.Core.dll"
& "$net\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /utf8output /codepage:65001 "/out:$sortie\LudoMenu.exe" ($refs | % { "/r:$_" }) "$ici\LudoMenu.cs"
if ($LASTEXITCODE) { throw 'Compilation en échec' }

# Assistant IA : posé sur la clé (dossier IA), pas dans les images Windows.
& "$net\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /utf8output /codepage:65001 "/win32icon:$sortie\demarrer.ico" "/out:$sortie\LudoIA.exe" (($refs + "$net\System.Management.dll") | % { "/r:$_" }) "$ici\LudoIA.cs" "$ici\Intervention.cs" "$ici\InterventionVue.cs"
if ($LASTEXITCODE) { throw 'Compilation de l''assistant en échec' }

Copy-Item "$marque\live\fond.jpg", "$marque\logo.png" $sortie
Copy-Item "$ici\police*.ttf" "$sortie\polices"

Get-ChildItem $sortie -Recurse -File | % { '{0,8:N0} o  {1}' -f $_.Length, $_.Name }
