# KIVO offline geofencing acceptance

Historical reference for the retired KIVO device integration. Current Fleet operations use the Admin Fleet API.

ICSCORE publishes device-bound fence leases through the existing authenticated KIVO connection endpoint over HTTPS. The fleet setup still pairs one device with one driver, one vehicle, a primary service area, and a working shift. The lease contains the driver's service areas that are valid throughout that shift. A configured reverse proxy can forward HTTPS using `Kivo__TrustedTlsProxy` set to its immediate IP address. The middleware requires matching `X-Forwarded-For` and `X-Forwarded-Proto` headers from that proxy.

The server validates SRID 4326 polygons before and after E7 quantization. Device payloads hold up to 1,500 ring positions across 64 areas in a 40 KiB response. Coordinates are signed `[longitudeE7, latitudeE7]` pairs. Polygons preserve exterior and interior rings. Each ring must span less than 180° of longitude. Each lease has a monotonic version, a unit ID, an assignment version, a UTC shift window, and a UTC expiry. The lease refreshes in 15-minute intervals with up to 30 minutes of offline validity. Geofence configuration delivery requires the unit key and HTTPS. The firmware commits the verified payload to one of two LittleFS slots and atomically changes the selected slot, digest, and version in NVS before acknowledging.

The NEO-6M supplies location, HDOP, and UTC. A GPS reading expires after three seconds. The default maximum HDOP is 2.50. Points within `max(5 m, 5 m × HDOP)` of an edge are uncertain. If two areas both have a definite inside result, ICSCORE's priority order wins, with area ID breaking ties. By default, three distinct consecutive fixes confirm a transition. Configure the count from 1 to 10 with `KIVO_FENCE_CONFIRM_FIXES`. ICSCORE requires an applied current lease and an eligible device report no more than 15 seconds old before allocating a new order.

## Real ICSCORE fixture

[Mirdamad Str, service area 1](../UserApi.Tests/Fixtures/mirdamad-icscore.geojson) was reconstructed in ICSCORE export format from the local ICSCORE database's stored service-area Polygon and 47 stored resolution-8 H3 indexes. The fixture uses the existing ICSCORE H3 feature renderer. PostGIS geography measurements are rounded to 0.01 m².

| Geometry | Area |
| --- | ---: |
| Service-area Polygon | 7,619,274.37 m² |
| Union of the 47 H3 cells | 35,810,329.16 m² |
| H3 union outside the Polygon | 28,191,054.79 m² |
| Polygon outside the H3 union | 0.00 m² |

44 cells extend outside the Polygon. The H3 union covers about 4.70 times the area of the Polygon. The firmware test rejects `[51.3879835824, 35.7579517428]` inside the H3 union and authorizes `[51.4309672136, 35.7591047277]` after confirmation during an eligible shift.

## Acceptance

| Result | Check | Evidence |
| --- | --- | --- |
| PASS | ICSCORE API build | `dotnet build UserApi/UserApi.csproj` |
| PASS | KIVO HTTPS delivery, credential isolation, applied acknowledgment, stale acknowledgment, multiple assignments, invalid geometry, order gating, and event replay | 10 targeted tests against PostgreSQL/PostGIS, including a live Kestrel HTTPS test |
| PASS | ESP32-S3 Super Mini firmware build | PlatformIO linked the image. Static usage was 69.6% flash and 16.4% RAM |
| PASS | Firmware payload and offline point classification | Host C++ tests executed the firmware decoder and point-in-polygon engine against the real fixture, plus boundaries, holes, islands, overlaps, distinct fixes, GPS loss, shift windows, and expiry |
| PASS | Dashboard build | `npm run build` |
| BLOCKED | Unfiltered ICSCORE solution build and test run | Existing `CardNotificationCacheTests.cs` refers to the removed `ICardRepository`. A temporary MSBuild override excluded that file. The broader run passed 224 of 225 tests, with an existing `AdminSeed.AdminEmail` configuration assertion failing |
| BLOCKED | On-device persistence, power-loss reboot recovery, rollback rejection, Wi-Fi-loss replay, GPS UART behavior, and LCD verification | ESP32 USB enumeration was observed. Bench verification still requires flashing, controlled power interruption, and physical GPS/LCD tests |

## End-to-end operational scenario

1. In ICSCORE Fleet Management, assign Mirdamad Str to a driver and vehicle. Configure the KIVO unit for that assignment and a current working shift. Pair over HTTPS with the device key and trusted CA, then activate in the existing dashboard.
2. When the device receives the active lease, it commits the snapshot and acknowledges its version. Feed three fresh fixes at the inside point above with HDOP below 2.50. The LCD shows `OK A1`. ICSCORE can issue a paid order with an eligible delivery window in a permitted area.
3. Disconnect Wi-Fi while the lease is valid. The unit continues classifying fixes and recording work status locally. Move through the uncertainty band and confirm three fixes at the H3-only point. New-order eligibility drops at uncertainty. The confirmed exit goes into the persistent event queue. The active order remains available for completion.
4. Restart with Wi-Fi still disconnected. The committed snapshot should load. Fresh GPS UTC and fixes are required to re-establish eligibility. Crossing the shift end or lease expiry prevents new-order eligibility.
5. Restore Wi-Fi. The unit posts its current GPS and work state, replays the timestamped exit through existing KIVO sync, and downloads any newer lease. ICSCORE deduplicates repeated journal uploads and preserves the active order when recording the exit.

The HTTPS exchange and the geometry outcomes were exercised separately in automated tests. Steps that depend on a physical unit remain bench acceptance checks.
