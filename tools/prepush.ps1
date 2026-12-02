# Copyright (c) 2026 H.P. Gansevoort. All rights reserved.
# Licensed under the MIT License. See LICENSE file in the project root for full license information.
#
# Everything CI judges, before the push instead of after it.
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/prepush.ps1
#   ... -SkipCoverage      the eleven measured suites + gate take ~10 min; skip only for a docs-only change
#                          (the wiki suite and the WPF suite run either way)
#
# Why this file exists: the checks were being run one at a time and from memory, so the one that had never
# been run locally -- the docfx site the Pages workflow builds -- was the one that broke. A list that must be
# remembered is only as good as the memory of whoever remembers it.
#
# WHAT THIS SCRIPT CANNOT SEE, on a Windows box:
#   * The CI and Pages workflows run on ubuntu-latest. Anything conditioned on a non-Windows host --
#     EnableWindowsTargeting above all -- is INERT here and live there, so a change to any TargetFramework, to a
#     csproj property, or to docs/docfx.json shows nothing in this script. A Linux container does see it: run the
#     steps of ci.yml and pages.yml in mcr.microsoft.com/dotnet/sdk:10.0-noble (CLAUDE.md, "The ubuntu half runs
#     locally in docker") before the push. Do not push a probe to find out -- one push per finished strand.
#   * The MAUI projects (no workload on this box) and anything the workload would resolve. The windows-heads job of
#     ci.yml builds them on every push; their suite runs below through the coverage gate.

[CmdletBinding()]
param(
    [switch]$SkipCoverage,
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $repoRoot

$failures = [System.Collections.Generic.List[string]]::new()

function Step {
    param([string]$Name, [scriptblock]$Body)
    Write-Host ""
    Write-Host "==> $Name" -ForegroundColor Cyan
    try {
        & $Body
    } catch {
        $failures.Add("$Name -- $($_.Exception.Message)")
        Write-Host "    FAILED: $($_.Exception.Message)" -ForegroundColor Red
    }
}

# The workflows install the 10.0 SDK, so a build here that warns on the runner must warn here too. A box with a newer SDK
# beside it picks the newer one (the highest installed, no global.json) and its compiler reads nullability differently: a
# build that was 0 warnings here gave 6 on the runner. When a 10.0 SDK is installed the builds below run through its host
# (`dotnet <sdk>\dotnet.dll build ...`); without one the default SDK builds, as before.
[string[]]$CiSdkHost = @(& dotnet --list-sdks 2>$null | ForEach-Object {
        if ($_ -match '^(10\.0\.\d+)\S* \[(.+)\]$') { [pscustomobject]@{ Version = [version]$Matches[1]; Dll = Join-Path (Join-Path $Matches[2] $Matches[1]) "dotnet.dll" } }
    } | Sort-Object Version -Descending | Select-Object -First 1 | ForEach-Object { $_.Dll })

# -Rebuild builds the way a fresh checkout does: every project is built, so every package is packed and compared with the
# release before it (Directory.Build.props, PackageValidationBaselineVersion). An incremental build over a warm tree skips
# the pack of a project whose output is up to date, so a break of the public surface (CP0001 for a type that is gone, say)
# passes it and shows only on the runner. Use it for everything that packs.
function Assert-CleanBuild {
    param([string]$Project, [switch]$Rebuild)
    [string[]]$targets = if ($Rebuild) { "-t:Rebuild" } else { @() }   # typed: a lone string would splat as single characters
    $out = & dotnet @CiSdkHost build $Project -c $Configuration --nologo @targets 2>&1 | Out-String
    $warnings = [regex]::Match($out, '(\d+) Warning\(s\)')
    $errors = [regex]::Match($out, '(\d+) Error\(s\)')
    if (-not $errors.Success) { throw "no build summary for $Project" }
    $w = [int]$warnings.Groups[1].Value
    $e = [int]$errors.Groups[1].Value
    $how = if ($Rebuild) { "rebuilt" } else { "built" }
    Write-Host ("    {0,-58} {1} {2} warning(s), {3} error(s)" -f (Split-Path -Leaf $Project), $how, $w, $e)
    if ($e -ne 0 -or $w -ne 0) {
        ($out -split "`n" | Where-Object { $_ -match ': (error|warning) ' } | Select-Object -First 8) | ForEach-Object { Write-Host "      $_" }
        throw "$Project is not 0 warnings / 0 errors"
    }
}

# --- 1. Every project this box can build ---------------------------------------------------------------------
# One filter owns the list: MatPlotLibNet.NoMaui.slnf holds every project of the solution but the Maui head, so it is a superset of what
# CI builds (MatPlotLibNet.CI.slnf) and adds Wpf, Uno, Notebooks, the heads' suites, the samples and the benchmarks. The solution itself
# is never built here: without the maui workload it stops at NETSDK1147 before it compiles any project, and a check that looks for that
# one error reads a tree with errors as clean (Geo held 16 CS1574 for four rounds behind it). The Maui head is built by the windows-heads job.
Step "Build (every project but the Maui head, rebuilt so package validation runs)" { Assert-CleanBuild "MatPlotLibNet.NoMaui.slnf" -Rebuild }

Step "Build (projects in no solution)" {
    # The samples the solution does not hold (Playground, AspNetCore, Wpf) still build against the packages and still break.
    $held = (Get-Content "MatPlotLibNet.NoMaui.slnf" -Raw | ConvertFrom-Json).solution.projects | ForEach-Object { $_ -replace '[\\]', '/' }
    $outside = Get-ChildItem "Samples" -Directory | ForEach-Object {
        Get-ChildItem $_.FullName -Filter "*.csproj" -File | Select-Object -ExpandProperty FullName
    } | Where-Object { $held -notcontains ($_.Substring($repoRoot.Length + 1) -replace '[\\]', '/') }
    foreach ($p in $outside) { Assert-CleanBuild $p }
}

# --- 2. The eleven measured suites and the strict per-class gate ---------------------------------------------
if (-not $SkipCoverage) {
    Step "Tests + strict coverage gate" {
        $ps = if (Get-Command pwsh -ErrorAction SilentlyContinue) { "pwsh" } else { "powershell" }
        & $ps -NoProfile -ExecutionPolicy Bypass -File "tools/coverage/run.ps1" -Check -Strict | Tee-Object -Variable gate | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "the gate did not pass" }
        if (($gate -join "`n") -notmatch "PASS: All \d+ classes") { throw "no PASS line from the gate" }
    }
} else {
    Write-Host ""
    Write-Host "==> Tests + coverage gate SKIPPED (-SkipCoverage)" -ForegroundColor Yellow
}

