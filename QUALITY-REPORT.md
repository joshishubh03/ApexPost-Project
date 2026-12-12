# Quality report (Week 6 A1)

SonarQube Community Edition runs locally in Docker (`http://localhost:9000`, project key `ApexPost_Project1`) and
analyses the whole server solution (`ApexPost.Server.slnf`: Domain, Application, Infrastructure, Observability, Web,
Api, Admin, Client, Courier.Core, Courier.Offline and the three test projects). The MAUI app is outside the filter
(it needs the MAUI workload); its shared code (Courier.Core, Courier.Offline) is analysed.

## 1. How the analysis runs

```powershell
$env:SONAR_TOKEN = "<token>"                       # this window only, never in a file
./scripts/sonar-quality-gate.ps1                   # once: creates and assigns "ApexPost Gate"
./scripts/sonar-analyze.ps1 -Version week6-baseline
./scripts/sonar-export.ps1 -Label baseline         # numbers and issues as JSON for this report
```

| Step | Detail |
|---|---|
| Scanner | `dotnet-sonarscanner` 12.1.0, pinned in `.config/dotnet-tools.json` |
| Coverage | coverlet (`coverlet.collector` 6.0.4, already in the three Week 5 test projects) in **OpenCover** format: `dotnet test --collect "XPlat Code Coverage" -- ...Format=opencover`, imported with `sonar.cs.opencover.reportsPaths=**/TestResults/**/coverage.opencover.xml` |
| Excluded from analysis | NSwag-generated client (`**/Generated/**`), EF migrations, `wwwroot/lib` (third-party JS/CSS), Reqnroll generated `*.feature.cs`, docs, SQL scripts |
| Excluded from coverage only | the test projects themselves, the console demo apps (Harness, Client.Consumer) and `Program.cs` composition roots |
| New code | "Previous version": each run gets `-Version`, so after the baseline everything changed by the fixes is new code |

## 2. Baseline (before any fix)

*(numbers from `sonar-baseline-measures.json`; screenshot `docs/week6/a1-sonar-baseline.png`)*

| Measure | Baseline | After fixes |
|---|---|---|
| Quality gate | | |
| Bugs (reliability issues) | | |
| Vulnerabilities (security issues) | | |
| Security hotspots (to review) | | |
| Code smells (maintainability issues) | | |
| Coverage | | |
| Duplications | | |
| Technical debt | | |
| Debt ratio | | |
| Lines of code | | |

## 3. Quality gate: "ApexPost Gate"

Created by `scripts/sonar-quality-gate.ps1` and assigned to the project (screenshot `docs/week6/a1-quality-gate.png`).
All conditions apply to **new code**, so the gate stops things getting worse without failing on old code that was
written before the gate existed.

| Condition | Threshold | Why |
|---|---|---|
| Coverage on new code | ≥ 70 % | Matches the Week 5 risk-based strategy: new code arrives with tests; 70 % leaves room for composition code that is covered by integration tests rather than unit tests |
| New Blocker / High (Critical) issues | 0 | A new bug or vulnerability of that severity must be fixed, never merged |
| Security hotspots reviewed on new code | 100 % | Every hotspot gets a human decision (safe / fixed) before merge |
| Reliability, security, maintainability rating on new code | A | Same bar as the issue counts, expressed as ratings |
| Duplicated lines on new code | ≤ 3 % | Catches copy-paste between the API, Web and Admin hosts |

## 4. Fixes

*(filled in from the baseline issue list)*

| # | Rule | File | Kind | Fix | Commit |
|---|---|---|---|---|---|
| 1 | | | Code smell | | |
| 2 | | | Code smell | | |
| 3 | | | Code smell | | |
| 4 | S3776 cognitive complexity | | Refactor below 15 | | |

### Critical / Blocker issues

| Rule | File | Decision | Reason |
|---|---|---|---|

### Suppressed rules

| Rule | Where | Why |
|---|---|---|

## 5. Screenshots (`docs/week6/`)

`a1-sonar-baseline.png`, `a1-quality-gate.png`, `a1-issues-before.png`, `a1-cognitive-complexity.png`,
`a1-sonar-after.png`.
