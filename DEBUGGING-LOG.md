# Debugging log (Week 6 A4)

Three investigations, each written as: symptom, hypothesis, tools, evidence, root cause, fix, regression test.
Screenshots are in `docs/week6/` (`a4-1-*.png`, `a4-2-*.png`, `a4-3-*.png`). Memory dumps were written to a folder
outside the repository and deleted afterwards: dump files contain process memory, including tokens and keys, and
are never committed (`*.dmp` and `*.dump` are also in `.gitignore`).

---

## Investigation 1: "The API rejected the request (HTTP 200)" — conditional breakpoint and tracepoint

**Symptom.** In the new admin panel, creating or editing a shipment showed the error banner
*"The API rejected the request (HTTP 201)"* (or *HTTP 200* when opening a shipment), although the API log showed
the request succeeding and the shipment was saved. Errors that really came from the API (404, 409, 400) were
displayed correctly. So the bug appeared only for some responses: successful ones that carried a shipment body.

**Hypothesis.** A 2xx status cannot be an API error, so the exception was being raised on the client side after
the response arrived, most likely while the typed client read the body.

**Tools.** Visual Studio debugger on `ApexPost.Admin` (API running separately):

- A **tracepoint** on `AdminPageBase.RunAsync`, line `Problem = ApiProblem.FromException(exception);`
  (Actions: *Log a message* `API error {exception.StatusCode}: {exception.Message}`, *Continue code execution* on),
  to log every API failure in the Output window without stopping. Clicking through the panel logged real 404s and
  409s alongside the odd ones.
- A **conditional breakpoint** on the next line with the condition `exception.StatusCode < 400`, so the debugger
  stopped only for the impossible case (a "failure" with a success status) and not for the legitimate errors.

**Evidence.** (`a4-1-tracepoint-output.png`, `a4-1-conditional-breakpoint.png`)

- Output window: `API error 201: Could not deserialize the response body stream as ApexPost.Client.ShipmentResponseV2.`, next to
  normal lines such as `API error 404: ...`.
- At the conditional breakpoint, Locals: `exception.StatusCode = 201`, and `exception.InnerException` is a
  `System.Text.Json.JsonException`: *The JSON value could not be converted to ApexPost.Client.CourierShipmentStatus.
  Path: $.status*.
- The response body in the API log / Burp shows `"status": "Created"`: the API writes enums as strings.

**Root cause.** The API serialises enums as strings (`JsonStringEnumConverter`), but the NSwag-generated client used
System.Text.Json's defaults, which only read enums as numbers. Every response containing a status failed to
deserialize, and NSwag wraps that as an `ApexPostApiException` with the (successful) HTTP status.

**Fix.** Commit `0ae2d18` "fix(client): read and write enums as strings": `ApexPostApiClient.Extensions.cs`
implements the generated partial method `UpdateJsonSerializerSettings` and adds `JsonStringEnumConverter`, so the
generated file stays untouched and survives regeneration.

**Regression test.** `ApexPostClientSerializationTests` (unit tests): `A_shipment_with_string_enums_is_read`,
`A_page_of_shipments_is_read` and `A_status_change_is_sent_as_a_string`, all through the real generated client.

**How it was reproduced for the screenshots.** The two lines of `UpdateJsonSerializerSettings` were commented out
temporarily, the panel was run under the debugger with the tracepoint and condition above, and the change was
undone afterwards (never committed).

---

## Investigation 2: the admin dashboard waits for six API calls in a row — Diagnostic Tools

**Symptom.** The admin dashboard (shipments per status) was visibly slower than every other page, although each
page shows only small numbers.

**Hypothesis.** The page makes several API calls; if they run one after another, the page waits for the sum of
their round trips (an N+1-style pattern over HTTP).

**Tools.** Visual Studio **Performance Profiler** (Debug > Performance Profiler) with the **.NET Async** tool on
`ApexPost.Admin`, and the API's own structured request log from A5 (Serilog writes every request with its completion
time and `Elapsed`, so the start time of each of the six calls can be worked out and compared).

**Evidence.** (`a4-2-async-before.png`, `a4-2-after.png`; API log `ApexPost.Api/logs/apexpost-api-20261214.log`)

- One dashboard load = **6** `GET /api/v2/shipments` requests (one per status, page size 1), each running a `COUNT`
  and a `SELECT TOP` in SQL Server.
- The code: `Home.razor` looped over `Enum.GetValues<CourierShipmentStatus>()` and `await`ed each call inside the
  `foreach`.
- Measured from the request log, same machine, same data, three dashboard loads each:

| Dashboard load | Old code (17:30) | Fixed code (17:36) |
|---|---|---|
| Six requests overlapping | **0 of 6** (each starts after the previous one ended) | **5 of 6** |
| First load (cold: JIT, connection pool) | 1,184 ms | 917 ms |
| Warm loads, first request start to last request end | **64 ms, 65 ms** | **26 ms, 15 ms, 16 ms** |

**Root cause.** Six independent requests were awaited sequentially, so the page latency was the sum of six API
round trips (each with two SQL queries) instead of the slowest one.

