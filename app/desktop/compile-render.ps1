param([string]$Target, [switch]$Feedback)
if (!$Target) {
    $file=if($Feedback){'DevKitFeedback2.dll'}else{'DevKitRender48.dll'}
    $Target=Join-Path $PSScriptRoot "..\..\$file"
}
$ErrorActionPreference='Stop'
$vs=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$cl=(& $vs -products * -find 'VC\Tools\MSVC\**\bin\Hostx64\x64\cl.exe'|Select-Object -First 1)
$vc=(Resolve-Path (Join-Path (Split-Path -Parent $cl) '..\..\..')).Path
$kits=(Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots').KitsRoot10
$ver=(Get-ChildItem -Path "$kits\Include\*\um\d3d11.h"|Sort-Object FullName -Descending|Select-Object -First 1).Directory.Parent.Name
$inc=@("$vc\include","$kits\Include\$ver\ucrt","$kits\Include\$ver\um","$kits\Include\$ver\shared","$kits\Include\$ver\winrt")|ForEach-Object{"/I$_"}
$libs=@("$vc\lib\x64","$kits\Lib\$ver\um\x64","$kits\Lib\$ver\ucrt\x64")|ForEach-Object{"/LIBPATH:$_"}
$obj=Join-Path ([System.IO.Path]::GetTempPath()) ('DevKitRender-' + [Guid]::NewGuid().ToString('N'))
$source=if($Feedback){'Feedback.cpp'}else{'Render.cpp'}
[string[]]$link=if($Feedback){'xaudio2.lib'}else{'d3d11.lib','d3dcompiler.lib'}
& $cl /nologo /O2 /EHsc /std:c++17 /MT /LD /utf-8 @inc "$PSScriptRoot\$source" "/Fo$obj.obj" /link @libs @link "/OUT:$Target" "/IMPLIB:$obj.lib"
if($LASTEXITCODE){throw "Native build failed for $source."}
foreach($ext in @('obj','lib','exp')){if(Test-Path -LiteralPath "$obj.$ext"){Remove-Item -LiteralPath "$obj.$ext"}}
