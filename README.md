# Niobium.Invoicing.Portal

This repository contains the Blazor WebAssembly UI for Niobium.Invoicing. This guide distinguishes the checked-in client from the agreed authentication migration.

## Browser authentication: issuer, client and service

| Step | Owner | Contract |
| --- | --- | --- |
| 1. Sign in | Standalone [Niobium.Identity](https://github.com/niobium-nz/Niobium.Identity/blob/main/docs/authentication/authentication-contract.md) service | Completes authentication and returns an application-bound Identity assertion. Its login/challenge contract is not the application's token exchange. |
| 2. Exchange the assertion | [Niobium.Channel.Identity](https://github.com/niobium-nz/Niobium/tree/main/Niobium.Channel.Identity) and its Blazor integration, talking to Invoicing `/token` | Use the supported v5 form POST with the registered public client and public HTTPS resource; read the token and expiry from OAuth JSON. No GET exchange, Authorization response-header fallback or secret in the browser. |
| 3. Call the API | Invoicing | Uses its signed application token and checks the user's access to the requested biller/resource. `/oauth/token` is for MCP, not Portal sign-in. |

The intended server implementation is the shared Platform.Identity handler and its existing resource entitlement descriptors; the [current Invoicing-specific handler and migration](https://github.com/niobium-nz/Niobium.Invoicing/issues/109) do not require hand-written exchange logic in the Portal. The standalone Identity service is not the NuGet contract package that shares its name.

## Current checked-in UI vs required migration

At [9305e05](https://github.com/niobium-nz/Niobium.Invoicing.Portal/commit/9305e0511e804fb7897505d2e3478c8bbd63efe2), the [Portal](Niobium.Invoicing.Portal/Niobium.Invoicing.Portal.csproj), [Core](Niobium.Invoicing.Core/Niobium.Invoicing.Core.csproj) and [UI](Niobium.Invoicing.UI/Niobium.Invoicing.UI.csproj) projects still use 3.4.30-era shared libraries; the Portal targets net9.0. [AddPortal](Niobium.Invoicing.Portal/DependencyModule.cs) registers the shared Blazor client with hardcoded production hosts and Debug test mode. This explains why the old GET/header exchange is incompatible: the API returns 405 for GET at `/token`. It does not establish which build a particular browser is serving.

[Portal #1](https://github.com/niobium-nz/Niobium.Invoicing.Portal/issues/1) is the immediate compatibility fix. Upgrade the compatible target framework (the v5 Blazor client requires net10.0), SDK and resolved shared packages together. Use the shared client, not a private protocol implementation. Configure matching Identity, Profile and Invoicing endpoints in each tier (TEST → TEST; PROD → PROD), the public client, service resource and registered logical application. With multiple groups, make the same registered selection for enrollment and exchange. A public client ID is not a password. An unknown biller needs registration; a temporarily unavailable Profile service requires a retry, not another sign-up.

**Release acceptance:** publish the actual Release browser artifact to TEST, load it from its real origin with the [compressed loader](Niobium.Invoicing.Portal/wwwroot/index.html), sign in with a designated test biller, read an owned record and verify expiry/renewal. Verify POST/form and OAuth JSON without recording credentials. Check both clean and previously cached sessions. Record exact Portal/API commits, resolved package versions and environment. A Debug stub, unit test, API health check or invoice-link read does not exercise this path.

The UI migration can be verified against the existing POST API before the server refactor. [Framework #21](https://github.com/niobium-nz/Niobium/issues/21) and [Identity docs #25](https://github.com/niobium-nz/Niobium.Identity/issues/25) explain the shared ownership boundary. This is documentation, not a claim that a new UI has shipped.
