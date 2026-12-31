param(
    [string]$Version = ""
)

$ErrorActionPreference = "Stop"

$RootDir = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$AppProj = Join-Path $RootDir "src\QuietShelf.App\QuietShelf.App.csproj"
$PropsPath = Join-Path $RootDir "Directory.Build.props"

if ([string]::IsNullOrWhiteSpace($Version)) {
    [xml]$props = Get-Content $PropsPath
    $Version = $props.Project.PropertyGroup.Version
}

$PublishDir = Join-Path $RootDir "dist\publish\win-x64"
$OutFile = Join-Path $RootDir "dist\QuietShelf_${Version}_x64-setup.exe"
$NsiFile = Join-Path $PSScriptRoot "quietshelf.nsi"

Write-Host "Publishing QuietShelf v$Version (win-x64 self-contained)..."
if (Test-Path $PublishDir) {
    Remove-Item -Recurse -Force $PublishDir
}
New-Item -ItemType Directory -Force -Path (Join-Path $RootDir "dist") | Out-Null

dotnet publish $AppProj `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=false `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -o $PublishDir

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

$makensis = Get-Command makensis -ErrorAction SilentlyContinue
if (-not $makensis) {
    $defaultNsis = "${env:ProgramFiles(x86)}\NSIS\makensis.exe"
    if (Test-Path $defaultNsis) {
        $makensis = $defaultNsis
    } else {
        throw "NSIS makensis.exe was not found. Install NSIS (https://nsis.sourceforge.io/) and re-run."
    }
} else {
    $makensis = $makensis.Source
}

Write-Host "Compiling per-user NSIS installer: $OutFile"
& $makensis `
    "/DAPP_VERSION=$Version" `
    "/DPUBLISH_DIR=$PublishDir" `
    "/DOUT_FILE=$OutFile" `
    $NsiFile

if ($LASTEXITCODE -ne 0) {
    throw "makensis failed with exit code $LASTEXITCODE"
}

Write-Host "Created: $OutFile"
Get-Item $OutFile | Select-Object Name, Length, LastWriteTime
