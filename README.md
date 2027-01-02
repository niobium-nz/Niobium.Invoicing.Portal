# Niobium.Invoicing.Portal

The Blazor WebAssembly UI for Niobium.Invoicing. The owner confirmed this Portal runs locally in a development environment; **there is no deployed production or test Portal website**. This project does not activate any additional production API permission or deployment.

## Run locally against TEST

Use .NET SDK 10.0.405 (see `global.json`), public NuGet and the committed lockfiles. From a fresh checkout:

```sh
cp Niobium.Invoicing.Portal/config/appsettings.test.example.json Niobium.Invoicing.Portal/wwwroot/appsettings.json
dotnet restore Niobium.Invoicing.Portal/Niobium.Invoicing.Portal.csproj --locked-mode
dotnet run --project Niobium.Invoicing.Portal/Niobium.Invoicing.Portal.csproj --launch-profile https
```

`wwwroot/appsettings.json` is a local generated file and is ignored by Git. The example contains only public TEST deployment registration values, not secrets. The selected `Tier` determines the matching Identity/Profile and Invoicing HTTPS origins; `test` cannot select the production exchange resource and vice versa. The configured app is the single registered logical application used by this Portal instance, and its GUID is sent in `X-Invoicing-Application` when exchanging and registering. There is no Debug test-authentication stub or fallback to production. If the service hosts multiple registered logical apps, run the Portal with the intended explicitly registered application. Do not guess IDs or copy TEST values to PROD.

| Public setting | Meaning |
| --- | --- |
| `Tier` | `test` or `prod`; determines the matched service origins |
| `Application` | Exact registered logical application GUID bound to Identity assertion |
| `ClientId` | Registered public RFC 8693 exchange client, not an OAuth secret |
| `Resource` | Exact public HTTPS Invoicing exchange resource for the selected tier |
| `AssertionIssuer` | Identity assertion issuer |
| `AccessTokenIssuer`, `AccessTokenAudience` | Invoicing access token issuer and internal audience, distinct from requested public resource |

No PROD exchange registration or Portal hosting is required by this local acceptance. Do not add or select a PROD registration merely to exercise development or CI. TEST credentials remain in the respective Identity/fixture systems, not source or browser build configuration.

## Browser authentication ownership

