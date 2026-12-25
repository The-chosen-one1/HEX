# Baut HEX.exe neu. Braucht nur das, was in Windows schon drin ist.
param([string]$Ziel = (Join-Path (Split-Path $PSScriptRoot) 'HEX.exe'))
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$ref = 'WPF\PresentationCore.dll','WPF\PresentationFramework.dll','WPF\WindowsBase.dll','System.Xaml.dll','System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','System.Runtime.dll','System.Runtime.InteropServices.WindowsRuntime.dll' | ForEach-Object { "/r:$fw\$_" }
$ref += 'Windows.Foundation.winmd','Windows.Media.winmd','Windows.Storage.winmd' | ForEach-Object { "/r:$env:WINDIR\System32\WinMetadata\$_" }
$bilder = Get-ChildItem "$PSScriptRoot\logos" -File | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }
& "$fw\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 "/out:$Ziel" "/win32icon:$PSScriptRoot\logos\logo-maske.ico" "/win32manifest:$PSScriptRoot\programm.manifest" "/resource:$PSScriptRoot\Stil.xaml,Stil.xaml" "/resource:$PSScriptRoot\signalrgb\HEX Lila.html,HEX Lila.html" "/resource:$PSScriptRoot\signalrgb\HEX Lila.png,HEX Lila.png" "/resource:$PSScriptRoot\signalrgb\HEX Musik.html,HEX Musik.html" "/resource:$PSScriptRoot\signalrgb\HEX Musik.png,HEX Musik.png" $bilder $ref "$PSScriptRoot\*.cs"
$code = $LASTEXITCODE
# Sparsamer Speicher-Modus fuer den Hintergrund
[IO.File]::WriteAllText("$Ziel.config", '<?xml version="1.0" encoding="utf-8"?><configuration><startup><supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8"/></startup><runtime><gcConcurrent enabled="false"/><GCgen0size value="262144"/><GCConserveMemory value="9"/></runtime></configuration>')
exit $code
