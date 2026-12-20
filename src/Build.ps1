param([Parameter(Mandatory=$true)][string]$GameDir,[string]$ApiDir,[string]$OutDir=(Join-Path $PSScriptRoot 'bin'),[string]$Driver)
$ErrorActionPreference='Stop'
$managed = Join-Path $GameDir 'hollow_knight_Data\Managed'
if(!$ApiDir){$ApiDir=$managed}
$sdk=dotnet --list-sdks|Select-Object -Last 1
if($sdk -notmatch '^([^ ]+) \[(.+)\]'){throw 'Install .NET SDK 8 or later'}
$compiler=Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$refs=foreach($name in 'mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule','UnityEngine.IMGUIModule','UnityEngine.TextRenderingModule','UnityEngine.Physics2DModule','UnityEngine.PhysicsModule','UnityEngine.AnimationModule','UnityEngine.AudioModule','UnityEngine.InputLegacyModule','UnityEngine.ScreenCaptureModule','UnityEngine.ImageConversionModule','UnityEngine.UIModule','UnityEngine.UI','Unity.InputSystem','Assembly-CSharp-firstpass','TeamCherry.TK2D','TeamCherry.Cinematics','TeamCherry.SharedUtils','PlayMaker','Newtonsoft.Json'){
 if(Test-Path "$managed\$name.dll"){"/reference:$managed\$name.dll"}
}
foreach($dll in "Assembly-CSharp","MMHOOK_Assembly-CSharp","MMHOOK_PlayMaker","MMHOOK_TeamCherry.Cinematics","MonoMod.Utils","MonoMod.RuntimeDetour","Mono.Cecil"){ $refs+="/reference:$ApiDir\$dll.dll" }
New-Item -ItemType Directory -Force $OutDir|Out-Null
if($Driver){$files=@($Driver);$output='KnightTest.dll'}else{$files=(Get-ChildItem $PSScriptRoot -File -Filter '*.cs').FullName;$output='KnightTogether.dll'}
& dotnet $compiler /noconfig /nostdlib /target:library /nologo /deterministic /langversion:10 /optimize+ /utf8output /codepage:65001 "/out:$OutDir\$output" @refs @files
if($LASTEXITCODE){throw 'Build failed'}

