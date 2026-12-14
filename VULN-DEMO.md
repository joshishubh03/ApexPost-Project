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

## Fixes (commit 2)

| ID | Fix | Regression test |
|---|---|---|
| D-01 | Constant SQL text with a typed `@transactionNumber` parameter (`SqlDbType.VarChar, 40`) | `VulnDemoTests.Sql_injection_payload_is_treated_as_data` (SQL Server) and `SecurityConfigurationTests.Sql_is_never_built_by_concatenating_or_interpolating_strings` |
| D-02 | `DemoCredentials` deleted; real settings come from User Secrets / environment variables only | `SecurityConfigurationTests.Source_code_contains_no_hardcoded_credentials`, `Committed_configuration_files_contain_no_secrets`, gitleaks |
| D-03 | `TempFileTokenStore` deleted; the app keeps `SecureStorageTokenStore` (MAUI SecureStorage) | `TokenStorageTests.The_only_token_store_in_shared_code_is_the_in_memory_one` |
| D-04 | The view writes `@Model.Text`, which Razor HTML-encodes | `SqlServerWebTests.Vuln_demo_echo_html_encodes_an_xss_payload` and `SecurityConfigurationTests.Views_and_components_never_render_raw_html` |

The fictional demo secrets from commit 1 stay in this branch's history. They were never real, so there is nothing to
rotate; with a real secret the fix would be to rotate it first and then remove it.