**Fix.** Commit "Week 6 A4: fetch dashboard status counts concurrently": `ShipmentStatusCounter.CountAllAsync`
starts all counts and awaits them with `Task.WhenAll`; `Home.razor` uses it. Warm dashboard loads went from about
65 ms to about 16–26 ms (roughly 3× faster) on localhost; across a real network each saved round trip is worth much
more. The number of calls is unchanged; a single `GET /shipments/summary` endpoint would remove five of them, but it
needs a contract change, so it is logged as a follow-up.

**Regression test.** `ShipmentStatusCounterTests.Every_count_is_requested_before_any_of_them_completes`: all count
requests must have started before the first one is allowed to finish. The old `foreach` version would have started
only one. A second test checks that one failed count gives `null`, so the page shows the error.

---

## Investigation 3: API memory keeps growing — memory dump analysis (reproduced on purpose)

This leak was reproduced on purpose on the branch **`week6-debug-demo`** (never merged), as the brief allows: an
audit cache for uploaded scan batches, held in a `static` dictionary that nothing removes from.

**Symptom.** While a load script posted scan batches, the API's memory in Task Manager climbed steadily (about
64 KB per request) and never dropped, even after the script stopped and a GC ran.

**Hypothesis.** Something reachable from a GC root (a static field or a long-lived singleton) keeps every batch alive.

**Tools.** `dotnet-dump` and `dotnet-gcdump` (both installed as global tools):

```powershell
git switch week6-debug-demo
dotnet run --project ApexPost.Api --launch-profile https
# second window: 3,000 fake batches
1..3000 | ForEach-Object { curl.exe -s -k -o NUL -X POST "https://localhost:7301/debug/scan-batches?scans=25" }
dotnet-dump collect -p <pid> -o E:\Dumps\apexpost-api-leak.dmp      # outside the repository
dotnet-dump analyze E:\Dumps\apexpost-api-leak.dmp
> dumpheap -stat
> dumpheap -mt <MethodTable of ScanBatchRecord> -short
> gcroot <address of one ScanBatchRecord>
> name2ee *!ApexPost.Api.DebugDemo.ScanBatchAuditCache
dotnet-gcdump collect -p <pid> -o E:\Dumps\apexpost-api-leak.gcdump   # forces a full GC: live objects only
dotnet-gcdump report E:\Dumps\apexpost-api-leak.gcdump
```

**Evidence.** (`a4-3-task-manager.png`, `a4-3-dumpheap-stat.png`, `a4-3-gcroot.png`)

- Task Manager / `WorkingSet64`: **139 MB before, 388 MB after** the 3,000 requests, and it did not come down.
- `dumpheap -stat` (whole heap, 277 MB): the largest type is **`System.Byte[]`, 4,292 objects, 198.9 MB**; next to it
  **3,000 `ScanBatchRecord`** and 5,672 `ConcurrentDictionary<Guid, ScanBatchRecord>+Node`, one record per request.
- `dotnet-gcdump report` (taken after a forced full GC, so only objects that are still reachable): GC heap
  **210 MB**, with **all 3,000 `ScanBatchRecord`**, 3,005 large `Byte[]` and one
  `VolatileNode<Guid, ScanBatchRecord>[]` (the dictionary's bucket array) still alive. So the records are not garbage
  waiting to be collected: something keeps every one of them reachable.
- `gcroot` on a record reported *"Found 0 unique roots"*, and `dumpheap -live` missed the records too, although the
  GC itself (gcdump) keeps them. The most likely reason is that this SOS version does not treat the storage the .NET 10
  runtime uses for **static fields** as a root. So the root was confirmed from the other side: `name2ee` finds
  `ApexPost.Api.DebugDemo.ScanBatchAuditCache` in `ApexPost.Api.dll`, and the only reference to that dictionary type
  is its `static readonly ConcurrentDictionary<Guid, ScanBatchRecord> Batches` field. A static field is a GC root for
  the lifetime of the process, which matches what gcdump shows.

**Root cause.** The cache was a `static` collection with no eviction: an unbounded cache rooted for the lifetime of
the process. Each request added a record holding a 64 KB payload, and nothing ever removed it.

**Fix.** Second commit on `week6-debug-demo`: the cache is an instance field of the singleton (no static root),
bounded to `Capacity` (500) batches; the oldest batch is dropped when a new one arrives. Re-test with the same
3,000 requests (`a4-3-after.png`): `dotnet-gcdump report` shows **exactly 500 `ScanBatchRecord`** and 507 large
`Byte[]` alive, GC heap **46 MB instead of 210 MB**; the process grew only from 139 MB to 217 MB (garbage the GC can
reclaim, instead of a permanent leak).

**Regression test.** `ScanBatchAuditCacheTests` (on `week6-debug-demo`): after `3 × Capacity` batches the cache holds
exactly `Capacity`, and a new cache instance starts empty (no static state).

**What I learned about the tools.** `dumpheap -stat` on a full dump counts garbage as well as live objects, so a
before/after comparison should use a GC-forcing snapshot (`dotnet-gcdump`) or `-live`; and when `gcroot` finds nothing
for objects the GC clearly keeps, check static fields first.

**Clean-up.** The `.dmp` and `.gcdump` files were deleted after the analysis; only screenshots and command output are kept.