# --- 2b. The Windows-only suites the Linux runners cannot reach ----------------------------------------------
# MatPlotLibNet.Wpf, MatPlotLibNet.WinForms and MatPlotLibNet.Uno are not in the CI filter and not in the coverage runsettings,
# because the Linux runners cannot build them; the windows-heads job of ci.yml runs their suites after the push ("Test WPF",
# "Test WinForms", "Test Uno"), and this step runs them before. Building a suite is not the same as running it, and a test
# nothing runs is a comment.
foreach ($head in "Wpf", "WinForms", "Uno") {
    Step "$head suite (Windows only)" {
        $exe = Get-ChildItem "Tst/MatPlotLibNet.$head/bin/$Configuration" -Recurse -Filter "MatPlotLibNet.$head.Tests.exe" -ErrorAction SilentlyContinue |
               Select-Object -First 1
        if (-not $exe) { throw "the $head suite was not built; nothing to run" }
        & $exe.FullName | Tee-Object -Variable headRun | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "the $head suite failed" }
        if (($headRun -join "`n") -notmatch "Total:\s*[1-9]\d*, Errors:\s*0, Failed:\s*0") { throw "no clean summary line from the $head suite" }
    }
}

# --- 2b'. The templates suite, the way the windows-heads job runs it -----------------------------------------
# The windows-heads job builds this suite on a fresh checkout with nothing built before it, so the suite has to pack every
# package its templates use by itself. Run here over the warm tree, after the solution build packed them all, it is green
# whether it can or not: it went red on the runner while every local run was green (a reference packs only one target
# framework of a core package, NU1101 for 4 of 9 rows). So it runs on a clone of the committed state, built alone.
Step "Templates suite (a clean clone, the suite built alone, as windows-heads runs it)" {
    if (-not (Get-Command git -ErrorAction SilentlyContinue)) { throw "git is not on PATH; the clean clone needs it" }
    $dirty = @(git -C $repoRoot status --porcelain --untracked-files=no)
    if ($dirty.Count -gt 0) { Write-Host "    $($dirty.Count) uncommitted change(s) are not in the clone: CI sees the committed state only" -ForegroundColor Yellow }
    $clone = Join-Path ([System.IO.Path]::GetTempPath()) ("mpl-prepush-" + [guid]::NewGuid().ToString("N").Substring(0, 12))
    try {
        git clone -q $repoRoot $clone
        if ($LASTEXITCODE -ne 0) { throw "git clone of the repository failed" }
        & dotnet @CiSdkHost run --project (Join-Path $clone "Tst/MatPlotLibNet.Templates/MatPlotLibNet.Templates.Tests.csproj") -c $Configuration 2>&1 |
            Tee-Object -Variable templatesRun | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "the templates suite failed on a clean clone" }
        if (($templatesRun -join "`n") -notmatch "Total:\s*[1-9]\d*, Errors:\s*0, Failed:\s*0") { throw "no clean summary line from the templates suite" }
    } finally {
        Remove-Item -Recurse -Force $clone -ErrorAction SilentlyContinue
    }
}

