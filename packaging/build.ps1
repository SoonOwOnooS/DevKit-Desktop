param([Parameter(Mandatory)][string]$PackageDirectory)
$ErrorActionPreference = 'Stop'
$dir = (Resolve-Path -LiteralPath $PackageDirectory).Path
$zip = Join-Path $dir 'DevKit-Windows-x64.zip'
$exe = Join-Path $dir 'DevKit-Windows-x64.exe'
$source = Join-Path $PSScriptRoot 'Launcher.cs'
$icon = Join-Path $PSScriptRoot '..\app\desktop\DevKit.ico'
$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash.ToLowerInvariant()
if (-not (Get-Content -LiteralPath $source -Raw -Encoding UTF8).Contains('PackageHash = "' + $hash + '"')) {
    throw 'Verify the ZIP and update PackageHash in Launcher.cs before building.'
}
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll "/win32icon:$icon" "/resource:$zip,DevKitPackage" "/out:$exe" $source
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
Get-FileHash -Algorithm SHA256 -LiteralPath $exe,$zip |
    ForEach-Object { $_.Hash.ToLowerInvariant() + '  ' + (Split-Path $_.Path -Leaf) } |
    Set-Content -Encoding Ascii -LiteralPath (Join-Path $dir 'SHA256SUMS.txt')
