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

**Tools.** Visual Studio **Performance Profiler** (Debug > Performance Profiler) on `ApexPost.Api` with the
**Database** tool (every SQL command with its start time and duration), and on `ApexPost.Admin` with the
**.NET Async** tool (every awaited call with start and end time). The Aspire dashboard (A5) showed the same calls as
separate `GET /api/v2/shipments` traces.

**Evidence.** (`a4-2-database-before.png`, `a4-2-async-before.png`, `a4-2-after.png`)

- One dashboard load = **6** `GET /api/v2/shipments?page=1&pageSize=1&status=...` requests and **12** SQL commands
  (a `COUNT` and a `SELECT TOP` per status).
- In the .NET Async view the six `ListShipmentsAsync` calls are back to back: each one starts only after the
  previous one has finished; total about `<n>` ms.
- The code: `Home.razor` looped over `Enum.GetValues<CourierShipmentStatus>()` and `await`ed each call inside the
  `foreach`.

**Root cause.** Six independent requests were awaited sequentially, so the page latency was the sum of six API
round trips (each with two SQL queries) instead of the slowest one.

**Fix.** Commit "Week 6 A4: fetch dashboard status counts concurrently": `ShipmentStatusCounter.CountAllAsync`
starts all counts and awaits them with `Task.WhenAll`; `Home.razor` uses it. After the fix the six calls overlap in
the .NET Async view and the dashboard load drops to about `<n>` ms. (The number of calls is unchanged; a single
`GET /shipments/summary` endpoint would remove them, but it needs a contract change, so it is logged as a follow-up.)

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

**Tools.** `dotnet-dump` (installed with `dotnet tool install --global dotnet-dump`):

```powershell
git switch week6-debug-demo
dotnet run --project ApexPost.Api --launch-profile https
# second window: 3,000 fake batches
1..3000 | ForEach-Object { Invoke-RestMethod -Method Post "https://localhost:7301/debug/scan-batches?scans=25" } | Select-Object -Last 1
dotnet-dump ps                                                    # find the ApexPost.Api process id
dotnet-dump collect -p <pid> -o E:\Dumps\apexpost-api-leak.dmp    # outside the repository
dotnet-dump analyze E:\Dumps\apexpost-api-leak.dmp
> dumpheap -stat
> dumpheap -type ApexPost.Api.DebugDemo.ScanBatchRecord -short
> gcroot <address of one ScanBatchRecord>
> exit
```

**Evidence.** (`a4-3-task-manager.png`, `a4-3-dumpheap-stat.png`, `a4-3-gcroot.png`)

- `dumpheap -stat`: `System.Byte[]` at the bottom of the list (largest total size) with about `<n>` MB, and
  `ApexPost.Api.DebugDemo.ScanBatchRecord` with `<n>` instances, one per request.
- `gcroot` on a `ScanBatchRecord`: the chain starts at a **static** handle and goes through
  `ConcurrentDictionary<Guid, ScanBatchRecord>` (the static `Batches` field of `ScanBatchAuditCache`) to the record:
  nothing ever releases it.

**Root cause.** The cache was a `static` collection with no eviction: an unbounded cache rooted for the lifetime of
the process.

**Fix.** Second commit on `week6-debug-demo`: the cache is an instance field of the singleton, bounded to
`Capacity` (500) batches; the oldest batch is dropped when a new one arrives. Re-test: the same 3,000 requests keep
memory flat, and a second dump shows at most 500 `ScanBatchRecord` instances (`a4-3-after.png`).

**Regression test.** `ScanBatchAuditCacheTests` (on `week6-debug-demo`): after `3 × Capacity` batches the cache holds
exactly `Capacity`, and a new cache instance starts empty (no static state).

**Clean-up.** The dump file was deleted after the analysis; only screenshots and command output are kept.
