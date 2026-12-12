<#
.SYNOPSIS
  Week 6 A1: creates the "ApexPost Gate" quality gate, assigns it to the project and sets the new-code period.
.DESCRIPTION
  Needs a token of a user who may administer quality gates (the local admin). Safe to run again: existing
  conditions are reported, not duplicated. Conditions and reasons are in QUALITY-REPORT.md.
#>
param(
    [string] $HostUrl = "http://localhost:9000",
    [string] $ProjectKey = "ApexPost_Project1",
    [string] $GateName = "ApexPost Gate"
)
$ErrorActionPreference = "Stop"
if ([string]::IsNullOrWhiteSpace($env:SONAR_TOKEN)) { throw 'Set $env:SONAR_TOKEN first.' }
$headers = @{ Authorization = "Bearer $($env:SONAR_TOKEN)" }

function Invoke-Sonar([string] $Method, [string] $Path, [hashtable] $Body) {
    try {
        return Invoke-RestMethod -Method $Method -Uri "$HostUrl/api/$Path" -Headers $headers -Body $Body
    }
    catch {
        Write-Host "  $Path : $($_.ErrorDetails.Message)" -ForegroundColor Yellow
        return $null
    }
}

Invoke-Sonar Post "qualitygates/create" @{ name = $GateName } | Out-Null

# metric, operator, threshold. Two spellings for "no new Blocker/High issues": recent servers (MQR mode) use the
# software-quality metrics, older ones the classic severities; whichever the server does not know is reported and skipped.
$conditions = @(
    @("new_coverage", "LT", "70"),
    @("new_duplicated_lines_density", "GT", "3"),
    @("new_security_hotspots_reviewed", "LT", "100"),
    @("new_reliability_rating", "GT", "1"),
    @("new_security_rating", "GT", "1"),
    @("new_maintainability_rating", "GT", "1"),
    @("new_software_quality_blocker_issues", "GT", "0"),
    @("new_software_quality_high_issues", "GT", "0"),
    @("new_blocker_violations", "GT", "0"),
    @("new_critical_violations", "GT", "0")
)
foreach ($c in $conditions) {
    $result = Invoke-Sonar Post "qualitygates/create_condition" @{ gateName = $GateName; metric = $c[0]; op = $c[1]; error = $c[2] }
    if ($result) { Write-Host "  + $($c[0]) $($c[1]) $($c[2])" -ForegroundColor Green }
}

Invoke-Sonar Post "qualitygates/select" @{ gateName = $GateName; projectKey = $ProjectKey } | Out-Null
Invoke-Sonar Post "new_code_periods/set" @{ project = $ProjectKey; type = "PREVIOUS_VERSION" } | Out-Null
Write-Host "Gate '$GateName' assigned to $ProjectKey; new code = since the previous version." -ForegroundColor Green
