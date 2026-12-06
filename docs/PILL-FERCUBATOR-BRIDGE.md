# RAPT Pill → Fercubator bridge — reference spec

*As of 2026-11-11. Describes the working setup and everything needed to rebuild it in another project.*

> **2026-12-06:** copied into this repo as reference for the app's devices (M5). The bridge phone
> and the SQLite server are replaced by the home server, a Radxa ROCK 4C+ that runs all the time
> ([`docs/app/SYSTEM.md`](app/SYSTEM.md) C2). The protocols in §4 and the safety rules in §5 still
> apply; the rest describes the phone setup as it was.

## 1. Goal

Make the **Brewolution Fercubator Connect** regulate on the **RAPT Pill**'s beer temperature,
log every Pill reading at full resolution for our own app (curves etc.), and alert when something
in the chain breaks — without depending on RAPT's cloud.

The two devices are not compatible. The trick: the Fercubator natively accepts a **Tilt**
hydrometer over Bluetooth, so a bridge reads the Pill and **re-broadcasts it as a fake Tilt**.

## 2. Connection chain (target setup)

```
                    Bluetooth (plaintext v2 adverts, every 5 min)
RAPT Pill ─────────────────────────────────────────▶ Bridge phone (Android, always on charger)
(in fermenter)                                        │
                                                      ├─ BLE iBeacon "red Tilt" ──▶ Fercubator Connect
                                                      │                              (regulates on it;
                                                      │                               wired probe = fallback)
                                                      │                                   │ Wi-Fi
                                                      │                                   ▼
                                                      │                              BrewCreator cloud
                                                      │                              (logs SG/temp, holds target)
                                                      │
                                                      ├─ HTTP POST batches (when reachable) ──▶ Server (PC → later Raspberry Pi)
                                                      │                                         SQLite + web page + API
                                                      │                                              │
                                                      │                                              ▼
                                                      │                                         Our app (curves)
                                                      │
                                                      └─ HTTPS POST alerts ──▶ ntfy.sh topic ──▶ ntfy app / e-mail
```

- **Control loop is fully local** (Pill → phone → Fercubator), needs no internet.
- **Data upload is store-and-forward**: phone keeps every reading, sends when the server is reachable.
- **Remote viewing** later: server on a Raspberry Pi + Tailscale on Pi and own phone (no port forwarding).

## 3. Components

| Component | Role | Notes |
|---|---|---|
| RAPT Pill (firmware 2.0+) | Measures beer temp + SG | Telemetry set to **Bluetooth**, interval 5 min |
| Bridge phone | Reads Pill, fakes Tilt, stores + uploads readings, sends alerts | Old Android (Huawei, EMUI); BLE advertising support required |
| Fercubator Connect | Heats/cools chamber | Menu page 2 → **Tilt** → **red**; keep wired probe on fermenter |
| Server | Stores readings, serves API + web page | ASP.NET Core 8 + SQLite; port 5080; LAN only |
| ntfy.sh | Alert delivery only | Push via ntfy app; e-mail needs ntfy.sh account + token |
| BrewCreator | Fercubator cloud | Optional: unofficial API to set target temperature (section 9) |

## 4. Protocols

### 4.1 RAPT Pill Bluetooth advert (what the bridge reads)

BLE manufacturer data, company ID **`0x4152`** (bytes spell "RA"). Android's
`getManufacturerSpecificData(0x4152)` returns the payload **without** the company ID:

| Offset | Size | Field | Conversion |
|---|---|---|---|
| 0–1 | 2 | `"PT"` | prefix |
| 2 | 1 | version | `0x01`, `0x02` plaintext; `0xB7` encrypted (ignore) |
| 3 | 1 | (v2) padding | |
| 4 | 1 | (v2) gravity velocity valid | bool |
| 5–8 | 4 | (v2) gravity velocity | float32 BE, points/day, negative when falling |
| 9–10 | 2 | temperature | uint16 BE: raw / 128 − 273.15 = °C |
| 11–14 | 4 | gravity | float32 BE: raw / 1000 = SG |
| 15–20 | 6 | accel x, y, z | int16 BE each, / 16 |
| 21–22 | 2 | battery | int16 BE / 256 = % |

