# KIVO dispatch and tracking

Historical reference for the retired KIVO device integration. Current Fleet operations use the Admin Fleet API.

## Publish a route

1. In **Fleet Management**, register a driver and a vehicle. Assign the vehicle and at least one active Access Area polygon to the driver.
2. Open **KIVO Dispatch and Tracking** from Fleet Management or go to `/dashboard/fleet/kivo`. Register the device, choose its driver, vehicle, service area and working shift, then save configuration. Each configuration save issues a fresh key. Provision that key by USB, wait for the device to acknowledge the configuration version (Paired), then activate it. Activation requires a connection within the last 35 seconds.
3. Select the KIVO unit, driver, vehicle, and route start. Use the last GPS fix when it is the intended starting point. Select up to 80 eligible orders and publish. A plan with no orders still enables location and geofence monitoring during the shift.
4. Use **Re-optimize remaining** to publish a new revision from the last GPS fix when it is at most five minutes old. The planner otherwise uses the previous start. Completed stops stay in history and are excluded from the new revision.

The server orders paid, dispatchable stops by delivery window start and order ID. The device resolves overlapping authorized areas by service-area priority and ID. For overlapping order destinations, the order’s recorded area wins when it still covers the address.

## Device lifecycle

Devices progress through Registered, Configured, Paired, Active and Inactive. Existing devices start Registered after migration and require setup. A driver and vehicle can each be assigned to one configured KIVO. Deactivate and release the previous assignment before reassignment. Configuration and key rotation revoke previous credentials, retire the current route and preserve history.

The device calls authenticated `POST /api/kivo/units/{id}/connection`, persists its configuration, then acknowledges its version. Routes and telemetry require Active. A configured shift contains the entire selected delivery window in the service area's timezone. Windows are routed chronologically. Orders without a matching window remain pending. Cancellation, address and schedule changes are reconciled on the next plan poll.

The device evaluates the last applied geofence lease during a Wi-Fi outage. The lease renews every 15 minutes and expires within 30 minutes of issue. The configured shift also limits eligibility. Queued transition and completion records stay in flash. See [Offline geofencing acceptance](offline-geofencing.md) for the operation sequence and test results.

## Connect the ESP32-S3

KIVO uses a 2.4 GHz Wi-Fi network or phone hotspot. For offline geofencing, pair it with an HTTPS origin and the PEM certificate of the trusted root CA. The firmware validates the certificate. For a trusted local Wi-Fi network, the optional Compose file adds a LAN listener for KIVO while the dashboard continues to use its loopback listener.

```sh
ICSCORE_KIVO_LAN_ADDRESS=192.168.1.20 ICSCORE_API_PORT=5324 ICSCORE_MQTT_PORT=12884 \
  docker compose -f compose.yml -f deploy/docker/compose.kivo-lan.yml up -d --build --wait
```

Replace `192.168.1.20` with the host's actual address. Connect the computer and device to a network that permits traffic between clients. The device uses a URL such as `http://192.168.1.20:5334`. `localhost` on the ESP32 points to the ESP32 itself. The dashboard generates pairing commands with an explicit HTTP opt-in for legacy local plan and tracking tests. Authorization configuration is served over HTTPS. [Espressif Arduino Wi-Fi API](https://docs.espressif.com/projects/arduino-esp32/en/latest/api/wifi.html)

From the `firmware` directory, use USB to flash and open a 115200-baud serial monitor. This 4 MB build uses a single firmware slot and a LittleFS data partition. Geofence snapshots use two LittleFS slots and an NVS commit record.

```sh
pio run -e esp32-s3-super-mini -t upload
pio device monitor -b 115200
```

Send one command per line. The examples use placeholders. In the dashboard pairing panel, enter the reachable backend URL and paste the generated `KIVO` command into the monitor.

```text
WIFI {"ssid":"YOUR_WIFI","password":"YOUR_WIFI_PASSWORD"}
KIVO {"url":"https://YOUR_SERVER","id":"DEVICE_ID_FROM_DASHBOARD","key":"DEVICE_KEY_FROM_DASHBOARD","caPem":"YOUR_ROOT_CA_PEM"}
STATUS
WIFI SCAN
ROUTE
DONE 123
```

Pairing settings are stored on the device. Turn off terminal echo when entering secrets. The commands `STATUS` and `ROUTE` show the running state and ordered stop coordinates without displaying the device key. `DONE <orderId>` records physical stop progress, independently of payment and commerce fulfillment statuses.

## Offline behavior and alerts

- KIVO commits the latest validated route to flash before applying it. The TFT shows the next order, remaining stops, the geofence result, and speed or the current stop duration. It can run from the cached route after a reboot.
- Speed comes from the GPS receiver, with a distance-over-time fallback for consecutive fresh fixes. The device reports a stop after 20 seconds below 2 km/h. The dashboard shows the start and the duration observed at the last fix. A fix gap ends the current local measurement.
- KIVO queues valid GPS positions about every 10 seconds and when the fence or stationary state changes. Regular samples have room for roughly 19 hours at that rate. Additional space is reserved for transitions and stop completions. The device retains a record until the API acknowledges its batch. The server deduplicates retries by device, boot, and sequence.
- The server checks positions against the polygons downloaded with that route revision. It raises an alert after 15 seconds of consecutive outside observations and closes the episode when a valid fix returns inside. Offline alert records show both when the departure was observed and when the server received it. An internet outage delays server delivery until reconnect.
- The dashboard refreshes every 10 seconds. Unacknowledged alerts are counted in the device selector. Acknowledgement records review separately from the vehicle’s actual return.
