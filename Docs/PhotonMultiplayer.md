# Photon multiplayer

## Installed

- Project: `C:/repos/Unity/BattleCitiesUnity`, Unity 6000.6.0f1.
- SDK: official Photon Fusion 2.1.3 Stable Build 2390.
- Photon application: Battle Cities, Fusion 2, `dedb8ea5-35ab-42a2-a8af-9d5461c4d72c`.
- Architecture: one player hosts; 60 Hz authoritative simulation, 30 Hz snapshots, up to four players.
- Rooms use the same application version (`battlecities-14`) and a region encoded in their join code. Change the application version when making incompatible network schema changes.

## Automatic pilots in Compete

1. Apply API migration `041_compete_pilots` before starting the updated API. Update the dashboard, game clients and any dedicated servers together. Photon protocol `battlecities-14` keeps older room schemas separate.
2. In **Admin → 2v2 pilots**, select **Turn on**. The setting defaults to off. Only authorized admins can change it. Waiting public Team Battle hosts check the setting every five seconds. A new room waits for a successful response. An expired response stops new pilots after 15 seconds.
3. When at least one person is present, the first computer pilot takes a free seat after 12 seconds. More join one at a time every six seconds. From the first player’s perspective the seats fill in order of Rival 1, Teammate, then Rival 2. Incoming people take open seats first and retain priority over pilots if the final seat fills during connection. The lobby keeps the objective visible and shows plain callsigns. The ready total includes all occupied seats and shows a separate CPU count in mixed rooms. Turning the switch off clears waiting pilots on the next check. Existing full rosters keep their pilots for the round. Solo, private rooms, other modes and reconnect slots are unaffected.
4. Fusion state authority drives the tanks through ordinary commands and replicates the pilot seats, callsign seed and round identifier. Bots do not send inputs, use wallets or spend inventory. Online 2v2 has exactly four seats and no extra support waves, including all-human rooms. Both people and pilots respawn on their assigned pad beside their eagle. If the pad is occupied the simulation waits for it to clear. Capture the Flag, local arena practice and old replays retain their original reinforcement and respawn rules.
5. **Pilot standings** ranks the eight computer accounts by completed wins and then draws. These are rate-limited, unverified host reports, including guest hosts. A lost host or failed upload can leave a round uncounted. Neither these reports nor their identities enter human rankings, presence, prizes or payout processing.

Run **Battle Cities → Validate Compete pilots** for offline checks. For a multiplayer release test, use two matching Fusion clients in the same region. Join the second during the countdown, verify both clients enter the same four-seat match and confirm exactly two pilots appear in the result. Repeat with backfill disabled and with four people. Test host migration and reconnect separately.

## Play

1. The build opens the **Login** scene first. Select **Continue as Guest** to receive a new random guest ID for this login session. The ID is passed to Photon as the local user ID; it is not verified authentication.
2. Select **Solo** for the campaign or **Compete** for a 2v2 team battle. An explicit launch mode can override the default.
3. Choose a tank and loadout. Fusion joins a public room or creates one. Matchmaking stays in the menu and can be cancelled while searching.
4. Compete enters the arena when all four seats are occupied. The host waits for the connected clients to send their first input before starting.
5. **ONLINE** remains available for private rooms: the host selects a map and region, creates a room, shares its code, and manually starts the match once friends join.
6. After a result, the host can choose **REMATCH LOBBY** and start again. **LEAVE ROOM** returns to the offline game and room menu.

Keyboard controls remain WASD to drive, arrow keys to aim, Space to fire/charge, Q to change secondary weapon, and E or right mouse to deploy it. Opening the room menu suppresses local gameplay input; the online match continues for everyone else.

| Mode | Rules |
| --- | --- |
| Co-op | Defend the base and clear existing enemy waves. No friendly fire. Each player has three lives and independent respawns. |
| PvP | No enemy waves or base-loss condition. Each player has three lives; the last survivor wins. |

All 35 playable maps (01–35) have four clear, non-overlapping starting positions. Rooms close to new joins when play starts and reopen in the rematch lobby. Disconnected clients are removed; a departing host ends the room.

## Implementation