- Metrics payload length is **23 bytes**. 24-byte `PT` frames exist; they are not telemetry — skip.
- v1 has the MAC at 3–8 instead of the velocity fields; the other offsets are the same.
- The Pill repeats the same packet for a while after each measurement → **a new measurement = different bytes**. Dedupe on the raw bytes; timestamp = when first seen.
- Test vector (payload, without company ID):
  `50 54 02 00 01 C1 6D 26 14 92 6B 44 7F 52 C9 31 C9 02 2D 29 97 3F 46`
  → 19.69 °C, SG 1.0213, velocity −14.82 pts/day, battery 63 %.
- Scan with a filter: company `0x4152`, data prefix `50 54` (keeps scanning alive with screen off).
- Our Pill: BLE address `08:B6:1F:45:1D:DA`.

**Plaintext packets only exist in Bluetooth telemetry mode.** In Wi-Fi mode the Pill only sends
`0xB7` (encrypted, firmware 2.0). These are what RAPT's own controllers read; they're encrypted
with a key from RAPT's cloud and not publicly decoded. Don't build on them.

### 4.2 Tilt iBeacon (what the bridge sends, what the Fercubator reads)

Manufacturer data, company **`0x004C`** (Apple), payload:

```
02 15 | A4 95 BB 10 C5 B1 4B 44 B5 12 13 70 F0 2D 74 DE | MAJOR (2B) | MINOR (2B) | C5
 iBeacon   UUID — 4th byte = colour (10 = red)              °F whole    SG×1000     −59 dBm
```

- Colours (4th UUID byte): `10` red, `20` green, `30` black, `40` purple, `50` orange, `60` blue, `70` yellow, `80` pink.
- Example 20 °C / SG 1.050 → major `0x0044` (68), minor `0x041A` (1050).
- **Critical finding:** the Fercubator ignores the beacon unless the advert starts with the BLE
  **flags** field (`02 01 06`), like a real Tilt. Android only adds flags when advertising is
  **connectable** → advertise with `setConnectable(true)`. Full advert:
  `02 01 06  1A FF 4C 00 02 15 <uuid> <major> <minor> C5`.
- No device name, no TX power record (31-byte limit).
- Only restart the advert when major/minor change.
- Resolution is whole °F (~0.56 °C steps).
- **To test:** Tilt Pro format (major = °F × 10, minor = SG × 10000; e.g. 680 / 10500). If the
  Fercubator shows 20.0 °C / 1.050, use it for 10× finer control.

### 4.3 Phone → server upload

`POST http://<server>:5080/rapt/upload?key=<KEY>` with `Content-Type: application/json`:

```json
[
  {"measuredAt": "2026-11-11T09:50:00.123Z", "deviceId": "08:B6:1F:45:1D:DA",
   "temperatureC": 18.12, "gravity": 1.0124, "battery": 63.3, "gravityVelocity": -2.4}
]
```

- Response `{"received": n, "added": m}`. Server ignores rows it already has (unique device + time), so resending a batch is safe.
- Phone sends in batches of 200, oldest first, stops at the first failure.

### 4.4 Alerts → ntfy

`POST https://ntfy.sh/<private-random-topic>` with headers `Title`, `Priority` (`high`/`default`),
`Tags`; body = message. E-mail: header `Email: <address>` + `Authorization: Bearer tk_…`
(ntfy.sh account with that address verified; free plan 5 e-mails/day). If the e-mail send fails,
resend without `Email` so the push still arrives.

## 5. Bridge phone — behaviour

**Runtime**
- Android foreground service (type `connectedDevice`), permanent notification, partial wake lock, `START_STICKY`.
- Wi-Fi lock while uploads are configured.
- Permissions: `BLUETOOTH_SCAN`, `BLUETOOTH_ADVERTISE`, `POST_NOTIFICATIONS` (12+); `ACCESS_FINE_LOCATION` + Location switched on (6–11); `INTERNET`; cleartext HTTP allowed (LAN server).
- Restart the BLE scan every 20 min (Android throttles long scans).

