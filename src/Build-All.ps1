param([Parameter(Mandatory=$true)][string]$GameDir)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$bin=Join-Path $root 'bin'
$kit=Join-Path $root 'installer\Steamworks.NET-Standalone_2025.165.0.zip'
$api=Join-Path $root 'installer\moddingapi.v78.windows.zip'
if((Get-FileHash -LiteralPath $kit).Hash -ne '9B86DDA48B257013A350C8FEA87EDF3AB3F6F8FD6A812563FDDEC73FB1189FEE'){throw 'Invalid Steamworks.NET archive'}
if((Get-FileHash -LiteralPath $api).Hash -ne '2215288bdff23f2cd5df4df1af81da09238c67bef4318ea61bc132523d19b4f0'){throw 'Invalid Modding API archive'}
New-Item -Path $bin -ItemType Directory -Force | Out-Null
Expand-Archive -LiteralPath $kit -DestinationPath "$bin\sdk" -Force
Expand-Archive -LiteralPath $api -DestinationPath "$bin\api" -Force
& "$root\Build.ps1" -GameDir $GameDir -ApiDir "$bin\api" -OutDir $bin
& "$root\Lab\Build.ps1" -SdkDirectory "$bin\sdk\Windows-x64" -OutDir $bin
& "$root\tests\Test.ps1"
& "$root\installer\Build-Setup.ps1" -OutDir $bin
$setup="$bin\KnightTogether-1.0.4.0-ModdingAPI-RU-EN.exe"
foreach($file in $setup,"$bin\KnightTogether.dll","$bin\KnightOverlay.exe"){
    $expected=if((Split-Path -Leaf $file) -eq 'KnightOverlay.exe'){'1.0.3.0'}else{'1.0.4.0'}
    if((Get-Item -LiteralPath $file).VersionInfo.FileVersion -ne $expected){throw "Wrong file version for $file"}
    Get-FileHash -LiteralPath $file -Algorithm SHA256 | ForEach-Object {"$($_.Hash)  $(Split-Path -Leaf $_.Path)"}
}
& "$root\tests\Test-Release.ps1" -OutDir $bin
