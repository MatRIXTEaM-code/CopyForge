# CopyForge command-line self-test (tests A, B and a loopback version of F from the checklist).
# Run:  powershell -ExecutionPolicy Bypass -File .\selftest.ps1
#       (put it next to cfcopy.exe, or pass -Cfcopy "C:\path\cfcopy.exe")
# It works in %TEMP%\cf_selftest and uses its own APPDATA, so your real history,
# presets and LocalSend certificate are not touched.
# For the LocalSend part, close the LocalSend desktop app first (port 53317).
param(
    [string]$Cfcopy = (Join-Path $PSScriptRoot "cfcopy.exe"),
    [switch]$SkipLocalSend
)

$ErrorActionPreference = "Continue"
if (-not (Test-Path $Cfcopy)) { Write-Host "cfcopy.exe not found at $Cfcopy" -ForegroundColor Red; exit 2 }
$Cfcopy = (Resolve-Path $Cfcopy).Path

$root = Join-Path $env:TEMP "cf_selftest"
if (Test-Path $root) { Remove-Item $root -Recurse -Force }
New-Item -ItemType Directory -Path $root | Out-Null
$env:APPDATA = Join-Path $root "appdata"
New-Item -ItemType Directory -Path $env:APPDATA | Out-Null

$script:pass = 0
$script:fail = 0
$script:last = ""
$script:code = 0

function Run {
    $out = & $Cfcopy @args 2>&1 | Out-String
    $script:code = $LASTEXITCODE
    $script:last = $out
    return $out
}

function Check($name, [bool]$ok, $detail = "") {
    if ($ok) {
        Write-Host ("PASS  " + $name) -ForegroundColor Green
        $script:pass++
    } else {
        Write-Host ("FAIL  " + $name) -ForegroundColor Red
        if ($detail) { Write-Host ("      " + ($detail.ToString().Trim() -replace "`r?`n", "`n      ")) -ForegroundColor DarkYellow }
        $script:fail++
    }
}

Write-Host "CopyForge self-test, using $Cfcopy" -ForegroundColor Cyan
Write-Host ""

# ---- A: startup ----
$o = Run "--help"
Check "A2 help lists the newer commands" (($o -match "lshistory") -and ($o -match "recheck") -and ($o -match "hashmake") -and ($o -match "hashcheck") -and ($o -match "on-conflict")) $o

# ---- B: copy, history, recheck ----
$src = Join-Path $root "src"; $dst = Join-Path $root "dst"
New-Item -ItemType Directory -Path $src | Out-Null
1..3 | ForEach-Object { Set-Content -Path (Join-Path $src "f$_.txt") -Value ("file number $_ " * 50) }
$o = Run "copy" $src "--to" $dst "--quiet"
Check "B3 copy runs and exits 0" ($script:code -eq 0 -and (Test-Path (Join-Path $dst "src\f3.txt"))) $o

$o = Run "history" "1"
Check "B3 history shows the copy" ($o -match "COPY" -and $o -match "3 files") $o

$o = Run "recheck" "1"
Check "B4 recheck says identical" ($o -match "identical" -and $script:code -eq 0) $o

Add-Content -Path (Join-Path $dst "src\f1.txt") -Value "changed"
$o = Run "recheck" "1"
Check "B4 recheck notices a changed file" ($o -match "differ" -and $script:code -eq 1) $o

# ---- B5: hash files (checksum file lives inside the folder it covers) ----
$sum = Join-Path $src "files.sha256"
$o = Run "hashmake" $src "--out" $sum
Check "B5 hashmake writes 3 checksums" ($o -match "Wrote 3 checksum" -and (Test-Path $sum)) $o
$o = Run "hashcheck" $sum
Check "B5 hashcheck passes on untouched files" ($o -match "3 OK" -and $script:code -eq 0) $o
Add-Content -Path (Join-Path $src "f2.txt") -Value "tampered"
$o = Run "hashcheck" $sum
Check "B5 hashcheck catches a changed file" ($o -match "1 mismatched" -and $script:code -eq 1) $o
Remove-Item (Join-Path $src "files.sha256") -Force

# ---- B6: robocopy view ----
$dst2 = Join-Path $root "dst2"
$o = Run "sync" $src "--to" $dst2 "--show-robocopy" "--yes"
Check "B6 robocopy view prints a /MIR command" ($o -match "robocopy" -and $o -match "/MIR") $o
Check "B6 robocopy view changes nothing" (-not (Test-Path $dst2)) "dst2 exists"

# ---- Copy then sync preview (dry run) ----
New-Item -ItemType Directory -Path $dst2 | Out-Null
$o = Run "sync" $src "--to" $dst2 "--dry-run" "--yes"
Check "B7 sync dry run previews and does not copy" ($o -match "PREVIEW" -and -not (Test-Path (Join-Path $dst2 "f1.txt"))) $o