**Per Pill measurement**
1. Parse (4.1); ignore other devices if a Pill address is configured.
2. Update the fake Tilt (4.2).
3. Save to local SQLite (`measured_at, device_id, temperature_c, gravity, battery, gravity_velocity, uploaded`).
4. Try upload immediately; also retry every 2 min.
5. Prune uploaded rows older than 30 days.

**Safety / fallback**
- If the newest reading is older than the **fall-back time** (~20 min at a 5-min interval), stop the fake Tilt → the Fercubator regulates on its **wired probe**. Never keep broadcasting stale data.
- Reject implausible temperatures (outside −10…60 °C).

**Alerts** (one when a problem starts, one when it clears; retry unsent every minute)

| Alert | Trigger |
|---|---|
| No fresh Pill data | newest reading older than fall-back time, or none since start |
| Bluetooth broadcast failed | advert start failure |
| Bridge stopped / restarted | fatal error, or Android killed + restarted the service |
| (Wi-Fi sources only) source down / suspicious message | fetch failing 15 min / message rejected |

**Settings**: source, server address + key, Pill address, fall-back minutes, alert topic,
alert e-mail, ntfy token. Constants: Tilt colour (red), upload interval 2 min, scan restart 20 min.

**Phone hardening (Huawei/EMUI)**: battery optimisation off; Settings → Battery → App launch →
manual with auto-launch, secondary launch, run in background on; on the charger; auto system/app
updates off; enable battery protection if available. Not auto-started after reboot (open app → Start).

## 6. Server — behaviour

- ASP.NET Core 8 minimal API + `Microsoft.Data.Sqlite`, listens on `0.0.0.0:5080`.
- Auth: shared key (≥ 16 chars) via `?key=` or header `X-Relay-Key`, constant-time compare.
- Firewall must allow inbound 5080 from the LAN.

| Endpoint | Purpose |
|---|---|
| `POST /rapt/upload` | Phone uploads (4.3) |
| `GET /rapt/latest[?device=]` | Newest reading |
| `GET /rapt/readings?from=&to=[&device=]` | History (ISO times, default last 7 days) |
| `GET /` | Web page: latest temp / SG / battery / age + charts (24 h, 3 d, 7 d, 30 d) |
| `GET /health` | `{"ok": true}` |
| `POST /rapt/webhook`, `GET /rapt/events` | Only for the RAPT Brew webhook route (section 8) |

Table `readings`: `measured_at` (ISO UTC text), `received_at`, `device_id`, `temperature_c`,
`gravity`, `battery`, `rssi`, `gravity_velocity`; unique index on `(device_id, measured_at)`.

**Later:** run it on a Raspberry Pi 4/5 (64-bit OS) 24/7; reach it from outside with Tailscale on
the Pi and on our own phone. Avoid port forwarding (would expose plain HTTP + key).

## 7. Device setup checklist

- [ ] Pill: RAPT Brew app → telemetry **Bluetooth**, interval **5 min**.
- [ ] Fercubator: menu page 2 → Tilt → **red**; wired probe on the fermenter (insulated) as fallback.
- [ ] Fercubator Wi-Fi (for BrewCreator): setup AP `FerminatorWiFi` / `12341234`, page `192.168.4.1`, 2.4 GHz only. Works on a phone hotspot; home Wi-Fi still stalls at the server step (likely router filtering — check device list, guest/isolation, IoT protection, port 8883).
- [ ] BrewCreator: Fercubator added by serial (back of unit); Tilt added by typing `Tilt` as S/N.
- [ ] Phone: app installed, Bluetooth source, server address + key, Pill address, fall-back 20 min, alert topic subscribed in ntfy app, "Send test alert" OK.
- [ ] Server: key set, running, firewall open, web page shows readings.

## 8. Routes we tried and why they're not the main path

