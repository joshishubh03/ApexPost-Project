<#
.SYNOPSIS
  Creates (or replaces) the admin panel user in the API's User Secrets (Week 6 B1).
.DESCRIPTION
  The API stores only a PBKDF2 hash (ASP.NET Core Identity PasswordHasher) in User Secrets, which live outside the
  repository. The password is read without echo and never written to disk or to the console history.
.EXAMPLE
  ./scripts/set-admin-user.ps1 -UserName admin
.EXAMPLE
  ./scripts/set-admin-user.ps1 -UserName admin -CourierId courier-007
  Also gives the Courier role, which changing a shipment's status needs (Branch app).
#>
param(
    [string] $UserName = "admin",
    [int] $Index = 0,
    [string] $CourierId = ""
)
$ErrorActionPreference = "Stop"

$secure = Read-Host "Password for '$UserName' (fictional, 12+ characters)" -AsSecureString
$plain = [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure))
if ($plain.Length -lt 12) { throw "Use at least 12 characters." }

$hash = (dotnet run --project ApexPost.Api --no-launch-profile -- hash-password $plain | Select-Object -Last 1).Trim()
$plain = $null

dotnet user-secrets set "Auth:Users:${Index}:UserName" $UserName --project ApexPost.Api | Out-Null
dotnet user-secrets set "Auth:Users:${Index}:PasswordHash" $hash --project ApexPost.Api | Out-Null
dotnet user-secrets set "Auth:Users:${Index}:Roles:0" "Admin" --project ApexPost.Api | Out-Null
if ($CourierId) {
    dotnet user-secrets set "Auth:Users:${Index}:Roles:1" "Courier" --project ApexPost.Api | Out-Null
    dotnet user-secrets set "Auth:Users:${Index}:CourierId" $CourierId --project ApexPost.Api | Out-Null
}

Write-Host "Admin user '$UserName' stored in the API's User Secrets (hash only)." -ForegroundColor Green
