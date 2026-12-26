# Runs the tests and builds dist\GamepadOverhaul.dll against your own copy of the game. Needs Nuclear Option with BepInEx 5.
param([string]$Game = "${env:ProgramFiles(x86)}\Steam\steamapps\common\Nuclear Option")
$ErrorActionPreference = "Stop"
$managed = "$Game\NuclearOption_Data\Managed"
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
New-Item -ItemType Directory -Force "$PSScriptRoot\dist" | Out-Null
& $csc /nologo "/out:$PSScriptRoot\dist\Tests.exe" "$PSScriptRoot\src\Logic.cs" "$PSScriptRoot\tests\Tests.cs"
if ($LASTEXITCODE) { throw "Test build failed" }
& "$PSScriptRoot\dist\Tests.exe"
if ($LASTEXITCODE) { throw "Tests failed" }
$refs = @('mscorlib', 'netstandard', 'System', 'System.Core', 'UnityEngine', 'UnityEngine.CoreModule', 'UnityEngine.UI', 'UnityEngine.UIModule',
    'UnityEngine.InputLegacyModule', 'UnityEngine.TextRenderingModule', 'Unity.TextMeshPro', 'Assembly-CSharp', 'Assembly-CSharp-firstpass', 'Mirage', 'Rewired_Core', 'com.rlabrecque.steamworks.net' |
    ForEach-Object { "$managed\$_.dll" }) + "$Game\BepInEx\core\BepInEx.dll", "$Game\BepInEx\core\0Harmony.dll"
& $csc /nologo /noconfig /nostdlib+ /target:library /optimize+ /nowarn:1701,1702 "/out:$PSScriptRoot\dist\GamepadOverhaul.dll" ($refs | ForEach-Object { "/reference:$_" }) "$PSScriptRoot\src\*.cs"
if ($LASTEXITCODE) { throw "Build failed" }
"built dist\GamepadOverhaul.dll"