# ---- F (loopback): receive with skip + hash log, then overwrite ----
if (-not $SkipLocalSend) {
    Write-Host ""
    Write-Host "LocalSend loopback (needs port 53317 free)..." -ForegroundColor Cyan
    $rx = Join-Path $root "rx"; $tx = Join-Path $root "tx"
    New-Item -ItemType Directory -Path $rx, $tx | Out-Null
    Set-Content -Path (Join-Path $tx "a.txt") -Value "NEW A"
    Set-Content -Path (Join-Path $tx "b.txt") -Value "NEW B"
    Set-Content -Path (Join-Path $rx "a.txt") -Value "OLD A"

    function Start-Receiver($conflict) {
        $log = Join-Path $root ("rx_" + $conflict + ".log")
        $p = Start-Process -FilePath $Cfcopy -ArgumentList @("localsend", "`"$rx`"", "--pin", "9", "--auto-accept", "--listen", "127.0.0.1", "--on-conflict", $conflict, "--hash-log") `
            -RedirectStandardOutput $log -RedirectStandardError (Join-Path $root ("rx_" + $conflict + ".err")) -PassThru -WindowStyle Hidden
        Start-Sleep -Seconds 5
        return $p
    }

    # skip mode
    $p = Start-Receiver "skip"
    $o = Run "lssend" (Join-Path $tx "a.txt") (Join-Path $tx "b.txt") "--to" "127.0.0.1" "--pin" "9"
    Start-Sleep -Seconds 1
    Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
    $a = (Get-Content (Join-Path $rx "a.txt") -Raw).Trim()
    Check "F18 skip mode keeps the existing file" ($a -eq "OLD A") ("a.txt now says: " + $a + "`n" + $o)
    Check "F16 new file still arrives in skip mode" (Test-Path (Join-Path $rx "b.txt")) $o
    Check "F24 hash log written" (Test-Path (Join-Path $rx "received.sha256")) ""
    if (Test-Path (Join-Path $rx "received.sha256")) {
        $o = Run "hashcheck" (Join-Path $rx "received.sha256")
        Check "F24 hash log verifies" ($o -match "1 OK" -and $script:code -eq 0) $o
    }

    # overwrite mode
    Start-Sleep -Seconds 2
    $p = Start-Receiver "overwrite"
    $o = Run "lssend" (Join-Path $tx "a.txt") "--to" "127.0.0.1" "--pin" "9"
    Start-Sleep -Seconds 1
    Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
    $a = (Get-Content (Join-Path $rx "a.txt") -Raw).Trim()
    Check "F19 overwrite mode replaces the file" ($a -eq "NEW A") ("a.txt now says: " + $a + "`n" + $o)
    Check "F19 overwrite leaves no (1) copy" (-not (Test-Path (Join-Path $rx "a (1).txt"))) ""

    # rename mode
    Start-Sleep -Seconds 2
    $p = Start-Receiver "rename"
    $o = Run "lssend" (Join-Path $tx "a.txt") "--to" "127.0.0.1" "--pin" "9"
    Start-Sleep -Seconds 1
    Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
    Check "F17 rename mode makes 'a (1).txt'" (Test-Path (Join-Path $rx "a (1).txt")) $o

    # browser upload page (v3.22.0+)
    Start-Sleep -Seconds 2
    $webRoot = Join-Path $root "rxweb"; New-Item -ItemType Directory -Path $webRoot | Out-Null
    $log = Join-Path $root "rx_web.log"
    $p = Start-Process -FilePath $Cfcopy -ArgumentList @("localsend", "`"$webRoot`"", "--pin", "9", "--auto-accept", "--listen", "127.0.0.1", "--web") `
        -RedirectStandardOutput $log -RedirectStandardError (Join-Path $root "rx_web.err") -PassThru -WindowStyle Hidden
    Start-Sleep -Seconds 5
    try {
        [System.Net.ServicePointManager]::SecurityProtocol = [System.Net.SecurityProtocolType]::Tls12
        [System.Net.ServicePointManager]::ServerCertificateValidationCallback = { $true }
        $page = (Invoke-WebRequest -UseBasicParsing -Uri "https://127.0.0.1:53317/" -TimeoutSec 10).Content
        Check "G1 browser upload page is served with --web" ($page -match "Send files to" -and $page -match "prepare-upload") $page
    } catch {
        Check "G1 browser upload page is served with --web" $false $_.Exception.Message
    }
    Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
} else {
    Write-Host "LocalSend loopback skipped." -ForegroundColor Yellow
}

Write-Host ""
$colour = "Green"
if ($script:fail -gt 0) { $colour = "Red" }
Write-Host ("Result: {0} passed, {1} failed.  Work folder: {2}" -f $script:pass, $script:fail, $root) -ForegroundColor $colour
Write-Host "Not covered here (needs you at the screen): the History window, preview window, Explorer menu, tray menu, and tests with your phone."
exit $script:fail
