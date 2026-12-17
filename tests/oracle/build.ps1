# Builds the C++ reference library for the comparison tests with Visual Studio's own CMake.
param([string]$Clipper2Dir = "$PSScriptRoot/../../_ref/clipper2-cpp", [string]$OldDir = "$PSScriptRoot/../../_ref/clipper2-old")

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$cmake = (Get-Command cmake -ErrorAction Ignore)?.Source

if (-not $cmake) {
    $vswhere = "${env:ProgramFiles(x86)}/Microsoft Visual Studio/Installer/vswhere.exe"
    $vs = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    $cmake = "$vs/Common7/IDE/CommonExtensions/Microsoft/CMake/CMake/bin/cmake.exe"
}

$source = (Resolve-Path $Clipper2Dir).Path -replace '\\', '/'
$old = (Test-Path $OldDir) ? ((Resolve-Path $OldDir).Path -replace '\\', '/') : ''
$build = "$root/artifacts/oracle/build"
$bin = "$root/artifacts/oracle/bin" -replace '\\', '/'
& $cmake -S $PSScriptRoot -B $build -A x64 "-DCLIPPER2_DIR=$source" "-DCLIPPER2_OLD_DIR=$old" "-DCMAKE_RUNTIME_OUTPUT_DIRECTORY_RELEASE=$bin"
if ($LASTEXITCODE) { exit $LASTEXITCODE }
& $cmake --build $build --config Release
exit $LASTEXITCODE
