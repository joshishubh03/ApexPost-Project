<#
.SYNOPSIS
  Week 6 A3: sends the Burp test requests for the API (B-01 to B-08, B-11, B-13a, B-14) and the header checks for the
  Web app and admin panel (B-15) THROUGH the Burp proxy, and writes a results table.
.DESCRIPTION
  Start the API, Web app and admin panel, and Burp with its proxy on 127.0.0.1:8080, first. Every request then shows
  up in Burp's Proxy > HTTP history, where it can be inspected, sent to Repeater and replayed or changed by hand.
  localhost only. TLS checks are skipped (-k) because Burp re-signs the traffic with its own certificate.
.EXAMPLE
  ./scripts/a3-api-tests.ps1 -OutFolder E:\Patches
#>
param(
    [string] $Api = "https://localhost:7301",
    [string] $Web = "https://localhost:7020",
    [string] $Admin = "https://localhost:7401",
    [string] $Proxy = "http://127.0.0.1:8080",
    [switch] $NoProxy,
    [string] $OutFolder = (Join-Path (Split-Path $PSScriptRoot -Parent) "..\security-scan")
)
$ErrorActionPreference = "Continue"
$root = Split-Path $PSScriptRoot -Parent
New-Item -ItemType Directory -Force $OutFolder | Out-Null
$work = Join-Path ([System.IO.Path]::GetTempPath()) "apexpost-a3"
New-Item -ItemType Directory -Force $work | Out-Null
$results = New-Object System.Collections.Generic.List[object]

function Send([string] $method, [string] $url, [string] $token, $body, [string[]] $headers = @(), [string] $rawBody) {
    $responseFile = Join-Path $work "response.txt"
    $headerFile = Join-Path $work "headers.txt"
    $arguments = @("-s", "-k", "-X", $method, "-o", $responseFile, "-D", $headerFile, "-w", "%{http_code}")
    if (-not $NoProxy) { $arguments += @("--proxy", $Proxy) }
    if ($token) { $arguments += @("-H", "Authorization: Bearer $token") }
    foreach ($header in $headers) { $arguments += @("-H", $header) }
    if ($null -ne $body -or $rawBody) {
        $bodyFile = Join-Path $work "body.json"
        if ($rawBody) { $text = $rawBody } else { $text = $body | ConvertTo-Json -Depth 10 -Compress }
        [System.IO.File]::WriteAllText($bodyFile, $text)
        $arguments += @("-H", "Content-Type: application/json", "--data-binary", "@$bodyFile")
    }
    $arguments += $url
    $status = & curl.exe @arguments
    $text = ""
    if (Test-Path $responseFile) { $text = [System.IO.File]::ReadAllText($responseFile) }
    $head = ""
    if (Test-Path $headerFile) { $head = [System.IO.File]::ReadAllText($headerFile) }
    [pscustomobject]@{ Status = [int]$status; Body = $text; Headers = $head }
}

function Record([string] $id, [string] $request, [string] $expected, [string] $actual, [bool] $pass) {
    $verdict = "as expected"
    if (-not $pass) { $verdict = "DIFFERENT" }
    $results.Add([pscustomobject]@{ Id = $id; Request = $request; Expected = $expected; Actual = $actual; Verdict = $verdict })
    $colour = "Green"
    if (-not $pass) { $colour = "Yellow" }
    Write-Host ("{0,-6} {1,-11} {2}" -f $id, $verdict, $actual) -ForegroundColor $colour
}

function Base64Url([string] $text) {
    [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($text)).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}

function FromBase64Url([string] $text) {
    $padded = $text.Replace('-', '+').Replace('_', '/')
    switch ($padded.Length % 4) { 2 { $padded += "==" } 3 { $padded += "=" } }
    [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($padded))
}

function Token([string] $query) {
    $response = Send "GET" "$Api/dev/token?$query" $null $null
    if ($response.Status -ne 200) { throw "Could not get a development token ($query): HTTP $($response.Status). Is the API running in Development?" }
    ($response.Body | ConvertFrom-Json).accessToken
}

function NewTracking() { "APX-" + (Get-Random -Minimum 10000000 -Maximum 99999999) }

function NewShipment([string] $tracking, [string] $recipient) {
    @{ trackingNumber = $tracking; weightKg = 2.5; recipientName = $recipient; recipientPhone = "+15550100123";
       recipientAddress = "12 Sample Street"; city = "Test Town" }
}