| Step | Owner | Contract |
| --- | --- | --- |
| 1. Sign in | Standalone [Niobium.Identity](https://github.com/niobium-nz/Niobium.Identity/blob/main/docs/authentication/authentication-contract.md) | The typed app-scoped shared client requests email-code delivery, then submits the six-digit code for the same mailbox and registered application; the shared client separately verifies the returned assertion before releasing it. |
| 2. Exchange | [Niobium.Channel.Identity](https://github.com/niobium-nz/Niobium/tree/main/Niobium.Channel.Identity), Blazor integration and Invoicing `/token` | Shared POST/form RFC 8693 + OAuth JSON, no GET/header fallback. The service validates the assertion against the registered application and evaluates existing entitlements. |
| 3. Biller enrollment (new users only) | Invoicing | If the shared exchange returns `registration_required`, the Portal keeps the verified assertion only in memory and submits required business profile values to `/biller/registration`; then repeats the exchange without reusing the consumed verification code. |
| 4. Read authorized resources | Invoicing application API | The shared application bearer reaches `/billees/query`, `/billees/get`, `/invoices/query` and `/invoices/get`. The server derives biller/group ownership and the committed logical invoice lines; the Portal does not request storage SAS or access raw tables. MCP's `/oauth/token` is independent. |

The consuming service-specific UI owns its billing profile form and navigation, not the authentication protocol. The signed shared Identity 5.0.199 package preparation and prior accepted legacy browser proof precede this source-only candidate for the [coordinated Identity migration](https://github.com/niobium-nz/Niobium.Identity/issues/45). The candidate retains biller enrolment, uses only the typed route and does not fall back to the legacy challenge route. Do not merge or use it against actual TEST until the coordinated route, consumer and separately scoped fixture acceptance are established. Delivery acceptance is not an email receipt. See [package and verification evidence](docs/authentication-verification.md#shared-client-preparation-for-identity-45). The [framework migration #21](https://github.com/niobium-nz/Niobium/issues/21) and [Invoicing #109](https://github.com/niobium-nz/Niobium.Invoicing/issues/109) keep the shared server handler/repository/entitlement descriptors as the target. The standalone Identity service is distinct from the `Niobium.Identity` NuGet library. No shared issuer contract is changed by Portal work.

Remembering a sign-in is opt-in. When first moving from the old unscoped cache, or when the explicitly configured application/tier/client/issuer/resource changes, the Portal clears only its three known token/SAS cache entries before shared restoration. The same-context remembered session is preserved. With Remember off, the current credentials remain in memory, not local storage. Legacy resource-signature cache entries are cleared on context changes; the current browser does not acquire resource signatures. With Remember on, reopening the browser can renew a missing/expired application token while the saved assertion is still valid. A truly expired assertion needs fresh verification. The actual TEST issuer assertion expired before the application token in the browser measurement; do not promise automatic refresh after both expire or change service lifetimes to make tests faster.

## Release and browser verification

Build the actual local Release artifact, not a debug stub:

```sh
dotnet publish Niobium.Invoicing.Portal/Niobium.Invoicing.Portal.csproj -c Release --no-restore -o ./portal-release
python3 tests/browser/serve_release.py ./portal-release/wwwroot --port 8765
```

Open `http://127.0.0.1:8765/login` to exercise the static compressed boot loader. `localhost` uses the normal Blazor loader instead. The .NET 10 standalone loader uses top-level `loadBootResource`, not nested Web App options. Keep the built artifact coherent: use a clean publish if package versions change; do not use stale cached assemblies or boot manifests. The project deliberately preserves reflection metadata (`PublishTrimmed=false`) for its existing shared channel and serialization code. Current invoice and Billee reads use the authenticated server-owned query service. They do not register a generic Table repository or storage-grant client, and do not choose physical item layout. Existing invoice submission remains a server-owned request; a transport-uncertain new submission is not replayed automatically. The older `azure-pipelines.yml` references an unrelated AIPro project and is not the Portal deployment pipeline; do not run it for Invoicing.

The normal [Portal checks](.github/workflows/portal-check.yml) workflow runs automatically for PRs and main pushes. It verifies tier configuration and locked package restore, publishes the actual local Release artifact and serves it on loopback with Chromium. The three `verify_offline_*` tests intercept external requests: sign-in/registration, exchange errors and cache renewal, nonempty owned Billee/invoice reads, committed logical lines, editor/navigation races and an uncertain synthetic invoice submission with no automatic unsafe retry. Direct browser Table/SAS traffic is forbidden by the fixture. These checks use synthetic responses, no live credentials or deployment; they are the normal automated browser acceptance, not manual operator QA.

The optional separately scoped real TEST helpers are **not** part of routine operator verification. `verify_test_portal.py` observes actual synthetic registration, owned application POST queries and cache renewal with an existing approved exact Login-row reader; it rejects runtime Table/SAS traffic and does not send a real email or issue an invoice. `verify_test_scoped_items.py` uses a separately scoped synthetic seed/edit fixture. Updated source requires the reviewed owned Billee command service: one application-bearer create, exact owned version/profile readback, then its existing synthetic invoice and edit without notification. All Table/SAS traffic is rejected throughout. Normal hosted checks exercise the actual seed code with entirely intercepted responses and its pure route guard; these are not a fresh live acceptance. These unchanged live helpers remain legacy-only and are not eligible against this typed candidate. Any later live helper requires the applicable approved synthetic scope, reviewed matching fixture and accepted deployed TEST baseline. The normal Invoicing deployed integration exercises the actual server-owned query and issuance contract; no Portal deployment is needed.

See [current browser verification](docs/authentication-verification.md), [invoice line layout](docs/invoice-line-layout.md), [Portal #5](https://github.com/niobium-nz/Niobium.Invoicing.Portal/issues/5) and [Invoicing #167](https://github.com/niobium-nz/Niobium.Invoicing/issues/167) for exact source and acceptance status. Historical direct Table/SAS receipts in the verification document do not describe the current runtime.

## Biller and billee terminology

An interactive biller is the signed-in business issuing invoices. A
billee is its invoice recipient, not an Identity account. The Portal now
uses **Billees** for its directory, with primary route `/billees`.
Use `/billees` for the directory; the old route was intentionally removed.
See the [shared Invoicing terminology and compatibility map](https://github.com/niobium-nz/Niobium.Invoicing/blob/main/docs/biller-billee-terminology.md)
for the remaining legacy protocol/storage identifiers.
