# Week 6 A2: deliberately vulnerable demo (branch `week6-vuln-demo`)

**This branch is never merged.** It exists so the SAST tools have one clear, labelled instance of each category
that the real code base does not contain (see SECURITY-FINDINGS.md, findings D-01 to D-04).

| ID | Category | File | What is wrong |
|---|---|---|---|
| D-01 | SQL injection | `ApexPost.Infrastructure/VulnDemo/DemoTransactionLookup.cs` | The transaction number is concatenated into `CommandText` |
| D-02 | Hard-coded secrets | `ApexPost.Infrastructure/VulnDemo/DemoCredentials.cs` | A connection string with a password and a JWT signing key in code (fictional values) |
| D-03 | Insecure storage | `ApexPost.Courier.Core/VulnDemo/TempFileTokenStore.cs` | The access token is written in plain text to the shared temp folder |
| D-04 | XSS | `ApexPost.Web/Views/VulnDemo/Echo.cshtml` | User input from the query string is written without HTML encoding |

Commit 1 adds the vulnerable code and is scanned. Commit 2 fixes each one, adds a regression test, and is
scanned again. All values are fictional; nothing here was ever deployed.
