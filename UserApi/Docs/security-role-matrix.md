# Security and role matrix

| Capability | Anonymous | User | Operator | Admin | Service identity |
|---|---|---|---|---|---|
| Catalog read | No | Yes | Yes | Yes | Explicit identity only |
| Catalog mutate | 401 | 403 | Yes | Yes | Denied unless explicitly granted |
| Pricing mutate | 401 | 403 | 403 | Yes | Denied unless explicitly granted |
| Inventory mutate | 401 | 403 | Yes | Yes | Explicit identity only |
| Admin access | 401 | 403 | 403 | Yes | Denied |

Policies are `Catalog.Read`, `Catalog.Manage`, `Pricing.Manage`, `Inventory.Manage`, and `Admin.Access`. Legacy Product create routes require `Catalog.Manage`; the primary Admin controllers retain role checks. Internal jobs execute only from registered server-side jobs and must not be exposed as public API actions.

The current repository proves policy metadata and the normal ASP.NET authorization middleware configuration. A complete 401/403 HTTP matrix with expired/revoked tokens remains an environment acceptance gate.
