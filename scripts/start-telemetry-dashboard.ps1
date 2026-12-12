<#
.SYNOPSIS
  Starts the .NET Aspire dashboard locally (Docker) to view ApexPost traces and metrics (Week 6 A5).
.DESCRIPTION
  The API and Web app export OTLP to http://localhost:4317 in Development (appsettings.Development.json).
  Dashboard UI: http://localhost:18888. Anonymous access is enabled because it only listens on this machine
  and only ever receives fictional local data. Stop it with: docker stop apexpost-dashboard
#>
$ErrorActionPreference = "Stop"

docker run --rm -d `
    --name apexpost-dashboard `
    -p 18888:18888 `
    -p 4317:18889 `
    -e DOTNET_DASHBOARD_UNSECURED_ALLOW_ANONYMOUS=true `
    mcr.microsoft.com/dotnet/aspire-dashboard:latest | Out-Null

Write-Host "Aspire dashboard: http://localhost:18888  (OTLP gRPC on localhost:4317)" -ForegroundColor Green