| Route | Status |
|---|---|
| Legacy RAPT cloud API (`id.rapt.io` / `api.rapt.io`, API secret from app.rapt.io) | **Dead for us**: firmware 2.0 Pills no longer report there (our last entry was 18 days old); old portal closes after 2026-12-31 |
| RAPT Brew custom webhook ("Brew Stream") → ntfy.sh → phone | **Works** but slow: up to ~17 min old data at a 15-min interval → beer swung 17.7–18.6 °C over ~4 h. Payload undocumented; observed envelope `{"event":"telemetry","deviceId":…,"data":{"temperature","gravity","battery","rssi"}}`, gravity may be 1050 or 1.050, `temp_units` may be F. Anyone with the topic can post → validate device, range, jumps |
| RAPT Brew webhook → own server | Needs public HTTPS (tunnel, VPS, or port forwarding + public IP, no CGNAT) |
| Decrypting `0xB7` | Not publicly solved; key from RAPT cloud; fragile |
| Offsetting the reported temperature to steer the Fercubator | Rejected: fake values in BrewCreator, probe fallback runs at wrong setpoint |
| ESP32 instead of phone | Same logic, viable cheap alternative (NimBLE, flags set explicitly) |

## 9. Optional: control the Fercubator's target from our app (BrewCreator, unofficial)

Reverse-engineered from the open-source Home Assistant integration; may change without notice.

- **Login (OIDC + PKCE):** `GET https://identity.brewcreator.com/Account/Login` → read `__RequestVerificationToken`;
  `POST /account/login?returnurl=<urlencoded /connect/authorize?client_id=brew-creator&redirect_uri=https://brewcreator.com&response_type=code&scope=openid profile email phone roles brewer-access offline_access&nonce&state&code_challenge&code_challenge_method=S256>`
  with `Email`, `Password`, token → redirect carries `code`;
  `POST https://identity.brewcreator.com/connect/token` (`grant_type=authorization_code`, `client_id=brew-creator`, `code`, `code_verifier`, `redirect_uri`) → access + refresh token. Refresh with `grant_type=refresh_token`.
- **REST** (`https://api.brewcreator.com`, Bearer token):
  - `GET /api/v1.0/equipments?PageSize=100&PageNumber=1&Logic=And&Filters=&Sorts=` — Fercubator + Tilt
  - `PUT /api/v1.0/equipments/{id}` with `{"setTemperature": 18.0}` / `{"isRegulatingTemperature": true}` / `{"fanSpeed": 2}`
- **Live:** SignalR at `wss://api.brewcreator.com/telemetry` (negotiate, handshake, `SubscribeToUser` `["devicetwin"]`, ping `{"type":6}` every 10 s).
- **Scheduler idea:** profile = steps of (target °C, duration); send one `setTemperature` per step change; re-send current target on reconnect. Fercubator keeps regulating locally between calls.

## 10. Open items

- [ ] Tilt Pro test (major 680 / minor 10500) → finer control if supported.
- [ ] Fercubator on home Wi-Fi (router filtering?).
- [ ] Auto-start the bridge after phone reboot (boot receiver).
- [ ] Watch Pill battery at the 5-min Bluetooth interval.
- [ ] Move server to a Raspberry Pi + Tailscale.
- [ ] A watchdog outside the phone (server alerts if no upload for N hours) — the phone can't report its own death.

## 11. Sources

- Ferminator/Fercubator Connect manual: https://manuals.online/brewolution/controllers/ferminator-connect/user-manual/115oh
- RAPT Pill BLE parser + test vectors: https://github.com/sairon/rapt-ble
- RAPT BLE protocol notes (0xB7, framing): https://github.com/BestEnemies/Rapt-Details
- Firmware 2.0 / Brew Stream payload: https://github.com/sbaird123/rapt-brewing-hacs
- BrewCreator integration (API): https://github.com/bjorncs/ha-brewcreator
- Tilt as iBeacon: https://www.espruino.com/Tilt%20Repeater
- ntfy publish docs: https://docs.ntfy.sh/publish/
