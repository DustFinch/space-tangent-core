# SPDX-License-Identifier: GPL-2.0-or-later
param(
    [Parameter(Mandatory)][string]$Library,
    [Parameter(Mandatory)][string]$De440
)
$ErrorActionPreference = 'Stop'
$libraryPath = (Resolve-Path -LiteralPath $Library).Path
$model = (Resolve-Path -LiteralPath $De440).Path
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
$install = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$install) { throw 'Install Visual C++ x64 build tools.' }
Import-Module (Join-Path $install 'Common7/Tools/Microsoft.VisualStudio.DevShell.dll')
Enter-VsDevShell -VsInstallPath $install -SkipAutomaticLocation -DevCmdArguments '-arch=x64 -host_arch=x64'
$build = Join-Path $root 'tests/native/bin/x64'
New-Item -ItemType Directory -Force -Path $build | Out-Null
Push-Location $build
try {
    & cl.exe /nologo /std:c17 /W4 /I "$root/include" "$root/tests/native/smoke.c" /Fe:smoke.exe
    if ($LASTEXITCODE) { throw 'Failed to build the C ABI test.' }
    & ./smoke.exe $libraryPath $model
    if ($LASTEXITCODE) { throw 'Native ABI check failed.' }
}
finally { Pop-Location }
