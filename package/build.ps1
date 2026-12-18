param(
    [string]$Version
)

$ErrorActionPreference = "Stop"

$InfoFile = "INFO"
$PayloadDir = "payload"

# 1. Read package name and version from INFO (override version if -Version is passed)
if (-not (Test-Path $InfoFile)) {
    Write-Error "Error: '$InfoFile' not found."
}

$InfoContent = Get-Content $InfoFile
$PkgName = ($InfoContent | Select-String '^package=' | Select-Object -First 1) -replace '^package="?([^"\r\n]+)"?.*', '$1'

if (-not [string]::IsNullOrWhiteSpace($Version)) {
    $PkgVer = $Version.Trim()
} else {
    $PkgVer = ($InfoContent | Select-String '^version=' | Select-Object -First 1) -replace '^version="?([^"\r\n]+)"?.*', '$1'
}

if ([string]::IsNullOrWhiteSpace($PkgName) -or [string]::IsNullOrWhiteSpace($PkgVer)) {
    Write-Error "Error: Could not read 'package' or 'version' from '$InfoFile'."
}

# Detect beta suffix (e.g., 0.1.0-beta1 -> INFO version="0.1.0-0001" + beta="yes")
if ($PkgVer -match '^(?i)(\d+\.\d+\.\d+)[-._]?beta(\d*)$') {
    $IsBeta = "yes"
    $BaseVer = $Matches[1]
    $BetaNum = if ([string]::IsNullOrEmpty($Matches[2])) { 1 } else { [int]$Matches[2] }
    $InfoVer = "{0}-{1:D4}" -f $BaseVer, $BetaNum
} else {
    $IsBeta = "no"
    $InfoVer = "$PkgVer-1000"
}

$SpkFile = "$PkgName-$PkgVer.spk"

# 2. Gather Release DLLs into payload/
New-Item -ItemType Directory -Force -Path $PayloadDir | Out-Null
Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $PayloadDir "*.dll")

# only the two plugins' own Release folders: the test projects keep copies of the same DLLs in their bin folders
Get-ChildItem -Path "../src/Emby.Oppo/bin/Release", "../src/Emby.IsoBluray/bin/Release" -Include "Emby.Oppo.dll", "Emby.IsoBluray.dll" -Recurse -File |
    Copy-Item -Destination $PayloadDir -Force

$Dlls = @(Get-ChildItem (Join-Path $PayloadDir "*.dll"))
if ($Dlls.Count -eq 0) {
    Write-Error "Error: No .dll files found in '$PayloadDir/'."
    exit 1
}

Write-Host "Building $SpkFile (beta=$IsBeta, INFO version=$InfoVer) with $($Dlls.Count) DLL(s):" -ForegroundColor Cyan
$Dlls | ForEach-Object { Write-Host "  - $(Join-Path $PayloadDir $_.Name)" }

# 3. Pack package.tgz and .spk in memory (GNU tar format, LF line endings, 0755 scripts)
Remove-Item -Force -ErrorAction SilentlyContinue "package.tgz", $SpkFile
Remove-Item -Recurse -Force -ErrorAction SilentlyContinue  (Join-Path $PayloadDir "ui")
if (Test-Path "ui") {
    Copy-Item -Path "ui" -Destination $PayloadDir -Recurse -Force
}

$PyScript = @"
import io, os, re, tarfile

info_ver = "$InfoVer"
is_beta = "$IsBeta"

with tarfile.open("package.tgz", "w:gz", format=tarfile.GNU_FORMAT) as tgz:
    for root, dirs, files in os.walk("$PayloadDir"):
        dirs.sort()
        for d in dirs:
            full = os.path.join(root, d)
            arc = os.path.relpath(full, "$PayloadDir").replace("\\", "/")
            ti = tgz.gettarinfo(full, arcname=arc)
            ti.mode = 0o755
            tgz.addfile(ti)
        for fn in sorted(files):
            full = os.path.join(root, fn)
            arc = os.path.relpath(full, "$PayloadDir").replace("\\", "/")
            ti = tgz.gettarinfo(full, arcname=arc)
            ti.mode = 0o644
            with open(full, "rb") as f:
                tgz.addfile(ti, f)

items = ["INFO", "package.tgz", "conf", "scripts", "WIZARD_UIFILES", "PACKAGE_ICON.PNG", "PACKAGE_ICON_256.PNG"]

def add_entry(spk, full, arc):
    is_exec = arc.startswith("scripts/") or arc.endswith(".sh")
    is_text = is_exec or arc == "INFO" or arc.startswith("conf/") or arc.startswith("WIZARD_UIFILES/")
    ti = spk.gettarinfo(full, arcname=arc)
    ti.mode = 0o755 if is_exec else 0o644
    if is_text:
        with open(full, "rb") as f:
            data = f.read().replace(b"\r\n", b"\n")
        if arc == "INFO":
            text = data.decode("utf-8")
            text = re.sub(r'(?m)^version=.*$', f'version="{info_ver}"', text)
            text = re.sub(r'(?m)^beta=.*\n?', '', text).rstrip("\n")
            if is_beta == "yes":
                text += '\nbeta="yes"'
            text += "\n"
            data = text.encode("utf-8")
        ti.size = len(data)
        spk.addfile(ti, io.BytesIO(data))
    else:
        with open(full, "rb") as f:
            spk.addfile(ti, f)

with tarfile.open("$SpkFile", "w", format=tarfile.GNU_FORMAT) as spk:
    for item in items:
        if not os.path.exists(item):
            continue
        if os.path.isfile(item):
            add_entry(spk, item, item)
        else:
            for root, _, files in os.walk(item):
                for fn in sorted(files):
                    full = os.path.join(root, fn)
                    arc = full.replace("\\", "/")
                    add_entry(spk, full, arc)
"@

$PyScript | python3 -
if ($LASTEXITCODE -ne 0) {
    Write-Error "Failed to pack $SpkFile via Python."
}

Write-Host "Built $SpkFile successfully." -ForegroundColor Green
