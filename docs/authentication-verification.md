# Local Portal authentication verification

Tracks [Portal #1](https://github.com/niobium-nz/Niobium.Invoicing.Portal/issues/1). The owner confirmed the Portal is not deployed and runs only in a local development environment, so the acceptance target is an actual locally served Release browser artifact against matching deployed TEST services. No static hosting or production exchange registration is required. This does not configure PROD or claim a prior public WASM deployment existed.

## Released dependencies and artifact

- Shared authentication framework PR [#22](https://github.com/niobium-nz/Niobium/pull/22), merged commit `0faf0b83fa3bdb4c96c41d90143189fc93875cd3`. [Publish run 51443227425](https://github.com/niobium-nz/Niobium/actions/runs/51443227425) published `5.0.120`.
- The final Portal source with public package pins/lockfiles: `b9f142f96626e0c9c791c553d18f393ceac8b1de`. Six directly referenced affected packages were pinned to 5.0.120 (`Niobium.Identity`, `Niobium.Channel.Identity`, `Niobium.Channel.Identity.Blazor`, `Niobium.Channel.Blazor.Fluent`, `Niobium.Channel.Profile`, `Niobium.Database.StorageTable`). `Niobium.Channel.Blazor` and `Niobium.Profile` resolved at 5.0.120 transitively. Unchanged Channel, Finance and Messaging remain 5.0.0 and Invoicing.Contracts is 2.0.113. The legacy private Billing.Abstractions dependency is no longer required because Contracts contains InvoiceCycle.
- Downloaded actual eight packages from public NuGet. All eight nuspec repository commits equal exact merged framework commit above, all have repository signatures, and `dotnet nuget verify --all` exited 0. Public-only lock refresh and independent `--locked-mode` restore passed, with no candidate/private package sources or prerelease versions in the graph. Local configuration/return-navigation regression checks passed.
- Release publish succeeded using SDK 10.0.405, Chrome 155.0.8059.85. Local publish `wwwroot` has 952 files, 90,607,886 total bytes including compressed/uncompressed representations; `_framework/*.br` totals 12,544,274 bytes (not a measured wire payload). Sorted SHA256-file-manifest hash `db74beb4689bf0ef660e0a984dfb58fde5477305ab430e72bd9fb51b61071c6c`. The browser tests used 127.0.0.1 to exercise the compressed loader against this artifact.

## Real TEST browser evidence

Deployed Invoicing TEST `/health` reported `ready`, exact commit `cd1c1cf452339a8ab470c0af544301ae4c9053cd` immediately before and after browser checks. Registered TEST app and public client/resource match the README configuration; Identity TEST and Invoicing TEST are selected, never production. Two generated synthetic `ivc-…@test.invalid` accounts were checked independently. The approved reader used only the exact fresh TEST Login row, checked absent first, then validated fresh challenge and single-use consumption; neither addresses nor codes nor credentials were logged.

| Actual locally served Release check | Remembered browser | Nonremembered browser |
| --- | --- | --- |
| Email challenge | POST 202 | POST 202 |
| Identity assertion / redemption | POST /auth 200; challenge code consumed | same |
| App exchange before enrollment | POST /token, form body, HTTP 400 OAuth JSON requiring registration | same |
| Biller enrollment | POST /biller/registration 201 | same |
| Successful application exchange | POST /token, form body, 200 OAuth JSON | same |
| Protected customer and invoice lists | Billee and Invoice table GET 200, filters matched verified user's own partition; 2 SAS GETs 200 | same |
| Cache renewal | Removed only cached access token and reloaded in same context; actual POST /token 200, Billee table GET 200 and SAS 200 | No nonempty saved Identity/access/SAS entries after protected reads |
| Returning biller | New browser session, fresh verified email code for same synthetic user; one POST /token 200, no repeated registration, same subject, requested Invoices route, Invoice table GET 200 / SAS 200 | Not required for transient-session cache check |

Remembered journey: four application POST exchanges with statuses 400, 200, 200, 200; four SAS 200; Billee and Invoice owner-filtered reads each twice, HTTP 200. Nonremembered journey: application POST 400, 200; two SAS 200; both protected table GET 200. No GET application-token endpoint calls.

Observed assertion expiration preceded the renewed access-token expiration by 25,212 seconds. Real renewal was exercised with a still-valid remembered assertion by deleting only the saved application token. Actual elapsed server-side expiry was not simulated as a real server timeout; if both expire, fresh authentication is required. This verification did not alter server token lifetimes.

## Controlled offline browser proof

The actual Release browser fixture intercepted every external request. An old unscoped cache was seeded with three dummy token/SAS entries; the Portal's startup migration cleared them before shared authentication. It then exercised shared email authentication, enrollment, protected resource reads and controlled browser clock advancement past a fixture access-token expiry while its assertion remained valid. Three POST application exchanges (the registration-required 400 is expected), two SAS fixture responses, two fixture table reads, protected Customers view before and after expiry; no external service calls. Same-context remembered cache was preserved. This is explicit local simulated expiry evidence separate from the real TEST browser checks; no previously hosted old artifact existed.

## Verified compatibility fixes

- Standalone .NET 10 WebAssembly `loadBootResource` is a top-level option; the old nested `webAssembly` option silently ignored the custom compressed loader. Actual local browser verified the corrected compressed and standard loading, with no failed assets or runtime errors. Removed redundant relative CSS import that returned a 404.
- .NET 10 WASM DI rejected the existing open `IRepository<>` mapping to `CloudTableRepository<>` because the implementation's new() generic constraint differs from the unconstrained interface. Trimmed and untrimmed probes demonstrated the failure. Portal keeps the same shared table client factory and repository implementation, configuring only the three closed types the app uses (Billee, Invoice, InvoiceItem). Closed CLR activation supports DTO required members filled during deserialization. No alternative repository or runtime validation bypass. Untrimmed metadata retained for the reflection-heavy channel/Fluent/table code.
- Legacy unscoped local browser credential keys can refer to former hardcoded PROD settings even on the same local origin. Before shared auth restoration, Portal binds these three keys to the selected public application/resource/client/issuer/audience context and clears them only if the context is absent/changed. Same-context remembered restoration remains the shared client responsibility.
- The shared Blazor event subscriber and authentication-state provider had separate transient instances; the routed page could remain blank even after successful exchange. The framework's single shared provider/event instance fixed this, preserving the in-memory nonremembered session without a full page reload.

No live customer or invoice transaction, real email, production permission/configuration, public Portal deployment or new hosting occurred. The dedicated permanent TEST Login reader grant was owner-authorized and scope-limited to the existing TEST Login table only. Normal backend migration to the shared token handler remains [Invoicing #109](https://github.com/niobium-nz/Niobium.Invoicing/issues/109). Rerun this exact Portal version against its deployed TEST candidate before backend cutover.
