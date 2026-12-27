# Private racing | Networking decision

The approved [plan](MultiplayerImplementationPlan.md) calls for "2–4 players" and says "Remote cars are animated visual copies." Keep the GameObject and Rigidbody workflow. Use one player-hosted NGO session with a host-owned RaceRoom, local vehicle simulation and interpolated remote visuals. No shared contact or rollback. Host validates race events. Drivers must trust one another.

## Package evidence

- ProjectSettings/ProjectVersion.txt — `m_EditorVersion: 6000.7.1f1`
- Packages/manifest.json — `"com.unity.netcode.gameobjects": "3.3.1"` and `"com.unity.services.multiplayer": "2.6.0"`
- Packages/packages-lock.json — `"com.unity.transport": {` followed by `"version": "6.7.0"`
- Assets/NetcodeConfig.asset — `EnableClientServerBootstrap: 0`. Only NGO starts networking.
- Multiplayer Services Runtime, GameObjectsNetcodeNetworkHandler.cs — `var networkManager = NetworkManager.Singleton;`. NetworkManagerSession.cs — `started = NetworkManager.StartHost();`. The session owns startup.
- NGO Runtime/Messaging/RpcAttributes.cs — `public RpcInvokePermission InvokePermission;`. Guest requests use sender metadata. Relayed poses require server permission.

## Verification notes

The first install requests returned dry_run. Explicit apply installed the packages. Initial audit reported NO_NETWORKMANAGER on the menu before creating the networking assets. First prefab generation request timed out during package import.

## Runtime probe

Unity Pipeline script eval in MainMenu Play Mode registered Resources/RaceRoom with AddNetworkPrefab, ran StartHost, instantiated the prefab, called Spawn(false) and read Round.Value after setting it to 1. The first two prefab creation requests timed out and another crossed a domain reload. The successful request returned RaceRoom. The pre-play audit scanned one prefab with zero errors and one missing-manager warning because the manager is created at runtime.

```
started: true
IsSpawned: true
round: 1
```

The installed Multiplayer Play Mode 3.0.0 initially exposed no start_scenario in Pipeline. This first local probe covers hosting only.

## Playing with friends

1. Start MainMenu on each machine using the same game version. Open Enter → Multiplayer.
2. One person selects Host Race and shares the code privately. The other players enter that code and select Join Race. Each device signs in automatically.
3. Everyone selects Ready, including the host. The host selects Start. Wait for the grid countdown to finish.
4. Press Escape for the leave menu. Driving continues while the overlay is open. The first finish starts a 60-second window for the remaining cars. A driver who times out or leaves before finishing is marked DNF.
5. The host can start a rematch from results. Returning to the room clears readiness. Ending the room sends everyone back to the menu.

## Implementation

- OnlineSessionController.Open creates a persistent NGO manager only when entering multiplayer. NetworkConfig.TickRate is 30. Connect creates a private room with MaxPlayers set to 4, using anonymous authentication and Relay. The previously linked Unity project is reused. Credentials and invite codes are not stored in this record.
- RaceRoom owns the NetworkList of DriverRow entries, Round, phase, start and deadline. ReadyRpc and GateRpc use sender ID. Advance waits for scene completion and individual LoadedRpc acknowledgements. FixedUpdate in R33Race releases local input. The host checks gate order, time, proximity and direction through ValidOnlineGate. A missed or rejected checkpoint must be crossed again.
- RaceRoom.Update schedules samples every 0.05 seconds at most, independently of local physics. RemoteCarView copies current car geometry, interpolates over a 100 ms buffer and hides cars within the overlap threshold. SendPoseRpc and RelayPoseRpc carry a generation on each sample so packet loss cannot erase a teleport marker. Tiny resets are smoothed. Cars use slot paint and driver numbers. Garage customizations and remote engine audio are not transmitted.
- Garage, developer skip and individual restart are disabled during a race to protect the shared clock and checkpoint order. AI opponents remain exclusive to Vs AI. Online results bypass solo best times. The local car uses the existing driving, boost, camera, effects and audio paths. Full manual controller, graphics, sound and garage parity remain unverified. Leaving ends a guest's run. There is no host migration, late entry or reconnect during a race.
- Scene management uses NGO for the race and return home. Grove scenery continues to stream locally. The room prefab is registered at runtime, so audit in Edit Mode reports NO_NETWORKMANAGER. The runtime probe also warned NO_NETWORK_PREFABS because it checked serialized lists instead of AddNetworkPrefab. The spawned object was present on both peers.

## Two-process evidence

Unity Pipeline initially lacked scenario commands during compilation. Once the refreshed assemblies loaded, the RidgeDuo scenario started a main Editor and one virtual player. A fresh anonymous profile per Editor process prevented identity collisions. Test cars were driven programmatically along the route through actual checkpoint triggers. No test driver is part of the game.

- First run, before final UI and grid polish — both peers joined via a private code. The guest had 50 ms simulated delay, 20 ms jitter and 2% packet loss. Both observed 7 gates per driver and guest first, 02:27.081 / 02:36.862. An attempted early finish was ignored. Rematch reset gates and readiness and loaded a second grid. Host exit returned both to MainMenu. A malformed invite code returned to the entry panel. Solo had one car with opponents false. Vs AI had two cars with opponents true.
- The clone logged a startup error in TutorialInfo ReadmeEditor when it tried File/New Scene. The dialog now skips virtual clones. The old clone console entry was cleared before the second run. No cloud project was created. Multiplayer service authentication and private room creation succeeded despite an earlier Editor cloud lookup timeout.
- Second run — script recompile_status returned completed, failed false, errors []. Two processes again connected to a new private room. The network profiler showed a single spawned room and approximately 1.85 KB/s sent and 3.40 KB/s received on the guest over 45 frames, with a 170 ms round trip. These short samples describe NGO traffic only. Each client found 18 remote mesh renderers and 0 remote colliders.
- Remaining coverage includes a four-device stress test, standalone builds on distinct networks, precise start skew and long-run bandwidth. The two-Editor test used the real online service on a single computer.

## Recovery test and final state

- In the second race both peers reached six checkpoints before Relay reported "player timed out due to inactivity" on both machines. Both managers shut down. A test query expecting a race car then returned a null reference because the game had already returned to MainMenu. No specific cause of the connection stall was established.
- Without restarting either process, the same players created a fresh private room, joined, readied and drove into the race scene. Both read two drivers, a running clock, 18 remote renderers and zero remote colliders. No additional console errors appeared during recovery. When the guest left, the host read ON TRACK / DNF. Both left the room before stopping the scenario.
- A downward physics ray at all four proposed lane centers (-2.925, -0.975, 0.975, 2.925 m) hit Road. This checks grid placement only.
- The network simulator is off. Play Mode is stopped and the default scenario is restored. For repeat testing, select Assets/Settings/PlayMode/RidgeDuo.asset as the active scenario with MainMenu open. Use the host and join controls above in the two running Editors.
