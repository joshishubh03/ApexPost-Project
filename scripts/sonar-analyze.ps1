<#
.SYNOPSIS
  Week 6 A1: SonarQube analysis of the whole server solution, with Week 5 test coverage (coverlet, OpenCover).
.DESCRIPTION
  begin -> build -> run the three test projects with coverlet in OpenCover format -> end.
  The token is read from $env:SONAR_TOKEN and is never written to a file.
  Run the baseline before any fix (-Version week6-baseline) and again after the fixes (-Version week6-after).
.EXAMPLE
  $env:SONAR_TOKEN = "<token from SonarQube: My Account > Security>"
  ./scripts/sonar-analyze.ps1 -Version week6-baseline
#>
param(
    [string] $Version = "week6-baseline",
    [string] $HostUrl = "http://localhost:9000",
    [string] $ProjectKey = "ApexPost_Project1"
)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root

if ([string]::IsNullOrWhiteSpace($env:SONAR_TOKEN)) {
    throw 'Set the token first:  $env:SONAR_TOKEN = "<token>"   (only for this window, never in a file)'
}
foreach ($stray in @("sonar-project.properties")) {
    if (Test-Path $stray) { throw "Remove ${stray}: the SonarScanner for .NET does not use it and refuses to run while it exists." }
}

# Fresh coverage only: old TestResults folders would be imported again.
Get-ChildItem -Path ApexPost.UnitTests, ApexPost.IntegrationTests, ApexPost.Specs -Directory -Filter TestResults -Recurse -ErrorAction SilentlyContinue |
    Remove-Item -Recurse -Force

dotnet tool restore | Out-Null

$exclusions = "**/Generated/**,**/Migrations/**,**/wwwroot/lib/**,**/*.feature.cs,docs/**,sql/**"
$coverageExclusions = "ApexPost.UnitTests/**,ApexPost.IntegrationTests/**,ApexPost.Specs/**,ApexPost.Courier.Offline.Harness/**,ApexPost.Client.Consumer/**,**/Program.cs"

dotnet sonarscanner begin `
    /k:$ProjectKey `
    /n:"ApexPost" `
    /v:$Version `
    /d:sonar.host.url=$HostUrl `
    /d:sonar.token=$env:SONAR_TOKEN `
    /d:sonar.cs.opencover.reportsPaths="**/TestResults/**/coverage.opencover.xml" `
    /d:sonar.exclusions=$exclusions `
    /d:sonar.coverage.exclusions=$coverageExclusions `
    /d:sonar.cpd.exclusions="**/Generated/**,**/Migrations/**"
if ($LASTEXITCODE -ne 0) { throw "sonarscanner begin failed" }

try {
    dotnet build ApexPost.Server.slnf --no-incremental -m:1 -nodeReuse:false
    if ($LASTEXITCODE -ne 0) { throw "build failed" }

    foreach ($project in "ApexPost.UnitTests", "ApexPost.IntegrationTests", "ApexPost.Specs") {
        Write-Host "== $project (with coverage)" -ForegroundColor Cyan
        dotnet test $project --no-build --collect "XPlat Code Coverage" -- DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.Format=opencover
        if ($LASTEXITCODE -ne 0) { throw "$project has failing tests" }
    }
}
finally {
    # Always close the analysis, otherwise the next build keeps the Sonar targets half-installed.
    dotnet sonarscanner end /d:sonar.token=$env:SONAR_TOKEN
}

Write-Host "Done. Open $HostUrl/dashboard?id=$ProjectKey (it can take a minute to process)." -ForegroundColor Green
