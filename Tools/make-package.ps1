# Makes the zip for a release: powershell -File Tools\make-package.ps1 -Version 1.0.0 [-Out folder]
# Needs a Viewer folder (see README.md). Nothing from the game goes in: the program copies that from each player's own game.
param([Parameter(Mandatory)][string]$Version, [string]$Out = "$PSScriptRoot\..\package")
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot\..").Path
$new = "$Out\CSL-Panel-Viewer"
if (Test-Path $new) { throw "$new is there already. Move it away first." }
New-Item -ItemType Directory -Force $new | Out-Null
$Out = (Resolve-Path $Out).Path; $new = "$Out\CSL-Panel-Viewer"

dotnet publish "$root\Tools\Launcher" -nologo -v:q -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:Version=$Version -o "$Out\launcher"
if ($LASTEXITCODE) { throw 'The launcher does not build.' }
Copy-Item "$Out\launcher\CSL Panel Viewer.exe", "$root\README.md", "$root\LICENSE" $new

# only files that git knows, so no build output, settings or own mods
Push-Location $root
try { $files = git ls-files Scenarios Tools/PanelReader } finally { Pop-Location }
foreach ($f in $files) { New-Item -ItemType Directory -Force (Split-Path "$new\$f") | Out-Null; Copy-Item "$root\$f" "$new\$f" }

# the viewer, without what comes from the game (the same list as fromGame in Tools/Launcher/GameSetup.cs)
$fromGame = 'ColossalManaged.dll', 'ICities.dll', 'UnityEngine.dll', 'UnityEngine.Networking.dll', 'UnityEngine.UI.dll', 'mscorlib.dll', 'System.dll', 'System.Core.dll',
    'System.Xml.dll', 'System.Configuration.dll', 'System.Security.dll', 'Mono.Posix.dll', 'Mono.Security.dll'
New-Item -ItemType Directory "$new\Viewer" | Out-Null
Copy-Item "$root\Viewer\Viewer.exe" "$new\Viewer"
Copy-Item "$root\Viewer\Viewer_Data" "$new\Viewer" -Recurse
Copy-Item "$root\Assets\Plugins\Harmony\LICENSE.txt" "$new\Viewer\Harmony-LICENSE.txt"
Remove-Item "$new\Viewer\Viewer_Data\Mono" -Recurse
Remove-Item "$new\Viewer\Viewer_Data\Resources\unity default resources"
Get-ChildItem "$new\Viewer" -Recurse -File | Where-Object { $fromGame -contains $_.Name -or $_.Extension -in '.log', '.pdb', '.mdb' } | Remove-Item

# empty places for the two fonts; the program fills them
$assets = "$new\Viewer\Viewer_Data\resources.assets"
$latin = [Text.Encoding]::GetEncoding(28591)
$text = $latin.GetString([IO.File]::ReadAllBytes($assets))
foreach ($name in 'OpenSans-Regular', 'OpenSans-Semibold') {
    if ($text.Contains("CSL-FONT:$name`n")) { continue }
    $ttf = "$root\GameUI\fonts\$name.ttf"
    if (-not (Test-Path $ttf)) { throw "Start the program once first: it reads the fonts that have to be taken out of the viewer." }
    $font = $latin.GetString([IO.File]::ReadAllBytes($ttf))
    $at = $text.IndexOf($font, [StringComparison]::Ordinal)
    if ($at -lt 0) { throw "The font $name is not in the viewer. Build it with the fonts, see README.md." }
    $text = $text.Remove($at, $font.Length).Insert($at, "CSL-FONT:$name`n".PadRight($font.Length, [char]0))
}
[IO.File]::WriteAllBytes($assets, $latin.GetBytes($text))

$zip = "$Out\CSL-Panel-Viewer-$Version.zip"
Compress-Archive $new $zip -Force
"Made $zip"