function Scan([string] $type, [datetime] $at, [string] $courier, [string] $signature) {
    $scan = @{ scanId = "scan::" + [guid]::NewGuid(); scanType = $type; courierId = $courier; location = "Depot";
               scannedAtUtc = $at.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'") }
    if ($signature) { $scan.signatureName = $signature }
    if ($type -eq "Failed") { $scan.notes = "Recipient not at home" }
    $scan
}

Write-Host "Getting development tokens..." -ForegroundColor Cyan
$adminToken = Token "roles=Admin"
$courier7 = Token "roles=Courier&courierId=courier-007"
$courier8 = Token "roles=Courier&courierId=courier-008"
$expired = Token "roles=Admin&expired=true"

# B-01 missing token
$r = Send "GET" "$Api/api/v2/shipments?pageSize=1" $null $null
Record "B-01" "GET /api/v2/shipments, no Authorization" "401" "$($r.Status)" ($r.Status -eq 401)

# B-02 expired token
$r = Send "GET" "$Api/api/v2/shipments?pageSize=1" $expired $null
Record "B-02" "GET /api/v2/shipments, expired JWT" "401" "$($r.Status) $($r.Body)" ($r.Status -eq 401)

# B-03 tampered payload (role Courier -> Admin, old signature kept)
$parts = $courier7.Split('.')
$payload = (FromBase64Url $parts[1]).Replace('"Courier"', '"Admin"')
$tampered = "$($parts[0]).$(Base64Url $payload).$($parts[2])"
$r = Send "POST" "$Api/api/v2/shipments" $tampered (NewShipment (NewTracking) "Tamper Test")
Record "B-03" "POST /api/v2/shipments, courier JWT with role edited to Admin" "401" "$($r.Status)" ($r.Status -eq 401)

# B-04 alg none
$none = "$(Base64Url '{"alg":"none","typ":"JWT"}').$(Base64Url $payload)."
$r = Send "POST" "$Api/api/v2/shipments" $none (NewShipment (NewTracking) "Alg None Test")
Record "B-04" "POST /api/v2/shipments, alg none, no signature" "401" "$($r.Status)" ($r.Status -eq 401)

# A real shipment for the partner and scan tests
$tracking = NewTracking
$r = Send "POST" "$Api/api/v2/shipments" $adminToken (NewShipment $tracking "Rosa Example")
if ($r.Status -ne 201) { Write-Host "Could not create the test shipment: HTTP $($r.Status) $($r.Body)" -ForegroundColor Red }

# B-05 partner key (the real key is read from the API's User Secrets and never printed)
$partnerKey = $null
$secrets = & dotnet user-secrets list --project (Join-Path $root "ApexPost.Api") 2>$null
foreach ($line in $secrets) { if ($line -match '^PartnerApi:Keys:[^=]+=\s*(.+)$') { $partnerKey = $Matches[1].Trim(); break } }
$noKey = Send "GET" "$Api/api/v2/partner/shipments/$tracking" $null $null
$wrongKey = Send "GET" "$Api/api/v2/partner/shipments/$tracking" $null $null @("X-Api-Key: wrong-key-for-testing")
$actual = "no key $($noKey.Status), wrong key $($wrongKey.Status)"
$pass = ($noKey.Status -eq 401 -and $wrongKey.Status -eq 401)
if ($partnerKey) {
    $rightKey = Send "GET" "$Api/api/v2/partner/shipments/$tracking" $null $null @("X-Api-Key: $partnerKey")
    $leaks = $rightKey.Body -match 'Rosa Example|\+15550100123|Sample Street'
    $actual += ", right key $($rightKey.Status)" + $(if ($leaks) { " WITH recipient details" } else { " without recipient details" })
    $pass = $pass -and $rightKey.Status -eq 200 -and -not $leaks
} else { $actual += ", right key not tested (no PartnerApi:Keys secret)" }
Record "B-05" "GET /api/v2/partner/shipments/{tracking} with no / wrong / right X-Api-Key" "401, 401, 200 without recipient details" $actual $pass

# B-06 role escalation
$create = Send "POST" "$Api/api/v2/shipments" $courier7 (NewShipment (NewTracking) "Escalation Test")
$delete = Send "DELETE" "$Api/api/v2/shipments/$tracking" $courier7 $null
Record "B-06" "Courier JWT: POST and DELETE /api/v2/shipments" "403, 403" "$($create.Status), $($delete.Status)" ($create.Status -eq 403 -and $delete.Status -eq 403)

# B-07 another courier's scans
$at = (Get-Date).ToUniversalTime().AddMinutes(-30)
$null = Send "POST" "$Api/api/v2/shipments/$tracking/scans" $courier7 @{ scans = @((Scan "Pickup" $at "courier-007" $null), (Scan "InTransit" $at.AddMinutes(5) "courier-007" $null)) }
$null = Send "PATCH" "$Api/api/v2/shipments/$tracking/status" $courier7 @{ status = "OutForDelivery" }
$null = Send "POST" "$Api/api/v2/shipments/$tracking/scans" $courier7 @{ scans = @((Scan "Delivered" $at.AddMinutes(25) "courier-007" "Sam Fictional")) }
$asOther = Send "GET" "$Api/api/v2/shipments/$tracking/scans" $courier8 $null
$asOwner = Send "GET" "$Api/api/v2/shipments/$tracking/scans" $courier7 $null
$asAdmin = Send "GET" "$Api/api/v2/shipments/$tracking/scans" $adminToken $null
$forged = Send "POST" "$Api/api/v2/shipments/$tracking/scans" $courier8 @{ scans = @((Scan "Failed" $at.AddMinutes(26) "courier-007" $null)) }
$otherSees = $asOther.Body -match 'Sam Fictional'
$actual = "history as courier-008: $($asOther.Status), signature " + $(if ($otherSees) { "VISIBLE" } else { "hidden" }) +
          "; owner sees it: $($asOwner.Body -match 'Sam Fictional'); admin sees it: $($asAdmin.Body -match 'Sam Fictional')" +
          "; upload as courier-007 with courier-008 token: $($forged.Status)"
Record "B-07" "courier-008 reads courier-007's scans; courier-008 uploads as courier-007" "signature hidden from courier-008; upload 403" $actual (-not $otherSees -and $forged.Status -eq 403)

# B-08 API security headers
$r = Send "GET" "$Api/api/v2/shipments?pageSize=1" $adminToken $null
$missing = @("X-Content-Type-Options", "X-Frame-Options", "Referrer-Policy") | Where-Object { $r.Headers -notmatch "(?im)^$($_):" }
$actual = if ($missing) { "missing: " + ($missing -join ", ") } else { "all three present" }
Record "B-08" "Headers of an API response" "nosniff, DENY, no-referrer" $actual (-not $missing)

# B-11 SQL injection attempts
$city = [uri]::EscapeDataString("' OR '1'='1")
$r1 = Send "GET" "$Api/api/v2/shipments?city=$city" $adminToken $null
$count = $null
try { $count = ($r1.Body | ConvertFrom-Json).totalCount } catch { }
$r2 = Send "GET" "$Api/api/v2/shipments/APX-00000001'%20OR%201=1--" $adminToken $null
Record "B-11" "GET ?city=' OR '1'='1 and /shipments/APX-00000001' OR 1=1--" "200 with 0 items; 400 or 404" "$($r1.Status) with totalCount $count; $($r2.Status)" ($r1.Status -eq 200 -and $count -eq 0 -and ($r2.Status -eq 404 -or $r2.Status -eq 400))

# B-13a stored XSS payload through the API (shown later in the admin panel)
$xssTracking = NewTracking
$r = Send "POST" "$Api/api/v2/shipments" $adminToken (NewShipment $xssTracking "<script>alert(1)</script>")
Record "B-13a" "POST /api/v2/shipments with recipientName <script>alert(1)</script>" "201 (stored as data); shown as text in the admin panel" "$($r.Status); open $Admin/shipments/$xssTracking to check" ($r.Status -eq 201 -or $r.Status -eq 400)

# B-14 error handling
$r = Send "POST" "$Api/api/v2/shipments" $adminToken $null @() '{"trackingNumber": "APX-1", "weightKg": "<b>x</b>",'
$leak = $r.Body -match '\s+at\s+\w+\.|Exception:|StackTrace'
$actual = "$($r.Status), stack trace " + $(if ($leak) { "SHOWN" } else { "not shown" })
Record "B-14" "POST /api/v2/shipments with broken JSON" "400 problem+json, no stack trace" $actual ($r.Status -eq 400 -and -not $leak)

# B-15 headers of the Web app and admin panel (anonymous pages)
foreach ($site in @(@{ Id = "B-15w"; Url = "$Web/Account/Login" }, @{ Id = "B-15a"; Url = "$Admin/account/login" })) {
    $r = Send "GET" $site.Url $null $null
    $csp = ([regex]::Match($r.Headers, "(?im)^Content-Security-Policy:\s*(.+)$")).Groups[1].Value.Trim()
    $cookieList = @([regex]::Matches($r.Headers, "(?im)^Set-Cookie:\s*([^;=]+)=[^;]*;(.+)$") | ForEach-Object { $_.Groups[1].Value + ": " + $_.Groups[2].Value.Trim() })
    $cookies = $cookieList -join " | "
    $weakCookies = @($cookieList | Where-Object { $_ -notmatch "secure" -or $_ -notmatch "httponly" -or $_ -notmatch "samesite" })
    $ok = $csp -and $csp -notmatch "unsafe-inline" -and $r.Headers -match "(?im)^X-Content-Type-Options:\s*nosniff" -and
          $r.Headers -match "(?im)^X-Frame-Options:\s*DENY" -and $weakCookies.Count -eq 0
    Record $site.Id "GET $($site.Url) headers" "CSP without unsafe-inline, nosniff, DENY; cookies Secure + HttpOnly + SameSite" "HTTP $($r.Status); CSP: $csp; cookies: $cookies" $ok
}

$report = Join-Path $OutFolder "a3-results.md"
"# A3 API test results ($(Get-Date -Format s))`n" | Set-Content $report
"| ID | Request | Expected | Actual | Verdict |`n|---|---|---|---|---|" | Add-Content $report
foreach ($row in $results) { "| $($row.Id) | $($row.Request) | $($row.Expected) | $($row.Actual -replace '\|', '/') | $($row.Verdict) |" | Add-Content $report }
Write-Host "`nResults: $report" -ForegroundColor Cyan
Write-Host "Test shipments: $tracking (scans), $xssTracking (XSS name)." -ForegroundColor Cyan
