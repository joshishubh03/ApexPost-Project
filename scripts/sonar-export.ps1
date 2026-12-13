<#
.SYNOPSIS
  Week 6 A1: saves the project's numbers, issues, hotspots and gate status as JSON (for QUALITY-REPORT.md).
.EXAMPLE
  ./scripts/sonar-export.ps1 -Label baseline -OutFolder E:\patches
#>
param(
    [Parameter(Mandatory)] [string] $Label,
    [string] $OutFolder = (Join-Path (Split-Path $PSScriptRoot -Parent) "..\sonar-export"),
    [string] $HostUrl = "http://localhost:9000",
    [string] $ProjectKey = "ApexPost_Project1"
)
$ErrorActionPreference = "Stop"
if ([string]::IsNullOrWhiteSpace($env:SONAR_TOKEN)) { throw 'Set $env:SONAR_TOKEN first.' }
$headers = @{ Authorization = "Bearer $($env:SONAR_TOKEN)" }
New-Item -ItemType Directory -Force $OutFolder | Out-Null

function Save([string] $Name, [string] $Path) {
    try {
        $data = Invoke-RestMethod -Uri "$HostUrl/api/$Path" -Headers $headers
    }
    catch {
        Write-Host "  skipped $Name ($Path): $($_.Exception.Message)" -ForegroundColor Yellow
        return $null
    }
    $file = Join-Path $OutFolder "sonar-$Label-$Name.json"
    $data | ConvertTo-Json -Depth 20 | Set-Content -Encoding UTF8 $file
    Write-Host "  $file"
    return $data
}

$metrics = "alert_status,bugs,vulnerabilities,security_hotspots,code_smells,coverage,line_coverage,duplicated_lines_density," +
           "sqale_index,sqale_debt_ratio,ncloc,reliability_rating,security_rating,sqale_rating," +
           "software_quality_blocker_issues,software_quality_high_issues,software_quality_maintainability_issues," +
           "software_quality_reliability_issues,software_quality_security_issues,cognitive_complexity,complexity"
Save "measures" "measures/component?component=$ProjectKey&metricKeys=$metrics" | Out-Null
Save "gate" "qualitygates/project_status?projectKey=$ProjectKey" | Out-Null
Save "gate-definition" "qualitygates/get_by_project?project=$ProjectKey" | Out-Null
Save "server" "server/version" | Out-Null
Save "hotspots" "hotspots/search?project=$ProjectKey&ps=500" | Out-Null
# The 15 files with the highest cognitive complexity, and whether rule S3776 is active (and its threshold) in the profile.
Save "complexity" ("measures/component_tree?component=$ProjectKey&qualifiers=FIL&metricKeys=cognitive_complexity,complexity" +
                   "&s=metric&metricSort=cognitive_complexity&metricSortFilter=withMeasuresOnly&asc=false&ps=15") | Out-Null
Save "rule-s3776" "rules/show?key=csharpsquid:S3776&actives=true" | Out-Null

$all = @(); $page = 1
do {
    $result = Invoke-RestMethod -Uri "$HostUrl/api/issues/search?componentKeys=$ProjectKey&resolved=false&ps=500&p=$page" -Headers $headers
    $all += $result.issues; $page++
} while ($all.Count -lt $result.paging.total -and $page -le 20)
$file = Join-Path $OutFolder "sonar-$Label-issues.json"
$all | ConvertTo-Json -Depth 20 | Set-Content -Encoding UTF8 $file
Write-Host "  $file ($($all.Count) issues)" -ForegroundColor Green