# --- 2c. The wiki, compiled ----------------------------------------------------------------------------------
# Tst/MatPlotLibNet.Wiki compiles every C# block of the wiki against the packages as built. The coverage runner
# does not run it (it measures no class), so it runs here even with -SkipCoverage: a wiki edit is a docs-only
# change too. It reads the wiki beside the repository; CI clones the wiki as PUSHED, so a local edit that is not
# committed is a verdict on text CI never sees, and a wiki commit not yet pushed must go out before the repository.
Step "Wiki suite (every C# block of the wiki, compiled)" {
    $wiki = Join-Path (Split-Path -Parent $repoRoot) "MatPlotLibNet.wiki"
    if (-not (Test-Path (Join-Path $wiki "Home.md"))) {
        throw "the wiki is not beside the repository, at $wiki -- clone it from the repository's root: git clone https://github.com/xkqg/MatPlotLibNet.wiki.git ../MatPlotLibNet.wiki"
    }
    if (Get-Command git -ErrorAction SilentlyContinue) {
        $dirty = @(git -C $wiki status --porcelain)
        if ($dirty.Count -gt 0) { throw "the wiki has $($dirty.Count) uncommitted change(s); CI compiles the wiki as pushed -- commit them first" }
        $ahead = @(try { git -C $wiki log --oneline "@{u}..HEAD" 2>$null } catch { })
        if ($ahead.Count -gt 0) { Write-Host "    the wiki is $($ahead.Count) commit(s) ahead of its remote: push the wiki BEFORE the repository" -ForegroundColor Yellow }
    }
    $exe = Get-ChildItem "Tst/MatPlotLibNet.Wiki/bin/$Configuration" -Recurse -Filter "MatPlotLibNet.Wiki.Tests.exe" -ErrorAction SilentlyContinue |
           Select-Object -First 1
    if (-not $exe) { throw "the wiki suite was not built; nothing to run" }
    & $exe.FullName | Tee-Object -Variable wikiRun | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "the wiki suite failed" }
    if (($wikiRun -join "`n") -notmatch "Failed:\s*0") { throw "no clean summary line from the wiki suite" }
}

