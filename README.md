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

PROD currently has no exchange registration; do not run the Portal against it or add registrations just to exercise local development. TEST credentials remain in the respective Identity/fixture systems, not source or browser build configuration.

## Browser authentication ownership

| Step | Owner | Contract |
| --- | --- | --- |
| 1. Sign in | Standalone [Niobium.Identity](https://github.com/niobium-nz/Niobium.Identity/blob/main/docs/authentication/authentication-contract.md) | Shared Channel client requests one verified-email challenge, then redeems the eight-digit code in the same registered application; Identity returns its signed assertion. |
| 2. Exchange | [Niobium.Channel.Identity](https://github.com/niobium-nz/Niobium/tree/main/Niobium.Channel.Identity), Blazor integration and Invoicing `/token` | Shared POST/form RFC 8693 + OAuth JSON, no GET/header fallback. The service validates the assertion against the registered application and evaluates existing entitlements. |
| 3. Biller enrollment (new users only) | Invoicing | If the shared exchange returns `registration_required`, the Portal keeps the verified assertion only in memory and submits required business profile values to `/biller/registration`; then repeats the exchange without reusing the consumed verification code. |
| 4. Read authorized resources | Invoicing and shared resource client | Shared access token and resource-token flow, owner-scoped table reads. MCP's `/oauth/token` is independent. |

The consuming service-specific UI owns its billing profile form and navigation, not the authentication protocol. The [framework migration #21](https://github.com/niobium-nz/Niobium/issues/21) and [Invoicing #109](https://github.com/niobium-nz/Niobium.Invoicing/issues/109) keep the shared server handler/repository/entitlement descriptors as the target. The standalone Identity service is distinct from the `Niobium.Identity` NuGet library. No shared issuer contract is changed by Portal work.

Remembering a sign-in is opt-in. When first moving from the old unscoped cache, or when the explicitly configured application/tier/client/issuer/resource changes, the Portal clears only its three known token/SAS cache entries before shared restoration. The same-context remembered session is preserved. With Remember off, credentials and resource signatures remain in memory, not local storage. With Remember on, reopening the browser can renew a missing/expired application token while the saved assertion is still valid. A truly expired assertion needs fresh verification. The actual TEST issuer assertion expired before the application token in the browser measurement; do not promise automatic refresh after both expire or change service lifetimes to make tests faster.

## Release and browser verification

Build the actual local Release artifact, not a debug stub:

```sh
dotnet publish Niobium.Invoicing.Portal/Niobium.Invoicing.Portal.csproj -c Release --no-restore -o ./portal-release
python3 tests/browser/serve_release.py ./portal-release/wwwroot --port 8765
```

Open `http://127.0.0.1:8765/login` to exercise the static compressed boot loader. `localhost` uses the normal Blazor loader instead. The .NET 10 standalone loader uses top-level `loadBootResource`, not nested Web App options. Keep the built artifact coherent: use a clean publish if package versions change; do not use stale cached assemblies or boot manifests. The project deliberately preserves reflection metadata (`PublishTrimmed=false`) because the existing shared repository/channel code is not trim-compatible. The Portal uses the existing `CloudTableRepository<T>` and table client factory with closed registrations for its three entity types instead of the mismatched open generic descriptor. This does not implement a new repository or bypass auth. The older `azure-pipelines.yml` references an unrelated AIPro project and is not the Portal deployment pipeline; do not run it for Invoicing.

`tests/browser/verify_offline_expiry.py` uses a loopback-only local Release with every external request intercepted. It verifies UI sign-in, registration, protected page, resource-token/table read and simulated expiry renewal with no live access. `tests/browser/verify_test_portal.py` needs Playwright/Chrome, an existing Azure CLI session with the dedicated TEST Login table reader, and the exact TEST local artifact on a loopback origin. The real test permits only that origin and the exact TEST Identity, Invoicing and storage HTTPS endpoints; it refuses all other origins. It generates an independent synthetic `ivc-...@test.invalid` account, checks that exact row only, verifies code consumption, registration, POST/form JSON exchange, owned Billee and Invoice reads, remembered-cache renewal and separately `--no-remember` with no stored credentials. It does not send a real email, issue invoices, or access a real billee's records.

Hosted `Portal checks` builds the Release TEST artifact without deployment or secret-bearing tests. The owner-approved local browser evidence is independent of the hosted build. See [local browser verification](docs/authentication-verification.md) for exact package, artifact, deployed TEST and browser evidence, and [Portal #1](https://github.com/niobium-nz/Niobium.Invoicing.Portal/issues/1) for change history.

## Biller and billee terminology

An interactive biller is the signed-in business issuing invoices. A
billee is its invoice recipient, not an Identity account. The Portal now
uses **Billees** for its directory, with primary route `/billees`.
Use `/billees` for the directory; the old route was intentionally removed.
See the [shared Invoicing terminology and compatibility map](https://github.com/niobium-nz/Niobium.Invoicing/blob/main/docs/biller-billee-terminology.md)
for the remaining legacy protocol/storage identifiers.