- `BattleSession`: Photon connection, room-code validation, region, scene preparation and cleanup.
- `BattleLobbyUI`: uGUI create/join, mode/map/region selection, roster, start, results, rematch and leave.
- `BattleNetworkMatch` / `BattleNetworkTypes`: input exchange and replicated participants, tanks, shots, secondary weapons, terrain, pickups and combat events.
- `BattleSimulation.Multiplayer`: player ownership, independent lives, co-op/PvP targeting, safe spawns and victory rules.
- `BattleSimulation.Replica` / `BattleGame.Multiplayer`: client presentation and the bridge to existing gameplay.
- `PhotonMultiplayerSetup`: app/configuration and registered network prefab. **Battle Cities > Multiplayer > Configure Fusion** can recreate missing generated assets.
- `Resources/RuntimeShaders`: material references retain runtime-created shaders in standalone builds.

The host owns combat and movement results. Clients submit commands rather than health, position, score or inventory. The host remains a trusted player process; this is suitable for casual matches, not a trusted ranked economy. Online pickups are session-only, and persistent reward claims and paid inventory consumption are disabled online.

## Verified on 25 September 2026

- Windows development player build: **Succeeded, 0 errors**.
- Multiplayer rule checks: independent movement, co-op friendly fire, PvP damage, per-player lives and respawn, match results, player departure, and spawn/capacity validation on all 35 playable maps.
- Existing shooting/health and mine, drone, land-drone and turret regression checks passed.
- Two standalone Photon peers in **each mode**, starting from MainMenu: room creation/join, host start, remote movement and firing, replicated tanks, terrain destruction, events and advancing simulation all passed.
- Final co-op host observed 291 simulation units of remote travel and 6 shots; PvP host observed 294 units and 6 shots. Both clients received the expected world state beyond tick 420.
- Final smoke logs contain no runtime errors or exceptions. Test clients disconnected and exited. Machine-readable reports are in `Docs/MultiplayerValidation.json`.
- Login-first development builds passed the full **Continue as Guest → Main Menu START → Photon room** flow with both `--mode coop` and `--mode pvp`. Each run received a different random guest ID, and Photon used that ID for the connection. See `Docs/LoginLaunchValidation.json`.
- Quick Match uses Fusion `AutoHostOrClient` and `FillRoom` with a mode property. A visible open room is filled first; if none matches, Fusion creates a new host room. Only matches in the configured Photon region are considered. Co-op and PvP have separate queues.
- Four simultaneous standalone clients verified this flow: two co-op peers joined the same room, two PvP peers joined another room, and both matches started without codes, room creation clicks or a host Start click. See `Docs/QuickMatchValidation.json`.

The transport smoke uses a controlled arena with cleared terrain and frozen enemies to isolate networking. Simulation regression checks cover game rules separately. These tests used separate processes on the same Windows machine through the Photon Asia region; they are not a cross-device latency benchmark or a full four-player endurance test.

## Re-run checks

- Editor menu: **Battle Cities > Multiplayer > Validate Rules**.
- Editor helper: `PhotonMultiplayerSetup.BuildWindowsSmoke()` writes a development build to `Builds/Multiplayer/BattleCities.exe`. It accepts an optional output path.
- Start two copies with `--bc-smoke host <report-directory> coop` and `--bc-smoke client <same-report-directory> coop`; use `pvp` for PvP. Use `-batchmode -nographics -logFile <log-path>` for unattended testing. This harness only exists in Editor/development builds. Each peer writes its JSON report and exits after the test.
- Include BattleCity, MainMenu and Login in normal player build scenes. Keep the project's normal entry scene when producing a release build.

## Remaining milestones

- Full client movement prediction and reconciliation. Current clients display authoritative state with visual smoothing, so input responsiveness depends on round-trip latency.
- Cross-device PC/Android/PSG1 tests, controller/touch acceptance, loss/jitter tests and four-player endurance testing. Native Android code paths are present but no Android build/device validation was performed here.
- Host migration and reconnect/resume. A lost host currently ends the room.
- WebGL needs a separate topology/build decision; this Host Mode implementation explicitly disables browser connections.
- Ranked play and persistent rewards require a trusted backend or dedicated server.

Compiler warnings remain for APIs deprecated in Unity 6.6/Fusion compatibility callbacks and existing project tooling; there are no build errors.
