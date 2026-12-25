# ICSCORE consumes the ICSCO provider

ICSCORE is the consumer. ICSCO is authoritative for the fifteen extracted business capabilities. The adapter is
registered as `IIcscoProviderClient` and is disabled until deployment supplies an ICSCO URL and confidential OAuth2
credential. ICSCO must never be configured to call this UserApi back.

## Configuration

Inject secrets through the deployment secret store; do not put them in `appsettings.json`:

```text
Icsco__Enabled=true
Icsco__BaseUrl=https://icsco.internal.example/
Icsco__ClientId=icscore-production
Icsco__ClientSecret=<secret-store-reference>
Icsco__Scopes__0=catalog:read
Icsco__Scopes__1=pricing:quote
Icsco__Scopes__2=inventory:reserve
Icsco__Scopes__3=delivery:read
Icsco__Scopes__4=serviceability:check
Icsco__Scopes__5=orders:manage
Icsco__Scopes__6=payments:manage
Icsco__Scopes__7=refunds:manage
Icsco__Scopes__8=wallet:read
Icsco__Scopes__9=notifications:manage
```

The provider client obtains and caches an OAuth2 client-credentials token, sends `X-Correlation-ID` on every request,
sends `Idempotency-Key` on mutations, and exposes a resource for each service:

- `IdentityAccess`
- `CustomerProfiles`
- `FinancialReference`
- `ProductCatalog`
- `Merchandising`
- `Pricing`
- `Inventory`
- `Delivery`
- `Orders`
- `Fulfillment`
- `Payments`
- `Refunds`
- `Wallet`
- `Notifications`

Example:

```csharp
public sealed class OrderGateway(IIcscoProviderClient icsco)
{
    public Task<IcscoOrder?> CreateAsync(
        CreateIcscoOrder request,
        string idempotencyKey,
        string correlationId,
        CancellationToken cancellationToken) =>
        icsco.Orders.PostAsync<CreateIcscoOrder, IcscoOrder>(
            "", request, idempotencyKey, correlationId, cancellationToken);
}
```

Keep request/response DTOs in a ICSCORE anti-corruption layer. Roll out one capability at a time: backfill provider
identifiers, shadow reads, compare results, route writes to ICSCO, then route reads to ICSCO. Never dual-write without
an Outbox-backed reconciliation path. After a capability's write cutover, ICSCO remains its source of truth.