# --- 3. The samples that RUN, actually run -------------------------------------------------------------------
# A build is not a run. A change to a collection the control room keeps its history in compiles, passes every
# unit test, and can still put nothing on the wall -- and committing that was the omission this step exists to
# make impossible. Two samples are servers and can be probed headlessly; the desktop heads are named here so
# their absence is a decision rather than an oversight.
Step "Samples that run: start and probe" {
    $servers = @(
        @{ Name = "ControlRoom"; Project = "Samples/MatPlotLibNet.Samples.ControlRoom"; Port = 5391; Expect = "<svg" },
        @{ Name = "WebApi";      Project = "Samples/MatPlotLibNet.Samples.WebApi";      Port = 5392; Expect = "<svg"; Path = "api/chart/sales.svg" },
        # The same server, asked for a right-to-left title: this project renders without the Skia package, so the
        # SVG carries <text> elements and the library must have marked the title with its reading direction.
        @{ Name = "WebApi-intl"; Project = "Samples/MatPlotLibNet.Samples.WebApi";      Port = 5393; Expect = 'direction="rtl"'; Path = "api/chart/international.svg" }
    )

    foreach ($server in $servers) {
        $log = Join-Path $env:TEMP "prepush-$($server.Name).log"
        Remove-Item -Force $log -ErrorAction SilentlyContinue
        $url = "http://127.0.0.1:$($server.Port)"
        $proc = Start-Process -FilePath "dotnet" -PassThru -WindowStyle Hidden -RedirectStandardOutput $log `
            -ArgumentList @("run", "--project", $server.Project, "-c", $Configuration, "--urls", $url)
        try {
            $body = $null
            foreach ($attempt in 1..40) {
                Start-Sleep -Milliseconds 750
                if ($proc.HasExited) { throw "$($server.Name) exited with $($proc.ExitCode) before serving -- see $log" }
                try {
                    $body = (Invoke-WebRequest "$url/$($server.Path)" -UseBasicParsing -TimeoutSec 20).Content
                    break
                } catch { }
            }

            if ($null -eq $body) { throw "$($server.Name) never answered on $url -- see $log" }
            if ($body -notmatch [regex]::Escape($server.Expect)) {
                throw "$($server.Name) answered without '$($server.Expect)' -- it served a page with no chart on it"
            }

            $charts = ([regex]::Matches($body, "<svg")).Count
            Write-Host ("    {0,-14} {1,7} bytes, {2} chart(s)" -f $server.Name, $body.Length, $charts)
        } finally {
            if (-not $proc.HasExited) { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue }
        }
    }

    Write-Host "    NOT probed here: Blazor, GraphQL, AspNetCore (servers, no chart on the root page),"
    Write-Host "    Playground (WASM), and the desktop heads Wpf / Avalonia / Uno -- those need a window."
}

# --- 4. The site the Pages workflow builds -------------------------------------------------------------------
Step "docfx metadata + site" {
    $env:PATH = "$env:USERPROFILE\.dotnet\tools;$env:PATH"
    if (-not (Get-Command docfx -ErrorAction SilentlyContinue)) { throw "docfx not installed: dotnet tool install -g docfx" }
    # The site takes its pictures from images/ (docs/docfx.json names it as a resource). An older run of this gate copied them to
    # docs/images, which docfx would publish a second time over the same path: that copy goes.
    if (Test-Path docs/images) { Remove-Item -Recurse -Force docs/images }
    # Stale pages for types that no longer exist are gitignored, so only a local checkout ever sees them --
    # and they produce InvalidBookmark warnings that read exactly like a real broken link.
    $cutoff = (Get-Date).AddMinutes(-1)
    foreach ($yml in Get-ChildItem "docs/api" -Filter "*.yml" -File) {
        if ($yml.LastWriteTime -ge $cutoff) { continue }
        git check-ignore -q $yml.FullName
        if ($LASTEXITCODE -eq 0) { Remove-Item -Force $yml.FullName }
    }
    $meta = & docfx metadata docs/docfx.json 2>&1 | Out-String
    Copy-Item -Force docs/api-toc.yml docs/api/toc.yml
    $build = & docfx build docs/docfx.json 2>&1 | Out-String
    foreach ($phase in @(@("metadata", $meta), @("build", $build))) {
        $errors = [regex]::Match($phase[1], '(\d+) error\(s\)')
        if (-not $errors.Success -or [int]$errors.Groups[1].Value -ne 0) {
            ($phase[1] -split "`n" | Where-Object { $_ -match '^error|error [A-Z]+\d+' } | Select-Object -First 10) | ForEach-Object { Write-Host "      $_" }
            throw "docfx $($phase[0]) reported errors"
        }
        Write-Host ("    docfx {0,-10} 0 error(s)" -f $phase[0])
    }
    # A referenced project that fails to load is reported as a WARNING here and as an ERROR on the Linux
    # runner: docfx falls back to the raw ref assemblies, and then the same assembly is imported twice.
    $spill = ([regex]::Matches($meta, "Found project reference without a matching metadata reference")).Count
    Write-Host "    project references without metadata: $spill (5 is the known baseline: the 3 of before, plus the 2 that the Windows Forms project adds as the WPF one does, its references to the core and Skia that stand in blocks of their own -- MORE means a project stopped loading)"
    if ($spill -gt 5) { throw "docfx lost a project reference that used to load ($spill > 5)" }
}

# --- verdict --------------------------------------------------------------------------------------------------
Write-Host ""
if ($failures.Count -eq 0) {
    Write-Host "PRE-PUSH GREEN. ONE push for the whole finished strand -- never a push to let CI judge a piece." -ForegroundColor Green
    Write-Host "What this could not judge: the Linux-only half (EnableWindowsTargeting, TargetFramework and" -ForegroundColor Green
    Write-Host "docfx.json changes). Read those against the runner's OS, then BLOCK on the Actions page until" -ForegroundColor Green
    Write-Host "every workflow on that SHA is complete." -ForegroundColor Green
    exit 0
}

Write-Host "PRE-PUSH RED:" -ForegroundColor Red
$failures | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
exit 1
