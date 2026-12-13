# PartDrop — build the PortableApps.com package (.paf.exe).
#
# This is a thin per-project wrapper. It holds no PAF build logic of
# its own: it fetches the shared DevTools build
# (portableapps/tools/build-paf.ps1 + check-package.py +
# tools-manifest.json) at the commit pinned in
# packaging/portableapps.json, verifies every fetched file against
# its recorded size and SHA-256, downloads the pinned
# PortableApps.com Installer and Launcher packages (also hash-pinned),
# stages this repo's package tree (packaging/paf/PartDropPortable)
# with the payload, and invokes the shared build. The shared build
# runs the release-mode preflight, generates the launcher, brands a
# copy of the installer in the builder slot, runs the wizard with a
# time cap, normalizes the output name, and runs the read-back check.
#
# Usage:
#   pwsh -File packaging/build-paf.ps1 -PayloadDir dist/payload `
#       -Version 0.2.2 [-OutputDir dist]
#
# -Version stamps the staged appinfo.ini (DisplayVersion = the
# version, PackageVersion = the version padded to 4 parts), so the
# shipped version cannot drift from the release version.
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)] [string] $PayloadDir,
    [Parameter(Mandatory = $true)] [string] $Version,
    [string] $OutputDir = "dist"
)

$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot

if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Expected a stable X.Y.Z version; got $Version" }
$parts = @($Version.Split('.'))
while ($parts.Count -lt 4) { $parts += "0" }
$PackageVersion = ($parts[0..3] -join '.')

$payloadPath = Join-Path $repo $PayloadDir
if (-not (Test-Path (Join-Path $payloadPath "PartDrop.exe"))) {
    throw "Payload '$payloadPath' has no PartDrop.exe at its root - publish the app first."
}

$pins = Get-Content -Raw (Join-Path $repo "packaging/portableapps.json") | ConvertFrom-Json
$toolsCache = Join-Path $repo "packaging/.tools"
New-Item -ItemType Directory -Force $toolsCache | Out-Null

function Get-PinnedFile([string] $Url, [string] $Dest, [long] $Size, [string] $Sha256, [string] $Label) {
    if (Test-Path $Dest) {
        $ok = ((Get-Item $Dest).Length -eq $Size) -and
              ((Get-FileHash $Dest -Algorithm SHA256).Hash.ToLower() -eq $Sha256)
        if ($ok) { Write-Host "Pin OK (cached): $Label"; return }
        Remove-Item -LiteralPath $Dest -Force
    }
    Write-Host "Downloading $Label ..."
    $curl = Get-Command curl.exe -ErrorAction SilentlyContinue
    if ($curl) {
        & curl.exe -L --fail --retry 3 -o $Dest $Url
        if ($LASTEXITCODE -ne 0) { throw "Download failed for $Label ($Url)" }
    } else {
        Invoke-WebRequest -Uri $Url -OutFile $Dest
    }
    if ((Get-Item $Dest).Length -ne $Size) { throw "Size mismatch for ${Label}: got $((Get-Item $Dest).Length), pin says $Size" }
    $hash = (Get-FileHash $Dest -Algorithm SHA256).Hash.ToLower()
    if ($hash -ne $Sha256) { throw "SHA-256 mismatch for ${Label}: got $hash, pin says $Sha256" }
    Write-Host "Pin OK: $Label"
}

