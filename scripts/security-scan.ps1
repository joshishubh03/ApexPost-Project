<#
.SYNOPSIS
  Week 6 A2: runs the static security scans and saves their output for SECURITY-FINDINGS.md.
.DESCRIPTION
  1. NuGet advisories:  dotnet list <project> package --vulnerable --include-transitive  (every server project)
  2. .NET analyzers:    a build with every security rule switched on (AnalysisModeSecurity=All), warnings kept as
                        warnings for this scan only, and the CA/EF/SYSLIB security warnings collected.
  3. Secrets:           gitleaks (Docker image) over the whole Git history of every branch, with values redacted.
  SonarQube security rules and hotspots are the fourth tool; they run in scripts/sonar-analyze.ps1.
  Output goes outside the repository (default ..\security-scan) because a secrets report must never be committed.
.EXAMPLE
  ./scripts/security-scan.ps1 -Label main -OutFolder E:\Patches
#>
param(
    [string] $Label = "main",
    [string] $OutFolder = (Join-Path (Split-Path $PSScriptRoot -Parent) "..\security-scan"),
    [switch] $SkipGitleaks
)
# Native tools write progress to stderr; in Windows PowerShell that must not stop the script.
$ErrorActionPreference = "Continue"
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
New-Item -ItemType Directory -Force $OutFolder | Out-Null
$OutFolder = (Resolve-Path $OutFolder).Path

$projects = (Get-Content ApexPost.Server.slnf -Raw | ConvertFrom-Json).solution.projects

# 1. Vulnerable packages (direct and transitive) from the NuGet advisory database.
$packagesFile = Join-Path $OutFolder "a2-$Label-vulnerable-packages.txt"
"dotnet list package --vulnerable --include-transitive   ($(Get-Date -Format s))" | Set-Content $packagesFile
foreach ($project in $projects) {
    "`n== $project" | Add-Content $packagesFile
    dotnet list $project package --vulnerable --include-transitive 2>&1 | Add-Content $packagesFile
}
$vulnerable = Select-String -Path $packagesFile -Pattern "has the following vulnerable packages" | Measure-Object
Write-Host "1. NuGet advisories: $($vulnerable.Count) project(s) with vulnerable packages -> $packagesFile" -ForegroundColor Cyan

# 2. .NET analyzers with every security rule enabled (CA2100 SQL, CA3001-CA3012 injection, CA5xxx crypto, ...).
$buildLog = Join-Path $OutFolder "a2-$Label-dotnet-analyzers-build.log"
dotnet build ApexPost.Server.slnf --no-incremental -nodeReuse:false `
    -p:AnalysisModeSecurity=All -p:TreatWarningsAsErrors=false -warnaserror- 2>&1 | Set-Content $buildLog
$analyzerFile = Join-Path $OutFolder "a2-$Label-dotnet-analyzers.txt"
$warnings = Select-String -Path $buildLog -Pattern "warning (CA2100|CA21\d\d|CA30\d\d|CA53\d\d|CA54\d\d|CA5\d{3}|EF1\d{3}|SYSLIB\d{4}|S2068|S2077|S5443|S4790|S5332)" |
    ForEach-Object { ($_.Line -replace "\s+\[[^\]]+\]$", "").Trim() } | Sort-Object -Unique
"Security analyzer warnings (AnalysisModeSecurity=All)   ($(Get-Date -Format s))" | Set-Content $analyzerFile
if ($warnings) { $warnings | Add-Content $analyzerFile } else { "none" | Add-Content $analyzerFile }
Write-Host "2. .NET security analyzers: $(@($warnings).Count) unique warning(s) -> $analyzerFile" -ForegroundColor Cyan

# 3. Secrets in the working tree and in the Git history of every branch (values redacted in the report).
if (-not $SkipGitleaks) {
    if (Get-Command docker -ErrorAction SilentlyContinue) {
        $gitleaksFile = "a2-$Label-gitleaks.json"
        docker run --rm --entrypoint sh -v "${root}:/repo" -v "${OutFolder}:/out" zricethezav/gitleaks:latest -c `
            "git config --global --add safe.directory /repo && gitleaks detect --source /repo --log-opts=--all --redact --report-format json --report-path /out/$gitleaksFile --exit-code 0" 2>&1 |
            Set-Content (Join-Path $OutFolder "a2-$Label-gitleaks.log")
        $report = Join-Path $OutFolder $gitleaksFile
        if (Test-Path $report) {
            $leaks = (Get-Content $report -Raw | ConvertFrom-Json)
            Write-Host "3. gitleaks: $($leaks.Count) finding(s) -> $report" -ForegroundColor Cyan
        }
        else {
            Write-Host "3. gitleaks did not write a report; see a2-$Label-gitleaks.log" -ForegroundColor Yellow
        }
    }
    else {
        Write-Host "3. gitleaks skipped: Docker is not available." -ForegroundColor Yellow
    }
}
