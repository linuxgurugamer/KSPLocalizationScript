# Windows PowerShell 5.1 or later; no Python required.
[CmdletBinding()]
param(
    [ValidateSet('win-x64','win-arm64','linux-x64','linux-arm64','osx-x64','osx-arm64')]
    [string]$Rid = 'win-x64',
    [string]$Output
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$parent = Split-Path -Parent $root
if (-not $Output) { $Output = Join-Path $parent 'ReleaseDir' }
$Output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
$temp = Join-Path ([IO.Path]::GetTempPath()) ('KSPLocalizer-' + [Guid]::NewGuid().ToString('N'))
function Assert-Files([string]$Directory, [string[]]$Names) {
    foreach ($name in $Names) {
        if (-not (Test-Path -LiteralPath (Join-Path $Directory $name) -PathType Leaf)) {
            throw "Missing published dependency: $name in $Directory"
        }
    }
}
function Publish-Project([string]$Project, [string]$Stage) {
    & dotnet publish $Project -c Release -r $Rid --self-contained false '-p:SkipLegacyRelease=true' '-p:RunLegacyRelease=false' -o $Stage
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE): $Project" }
}
function Merge-Tree([string]$Source, [string]$Destination) {
    New-Item -ItemType Directory -Path $Destination -Force | Out-Null
    foreach ($item in Get-ChildItem -LiteralPath $Source -Force) {
        $target = Join-Path $Destination $item.Name
        if ($item.PSIsContainer) { Merge-Tree $item.FullName $target }
        else { Copy-Item -LiteralPath $item.FullName -Destination $target -Force }
    }
}
$extension = if ($Rid.StartsWith('win-')) { '.exe' } else { '' }
$nativeExtension = if ($Rid.StartsWith('win-')) { '.dll' } elseif ($Rid.StartsWith('osx-')) { '.dylib' } else { '.so' }
$cliFiles = @("KSPLocalizer$extension", 'KSPLocalizer.dll', 'KSPLocalizer.deps.json', 'KSPLocalizer.runtimeconfig.json')
$guiFiles = @("KSPLocalizer.GUI$extension", 'KSPLocalizer.GUI.dll', 'KSPLocalizer.GUI.deps.json', 'KSPLocalizer.GUI.runtimeconfig.json', 'KSPLocalizer.Core.dll', 'Avalonia.Base.dll', 'Avalonia.Desktop.dll', 'SkiaSharp.dll', 'HarfBuzzSharp.dll', 'Rules/UnityIMGUI.ini', 'BuildHost-netcore/Microsoft.CodeAnalysis.Workspaces.MSBuild.BuildHost.dll', "libSkiaSharp$nativeExtension", "libHarfBuzzSharp$nativeExtension")
try {
    $cli = Join-Path $temp 'cli'
    $gui = Join-Path $temp 'gui'
    New-Item -ItemType Directory -Path $temp | Out-Null
    Publish-Project (Join-Path $root 'KSPLocalizer.csproj') $cli
    Publish-Project (Join-Path $parent 'KSPLocalizer.GUI/KSPLocalizer.GUI.csproj') $gui
    Assert-Files $cli $cliFiles
    Assert-Files $gui $guiFiles
    foreach ($file in Get-ChildItem -LiteralPath $gui -File -Recurse -Force) {
        $relative = $file.FullName.Substring($gui.Length + 1)
        $other = Join-Path $cli $relative
        if (Test-Path -LiteralPath $other) {
            if (-not (Test-Path -LiteralPath $other -PathType Leaf) -or
                (Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $other).Hash) {
                throw "Conflicting published files: $relative"
            }
        }
    }
    Merge-Tree $gui $cli
    foreach ($name in @('README.md','USER_GUIDE.md','GUI_USER_GUIDE.md','CHANGELOG.md','RELEASE_CHECKLIST.md')) {
        Copy-Item -LiteralPath (Join-Path $root $name) -Destination (Join-Path $cli $name) -Force
    }
    foreach ($name in @('localization.ini','License.md','localizer.cmd','localizer.sh')) {
        foreach ($folder in @((Join-Path $root 'Files'), (Join-Path $parent 'Files'), $root)) {
            $source = Join-Path $folder $name
            if (Test-Path -LiteralPath $source -PathType Leaf) {
                Copy-Item -LiteralPath $source -Destination (Join-Path $cli $name) -Force
                break
            }
        }
    }
    Assert-Files $cli ($cliFiles + $guiFiles)
    Merge-Tree $cli $Output
    Assert-Files $Output ($cliFiles + $guiFiles)
    Write-Host "Published CLI and GUI to $Output"
} catch {
    [Console]::Error.WriteLine($_.ToString())
    exit 1
} finally {
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force -ErrorAction SilentlyContinue }
}