# --- Shared DevTools PAF tools, fetched at the pinned commit -------
$sharedDir = Join-Path $toolsCache "paf-tools"
New-Item -ItemType Directory -Force $sharedDir | Out-Null
$commit = $pins.devtools_paf_tools.commit
foreach ($name in @("build-paf.ps1", "check-package.py", "tools-manifest.json")) {
    $pin = $pins.devtools_paf_tools.files.$name
    Get-PinnedFile "https://raw.githubusercontent.com/SeanShaffer88/DevTools/$commit/portableapps/tools/$name" `
        (Join-Path $sharedDir $name) $pin.size $pin.sha256 "DevTools portableapps/tools/$name"
}

# --- Pinned PortableApps.com packages ------------------------------
$installerPkg = Join-Path $toolsCache $pins.portableapps_installer.asset
Get-PinnedFile $pins.portableapps_installer.url $installerPkg `
    $pins.portableapps_installer.size $pins.portableapps_installer.sha256 "PortableApps.com Installer $($pins.portableapps_installer.version)"
$launcherPkg = Join-Path $toolsCache $pins.portableapps_launcher.asset
Get-PinnedFile $pins.portableapps_launcher.url $launcherPkg `
    $pins.portableapps_launcher.size $pins.portableapps_launcher.sha256 "PortableApps.com Launcher $($pins.portableapps_launcher.version)"

# --- Extract the packages with 7-Zip -------------------------------
$sevenZip = (Get-Command "7z.exe" -ErrorAction SilentlyContinue).Source
if (-not $sevenZip -and (Test-Path "C:\Program Files\7-Zip\7z.exe")) { $sevenZip = "C:\Program Files\7-Zip\7z.exe" }
if (-not $sevenZip) { throw "7-Zip (7z.exe) not found - needed to extract the PortableApps.com packages." }

function Expand-Package([string] $Pkg, [string] $Dir, [string] $ExeName) {
    if (Test-Path $Dir) { Remove-Item -Recurse -Force $Dir }
    New-Item -ItemType Directory -Force $Dir | Out-Null
    & $sevenZip x -y "-o$Dir" $Pkg | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "7-Zip could not extract $Pkg (exit $LASTEXITCODE)" }
    $exe = Get-ChildItem -LiteralPath $Dir -Recurse -Filter $ExeName | Select-Object -First 1
    if (-not $exe) { throw "$ExeName not found inside $Pkg" }
    return $exe.Directory.FullName
}

$installerDir = Expand-Package $installerPkg (Join-Path $toolsCache "installer") "PortableApps.comInstaller.exe"
$launcherDir  = Expand-Package $launcherPkg  (Join-Path $toolsCache "launcher")  "PortableApps.comLauncherGenerator.exe"

# --- Stage the package tree with the payload -----------------------
$stage = Join-Path ([System.IO.Path]::GetTempPath()) ("partdrop-paf-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force $stage | Out-Null
try {
    $tree = Join-Path $stage "PartDropPortable"
    Copy-Item -Recurse (Join-Path $repo "packaging/paf/PartDropPortable") $tree
    Get-ChildItem -LiteralPath $tree -Recurse -Filter ".gitkeep" | Remove-Item -Force
    $appDir = Join-Path $tree "App\PartDrop"
    New-Item -ItemType Directory -Force $appDir | Out-Null
    Copy-Item (Join-Path $payloadPath "*") $appDir -Recurse -Force

    # Keep a banner copy OUTSIDE the package tree and pass it to the
    # shared build with -Banner. The installer wizard deletes
    # tree-side bitmaps before it compiles (DevTools portableapps
    # docs/21 trap 1, docs/24 class 1), so the shared build's in-tree
    # default banner path no longer exists when its read-back check
    # hashes the source banner, and the check fails on a good build.
    # The out-of-tree copy survives the build, so the read-back can
    # compare the compiled banner against it. The in-tree copy stays:
    # the preflight expects the tree to carry it.
    $bannerInTree = Join-Path $tree "Other\Source\PortableApps.comInstaller.bmp"
    if (-not (Test-Path $bannerInTree)) { throw "Custom banner missing from the package tree: $bannerInTree" }
    $bannerCopy = Join-Path $stage "PortableApps.comInstaller.bmp"
    Copy-Item $bannerInTree $bannerCopy -Force

    # Stamp the staged appinfo.ini with the release version.
    $appinfo = Join-Path $tree "App\AppInfo\appinfo.ini"
    $text = Get-Content -Raw $appinfo
    $text = $text -replace '(?m)^PackageVersion=.*$', "PackageVersion=$PackageVersion"
    $text = $text -replace '(?m)^DisplayVersion=.*$', "DisplayVersion=$Version"
    Set-Content -LiteralPath $appinfo -Value $text -Encoding ascii -NoNewline

    # --- Run the shared build --------------------------------------
    $python = (Get-Command python -ErrorAction SilentlyContinue).Source
    if (-not $python) { $python = (Get-Command py -ErrorAction SilentlyContinue).Source }
    if (-not $python) { throw "Python not found - the shared preflight needs it." }

    & (Join-Path $sharedDir "build-paf.ps1") -PackageDir $tree -InstallerDir $installerDir `
        -LauncherGeneratorDir $launcherDir -SevenZip $sevenZip -Python $python `
        -Banner $bannerCopy
    if ($LASTEXITCODE -ne 0) { throw "The shared PAF build failed (exit $LASTEXITCODE)" }

    $built = Join-Path $stage "PartDropPortable_$Version.paf.exe"
    if (-not (Test-Path $built)) { throw "Built package not found: $built" }
    $outDirPath = Join-Path $repo $OutputDir
    New-Item -ItemType Directory -Force $outDirPath | Out-Null
    Copy-Item $built (Join-Path $outDirPath "PartDropPortable_$Version.paf.exe") -Force
    Write-Host "Packed PartDropPortable_$Version.paf.exe (PackageVersion $PackageVersion)"
}
finally {
    Remove-Item -Recurse -Force $stage -ErrorAction SilentlyContinue
}
