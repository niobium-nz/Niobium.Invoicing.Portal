# Local Portal authentication verification

Tracks [Portal #1](https://github.com/niobium-nz/Niobium.Invoicing.Portal/issues/1). The owner confirmed the Portal is not deployed and runs only in a local development environment, so the acceptance target is an actual locally served Release browser artifact against matching deployed TEST services. No static hosting or production exchange registration is required. This does not configure PROD or claim a prior public WASM deployment existed.

## Current owned application access (Portal #5 / Invoicing #167)

The current Portal branch removes all direct browser Table repositories and SAS
requests. It uses the same existing application bearer and server-owned
`POST /billees/query`, `POST /invoices/query`, `POST /invoices/get` and
Billee lookup, while preserving the ordinary server invoice issue path.
The server derives the biller and management group; the Portal never selects a
storage partition. Current package preparation retains published Invoicing Contracts
2.0.136, Profile and Finance pins, and moves the signed shared
Channel.Identity, Channel.Identity.Blazor and Channel.Blazor.Fluent to
5.0.199 (Channel.Blazor 5.0.199 transitively). The published
Channel.Identity manifest requires Channel 5.0.178 and Identity 5.0.188;
the UI's direct pins meet those exact floors. Abstractions and Helper
resolve transitively to 5.0.178. All three lockfiles are regenerated from
the public feed. Earlier package graphs and direct Table/SAS receipts
below are historical, not acceptance requirements for the current runtime.

### Shared-client preparation for Identity #45

The [shared 5.0.199 release](https://github.com/niobium-nz/Niobium/pull/69#issuecomment-8216159182)
adds a separately opt-in typed app login client and fixes late/overlapping
session-storage work. The completed package-only batch did not switch the Portal UI,
change its eight-digit current challenge flow, or activate the held new
Identity route. Preserve the existing biller-enrollment page and owned
read/write boundary during the separately reviewed coordinated migration.

The subsequent, unmerged typed Portal source candidate uses the released
credential-safe bearer-validation client for the same configured application
and issuer. The exact app-scoped request is email-only; delivery acceptance
does not establish an assertion, session or actual inbox receipt. Only a
verified interactive assertion may enter the existing separate Invoicing
exchange and, when required, service-owned biller registration. The pending
mailbox and Remember choice cannot change mid-attempt; an actual editable
mailbox change clears any previous Remember choice and code. Six ASCII digits are
kept as text. No legacy fallback or automatic code replay is used. The
unchanged live TEST helpers use the prior legacy route and are not eligible
against this source candidate. The three intercepted offline browser suites
exercise the new route and original owned application journeys, including
refusal before exchange. These suites are not evidence of actual route
activation, consumer cutover, inbox delivery or password support. The
coordinated route/consumer acceptance and formal review gates remain open.


Local verification on 31 December 2026 used the current pinned .NET SDK
10.0.405 and the reviewed public NuGet configuration. An initial attempted
upgrade identified two real NU1605 downgrade errors for Channel and Identity;
the package manifests confirmed the minimum versions above. Updating only
those two additional direct pins allowed dependency-refresh restore, then
a fresh locked-mode restore of all three projects. All eight newly resolved
Niobium artifacts passed repository-signature verification via
`dotnet nuget verify --all`. Core and UI Release compilation passed with
zero warnings/errors, as did the local settings and intercepted scoped-fixture
checks (4 Python, 6 Node).

The unchanged baseline and this candidate both fail local WASM Publish at
the same MSBuild task-host boundary, MSB4216 in ComputeWasmBuildAssets
followed by MSB4027. The SDK's x64 executable is present and starts; no
root cause beyond that task-host failure is claimed. Do not suppress the
build target or treat successful Core/UI compilation as Portal acceptance.
Require the normal hosted Portal checks to publish the actual Release
artifact and run the controlled browser fixtures. Any required live TEST
browser verification remains separate; no mail, live sign-in, provider or
business-data operations were performed in this preparation.

The local invoice editor keeps the never-submitted invoice metadata and lines as
one same-owner draft across an ordinary component remount. An explicit new
Billee selection replaces that never-submitted draft only while its card,
list page, account and original route are still current. Leaving the directory
invalidates the selection during pending Billee or Profile reads before any
local draft replacement or navigation. Same-account route
changes retire older editor callbacks; a prior in-flight successful server
operation cannot navigate or overwrite the newer editor. Before dispatching a
new draft the session marks its submission as unresolved. An unconfirmed
response cannot reopen the local draft as an empty or automatic editable retry:
the editor must read the exact record from the server. A verified owned
server result replaces the local state; a current lookup returning not found
offers explicit local discard/reconciliation, never an automatic reissue.
Changing owner/group discards the entire local draft.

Normal **Portal checks** on a reviewed PR use immutable locked restore and serve
the actual Release artifact locally with intercepted synthetic network. The
invoice fixture exercises nonempty owned invoice paging/selection, verified
historical and editable lines, same-owner held read and save navigation,
held Billee and Profile selection after leaving the directory,
same-owner draft line preservation, an unconfirmed new-draft response and
fresh-lookup/discard, plus account transitions. Its fixture rejects direct
Table/SAS traffic; writes are only intercepted synthetic test responses.
The earlier exact corrected candidate exposed the shared named Platform API
retry policy replaying an unsafe POST on a synthetic lost response. This is
tracked in [Niobium #52](https://github.com/niobium-nz/Niobium/issues/52); the
Portal now adopts the verified signed shared .174 non-retrying unsafe-method
transport; the prior exact candidate `54d89c5b` passed the intercepted uncertain
submit fixture with five total synthetic writes and no replay. The current
candidate's expanded browser cases must pass independently. A date rendering issue
also surfaced because a locale was passed to a currency-code lookup; the
editor now validates the locale and shows a busy state during submission.
A resilience rejection is a status-less transport failure, not evidence of
404 or noncommit.

Use the documented independent current-head code/security review, required
green checks and genuine 5he11 formal approval before merge. This is local
development and no Portal deployment is intended.

The optional real TEST helper `tests/browser/verify_test_portal.py` observes
actual synthetic registration, exact owned POST query authorization and cache
renewal; it rejects any runtime Table/SAS request. The existing separately
scoped `verify_test_scoped_items.py` helper now prepares its synthetic
Billee through the ordinary application-owned `POST /billees/create` contract
tracked by Invoicing #164/#180. One acknowledged create and exact owned
`/billees/get` version/profile readback must complete before the existing
synthetic no-notification invoice. The route guard refuses all Table/SAS
traffic throughout, additional create attempts or other Billee mutations.
An unconfirmed create/read/issue stops, retaining the existing private fixture
receipt; nothing retries automatically. Subsequent browser verification
remains the owned `POST /invoices/get`, synthetic ordinary edit and server
logical readback. No normal UI Billee mutation screen or direct grant
retirement is inferred from this updated optional fixture.

Normal hosted checks exercise this exact seed script through wholly mocked
HTTP responses and its pure route guard, with no actual test identity, token,
credential, resource or business operation. Executing either real TEST helper
requires the applicable exact synthetic authorization and accepted deployed
TEST baseline containing the required owned command; syntax/intercepted
source proof does not claim a fresh live helper run, actual role/data changes,
deployment or manual user acceptance.

Both optional real TEST helpers accept an explicit `--browser-channel`
selection: `chrome` retains the historical default, while `msedge` selects
installed Microsoft Edge through Playwright. The successful evidence records
both the selected channel and browser version. The helper still creates its
own isolated browser context; neither option reuses a personal signed-in
browser session or changes the required TEST authorization, fixture scope,
deployed baseline, route guard or acceptance criteria. The hosted offline
browser-channel argument check does not invoke a real TEST helper.

## Historical released dependencies and artifact (pre-owned-query Portal)

- Shared authentication framework PR [#22](https://github.com/niobium-nz/Niobium/pull/22), merged commit `0faf0b83fa3bdb4c96c41d90143189fc93875cd3`. [Publish run 51443227425](https://github.com/niobium-nz/Niobium/actions/runs/51443227425) published `5.0.120`.
- The final Portal source with public package pins/lockfiles: `b9f142f96626e0c9c791c553d18f393ceac8b1de`. Six directly referenced affected packages were pinned to 5.0.120 (`Niobium.Identity`, `Niobium.Channel.Identity`, `Niobium.Channel.Identity.Blazor`, `Niobium.Channel.Blazor.Fluent`, `Niobium.Channel.Profile`, `Niobium.Database.StorageTable`). `Niobium.Channel.Blazor` and `Niobium.Profile` resolved at 5.0.120 transitively. Unchanged Channel, Finance and Messaging remain 5.0.0 and Invoicing.Contracts is 2.0.113. The legacy private Billing.Abstractions dependency is no longer required because Contracts contains InvoiceCycle.
- Downloaded actual eight packages from public NuGet. All eight nuspec repository commits equal exact merged framework commit above, all have repository signatures, and `dotnet nuget verify --all` exited 0. Public-only lock refresh and independent `--locked-mode` restore passed, with no candidate/private package sources or prerelease versions in the graph. Local configuration/return-navigation regression checks passed.
- Release publish succeeded using SDK 10.0.405, Chrome 155.0.8059.85. Local publish `wwwroot` has 952 files, 90,607,886 total bytes including compressed/uncompressed representations; `_framework/*.br` totals 12,544,274 bytes (not a measured wire payload). Sorted SHA256-file-manifest hash `db74beb4689bf0ef660e0a984dfb58fde5477305ab430e72bd9fb51b61071c6c`. The browser tests used 127.0.0.1 to exercise the compressed loader against this artifact.

## Historical real TEST browser evidence (direct Table version)

Deployed Invoicing TEST `/health` reported `ready`, exact commit `cd1c1cf452339a8ab470c0af544301ae4c9053cd` immediately before and after browser checks. Registered TEST app and public client/resource match the README configuration; Identity TEST and Invoicing TEST are selected, never production. Two generated synthetic `ivc-…@test.invalid` accounts were checked independently. The approved reader used only the exact fresh TEST Login row, checked absent first, then validated fresh challenge and single-use consumption; neither addresses nor codes nor credentials were logged.

| Actual locally served Release check | Remembered browser | Nonremembered browser |
| --- | --- | --- |
| Email challenge | POST 202 | POST 202 |
| Identity assertion / redemption | POST /auth 200; challenge code consumed | same |
| App exchange before enrollment | POST /token, form body, HTTP 400 OAuth JSON requiring registration | same |
| Biller enrollment | POST /biller/registration 201 | same |
| Successful application exchange | POST /token, form body, 200 OAuth JSON | same |
| Protected billee and invoice lists | Billee and Invoice table GET 200, filters matched verified user's own partition; 2 SAS GETs 200 | same |
| Cache renewal | Removed only cached access token and reloaded in same context; actual POST /token 200, Billee table GET 200 and SAS 200 | No nonempty saved Identity/access/SAS entries after protected reads |
| Returning biller | New browser session, fresh verified email code for same synthetic user; one POST /token 200, no repeated registration, same subject, requested Invoices route, Invoice table GET 200 / SAS 200 | Not required for transient-session cache check |

Remembered journey: four application POST exchanges with statuses 400, 200, 200, 200; four SAS 200; Billee and Invoice owner-filtered reads each twice, HTTP 200. Nonremembered journey: application POST 400, 200; two SAS 200; both protected table GET 200. No GET application-token endpoint calls.

Observed assertion expiration preceded the renewed access-token expiration by 25,212 seconds. Real renewal was exercised with a still-valid remembered assertion by deleting only the saved application token. Actual elapsed server-side expiry was not simulated as a real server timeout; if both expire, fresh authentication is required. This verification did not alter server token lifetimes.

## Historical controlled offline browser proof (direct Table version)

The actual Release browser fixture intercepted every external request. An old unscoped cache was seeded with three dummy token/SAS entries; the Portal's startup migration cleared them before shared authentication. It then exercised shared email authentication, enrollment, protected resource reads and controlled browser clock advancement past a fixture access-token expiry while its assertion remained valid. Three POST application exchanges (the registration-required 400 is expected), two SAS fixture responses, two fixture table reads, protected Billees view before and after expiry; no external service calls. Same-context remembered cache was preserved. This is explicit local simulated expiry evidence separate from the real TEST browser checks; no previously hosted old artifact existed.

## Historical verified compatibility fixes

- Standalone .NET 10 WebAssembly `loadBootResource` is a top-level option; the old nested `webAssembly` option silently ignored the custom compressed loader. Actual local browser verified the corrected compressed and standard loading, with no failed assets or runtime errors. Removed redundant relative CSS import that returned a 404.
- .NET 10 WASM DI rejected the existing open `IRepository<>` mapping to `CloudTableRepository<>` because the implementation's new() generic constraint differs from the unconstrained interface. Trimmed and untrimmed probes demonstrated the failure. Portal keeps the same shared table client factory and repository implementation, configuring only the three closed types the app uses (Billee, Invoice, InvoiceItem). Closed CLR activation supports DTO required members filled during deserialization. No alternative repository or runtime validation bypass. Untrimmed metadata retained for the reflection-heavy channel/Fluent/table code.
- Legacy unscoped local browser credential keys can refer to former hardcoded PROD settings even on the same local origin. Before shared auth restoration, Portal binds these three keys to the selected public application/resource/client/issuer/audience context and clears them only if the context is absent/changed. Same-context remembered restoration remains the shared client responsibility.
- The shared Blazor event subscriber and authentication-state provider had separate transient instances; the routed page could remain blank even after successful exchange. The framework's single shared provider/event instance fixed this, preserving the in-memory nonremembered session without a full page reload.

No live billee or invoice transaction, real email, production permission/configuration, public Portal deployment or new hosting occurred. The dedicated permanent TEST Login reader grant was owner-authorized and scope-limited to the existing TEST Login table only. Normal backend migration to the shared token handler remains [Invoicing #109](https://github.com/niobium-nz/Niobium.Invoicing/issues/109). This is the historical pre-owned-query receipt. Use the current owned application checks above for subsequent verification.

## Historical shared Identity typed challenge adoption

Portal [#4](https://github.com/niobium-nz/Niobium.Invoicing.Portal/issues/4) tracks the shared typed challenge and canonical outcome adoption. The exact known framework [#38 candidate](https://github.com/niobium-nz/Niobium/pull/38) at `8bd68dfa0188e6439dbff6e4cb67fc0e61de2b36` provides the DI-owned `IIdentityChallengeClient<string,EmailChallengeResponse,VerifiedEmailCredential>`, `IVerifiedIdentityAuthenticator.CompleteLoginAsync`, `LoginResult.Error` and normalized `StatusCode`. Portal uses those APIs without a local assertion client, new middleware or manual service-provider registration. The same existing configured app, origin, exchange resource/client, browser no-redirect/no-store, registration path and cache-context boundary remain. Both legacy 400 invalid_grant and opt-in RFC invalid_request with invalid_subject_token normalize to Unauthorized, while a plain invalid_request or transient service failure can retry the still-held assertion. RegistrationRequired and client/target denial retain their distinct previously observed UI behavior. The external MCP OAuth code/refresh protocol is not changed.

The initial source candidate intentionally retained old package pins and locks until the signed framework #38 release became available. The separate framework #40 graph release was not proof that #38 was available. The signed package graph and successful lock regeneration below now prove the appropriate adoption pins. The optional `refresh_lockfiles=true` manual **Portal checks** run regenerates the three lockfiles from those exact selected source pins, verifies locked restore and all browser tests, and makes only those lockfiles available in a commit-specific artifact. Commit the generated lockfiles to that same branch, then rerun the default locked-mode proof; normal push and PR checks never silently update dependencies. The existing credential-free [Portal checks](../.github/workflows/portal-check.yml) workflow serves a local Release Portal and runs all existing settings, offline expiry/invoice and new `verify_offline_exchange_errors.py` browser cases in the same isolated hosted runner. Use the current reviewed-PR process and exact locked-mode proof before merge; the historical direct-main approach has been superseded. Local developer setup is not needed for these synthetic checks. This new scenario checks the two invalid-subject wire forms, invalid client/target, distinct ordinary invalid_request, transient retry and subsequent registration-required response with intercepted synthetic traffic, no registration or cached credentials. Then independently verify actual TEST email challenge/sign-in/registration/renewal using approved synthetic fixtures, before any optional RFC-invalid-subject server flag. Never enable a new Portal deployment, real email, real data or grant mutation from this source-only checkpoint. The synthetic browser proof below does not claim real TEST or PROD acceptance.

### Official package availability

The shared framework [merged release source](https://github.com/niobium-nz/Niobium/commit/59ca77572d04ce58fc0ed1384420fce05dbbc494) and [publish run](https://github.com/niobium-nz/Niobium/actions/runs/51798242377) were independently checked: all 18 actual NuGet downloads for 5.0.142 matched the exact repository commit and `dotnet nuget verify --all` succeeded. Portal direct Channel.Identity, Channel.Identity.Blazor, Identity, Channel.Blazor.Fluent, Channel.Profile and Database.StorageTable are selected at 5.0.142; Channel, Finance and Messaging at their signed 5.0.139 graph version. Verified actual dependency floors include Channel139/Identity142 for Channel.Identity, Channel.Blazor142/Identity142 for Identity.Blazor, Abstractions139/Channel.Identity142/Channel139/Helper139 for Channel.Blazor, Profile142 for Channel.Profile, Helper139/Identity142 for StorageTable. Existing Invoicing.Contracts remains 2.0.113; no unrelated contract change. The signed graph was then resolved from the public feed and locked by the successful hosted run below. Do not deploy Portal or activate the framework's optional RFC invalid-subject server mode.

### Hosted locked dependency evidence

[Portal checks 51800047801](https://github.com/niobium-nz/Niobium.Invoicing.Portal/actions/runs/51800047801) used the exact signed-pin source `d9240d8844dbd90141796b283abfbd8b9b4d0330`, regenerated packages.lock.json for all three projects, verified locked restore, built/published Release locally, and ran all existing synthetic settings, expiry and invoice-item cases plus all six new exchange-error browser cases successfully. The exact lockfile ZIP artifact `17852984694`, SHA-256 `aed2b7d396674ab1045dc8249c948792e8ede1c9af3a1caf69d4562696a7095a`, was downloaded and archive integrity and exact three paths verified. The resolved graph includes the six direct Identity-related 5.0.142 packages, Channel/Helper/Abstractions/Messaging and executable/UI Finance 5.0.139; unchanged Contracts 2.0.113 still declares Finance 5.0.0 for the non-executable Core project, while the Release browser application's graph resolves 5.0.139. That historical lock-refresh proof is distinct from the current owned-query lock graph and normal reviewed PR checks. No live Identity/TEST or PROD acceptance is implied by these intercepted synthetic cases.
