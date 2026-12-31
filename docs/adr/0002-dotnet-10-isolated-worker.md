# ADR 0002: Target .NET 10 with the Azure Functions isolated worker

- **Status:** Accepted
- **Date:** 2026-12-31

## Context

.NET 6 is out of support, and Microsoft ended support for the Azure Functions in-process model on November 10, 2026. The existing dependency set also reports known Azure.Identity vulnerabilities. Microsoft lists .NET 10 with the isolated worker model as generally available until November 2028.

## Decision

Target `net10.0` in every project and migrate the function app to the isolated worker model using `Azure.Functions.Sdk`.

- Use ASP.NET Core integration to preserve the existing HTTP routes and `IActionResult` responses.
- Replace `FunctionsStartup` with an isolated-worker `Program.cs` and retain Application Insights.
- Set `FUNCTIONS_WORKER_RUNTIME` to `dotnet-isolated` locally and in Azure.
- Update Azure SDK, Microsoft.Extensions, Newtonsoft.Json, and test dependencies to patched versions.
- Keep the existing external 15-minute webhook schedule and synchronization behavior unchanged.

## Consequences

- Azure must be configured for the .NET 10 isolated stack at the same time as the migrated code is deployed; use a staging slot where possible to avoid a runtime/payload mismatch.
- .NET 10 on Linux requires Flex Consumption rather than the Linux Consumption plan. Other hosting plans must explicitly support the .NET 10 isolated stack.
- Local development requires a .NET 10 SDK and current Azure Functions Core Tools.
- Deployment automation and infrastructure definitions must be updated to use `dotnet-isolated` and .NET 10.
