# 05 Fulfillment

Status: Partially Covered / Not Ready for full external delivery.

Existing coverage indirectly exercises fulfillment through Pricing order/payment tests and outbox tests. This pass added dedicated `FulfillmentHttpClient` contract tests with a fake `HttpMessageHandler`.

Implemented in this pass:

- Missing token responses now fail fast with `FulfillmentException` instead of caching a blank token.
- Token acquisition is verified to happen once while the cached token is valid.
- Fulfillment requests are verified to carry the existing Authorization header contract.
- Numeric fulfillment `status` values are verified to deserialize into string status values.
- HTTP non-success responses are verified to throw with status code and response body.
- `AdminFulfillmentController` now requires `Admin,Operator` authorization.
- `MockFulfillmentController` is hidden from API explorer and returns `404` in Production.
- Regression test: `SecurityArchitectureTests.MockFulfillment_InProduction_ReturnsNotFound`.
- Regression test: `SecurityArchitectureTests.SensitiveControllers_RequireExpectedRoles`.

Key risks:

- Live external API tests must be opt-in.
- `FulfillmentRegistrationRequestedHandler` and `FulfillmentOrderStateSyncJob` still need dedicated behavior tests.
- External fulfillment sandbox contract tests are still pending.
