# Midnight Ridge | Implementation and verification

Work in this pass targets Unity 6000.7.1f1, the active R33Ridge race and its existing car. See [the full checklist](DrivingPolishPlan.md). The numbers below follow checklist order, starting with the speed correction. “Implemented” describes code present in the working tree. A check mark requires evidence for the whole item, including its driving checks.

## Remaining polish additions

- **Sound** — Three angular samples on alternating sides estimate return strength and travel time. Each engine layer has its own stereo delay line with filtered returns. Other effects bypass these filters. This models early reflections, without a full acoustic simulation.
- **Snow** — Loaded wheels encounter drag and soft contact feedback in loose banks. The surface history controls how much resistance remains on a second pass. The visible bank still uses shader deformation, and rigid barriers keep their own impacts.
- **Forest** — Pine stands now mix with generated fir and spruce crowns. The new meshes share the needle material, snow pass and existing distant silhouettes.
- **Route** — Selected ForestRoute samples carry timber stacks, stone cairns and summit poles. Placement depends on a suitable ground hit beyond the rail.
- **Grounding** — Depth-projected contact shading follows the player’s grounded wheels and chassis, tree bases, posts, larger loose stones and landmark props. It fades with distance and softens at altitude.

These changes have no new build, playtest or performance evidence. Earlier results apply to earlier revisions.

## Latest implementation pass

The earlier evidence below predates these changes. The numbered ranges follow the plan. Checkboxes still represent acceptance by a driver.

| Items | Changes |
|---|---|
| 1–6 | Cached wheel contact data and per-event counts support tracing. Reset clears transient grip, boost, landing and particle state. |
| 7–15 | Brief slip spikes are filtered on entry. Recovery builds progressively and the grip return cue waits for both rear tires. A clean exit requires charge earned during the slide. |
| 16–22 | Landing feedback uses approach speed along the contact normal and wheel compression. Body movement carries attached lights and exhaust with it. |
| 23–29 | Boost ignition follows delivered thrust. Release decays through a short tail. Gear changes unload torque before power returns. |
| 30–36 | Wet contact uses the existing wet recording. Ice, loose stones and close passes have separate sound cues. Weather volume yields to driving events. |
| 37–44 | Contact debris follows impact feedback. Controller changes reset motor output and pulse state. |
| 45–52 | Procedural shoulder meshes add rail ends, fasteners, reflectors, drainage, plants, stones and leaves. Nearby sections build incrementally. Distant vegetation casts fewer shadows. Reflections update at staggered intervals. Dry and snow tracks reuse separate mesh pools and upload geometry once per rendered frame. |
| 53–59 | Fixed-width timer digits, a shift cue tied to automatic upshift RPM, newly earned boost highlights, bend emphasis and ordered split handling improve readability. Wrong-way alerts take priority. Pause and results fade in, and gamepad back navigation follows menu state. |
| 60–65 | Driver review, hardware checks, multiplayer sessions, captures and performance measurements remain open. No new benchmark results are claimed. |

## How to use the changes

- In a solo or AI race press Escape or gamepad Start. Cycle camera motion, dynamic FOV, peripheral blur, vibration and HUD size with the pause menu. Options persist locally. An online race continues to use saved settings and cannot be paused.
- Use C to change view and M to hide the route. Shift or the south button requests drift. Space or the west button toggles boost. The white bar under the tachometer expands during boost and refill. A signed gate comparison needs a valid new personal best with matching checkpoint order.
- The R33Drive inspector exposes the assist and presentation switches. In the Editor or a development build enable Trace Enabled, drive a section, then use the component context menu **Export last 30 seconds of driving**. The rolling buffer holds 1,500 physics ticks. Export writes RidgeTrace.csv under Application.persistentDataPath, replacing the previous trace. The sequence column counts feedback events. Reset identifies teleports. The four load channels distinguish an unloaded wheel from a contacted tire. The trace is off by default.
- [DrivingRegression.cs](DrivingRegression.cs) is a Unity Pipeline eval script outside Assets. It takes over the car, resets the race and exports a trace. Only run it in a disposable solo Play Mode session. Use a timeout over 45 seconds. The development-only benchmark starts on the explicit `-ridgeBenchmark` player argument, loads the solo race, writes RidgeBenchmark.csv beside the executable and exits. It has no effect on a normal game launch.

## Checklist coverage

| Items | Implementation | Verification still needed |
|---|---|---|
| 1–6 | R33Drive.cs, R33Drive.Feedback.cs and R33Race.cs use physical planar speed, per-wheel samples, input and lifecycle state, immediate one-shot dispatch and a trace ring. | The baseline is sampled frames on the active route. The separate White scene is outside the build list. No complete paired video or pre-change player profile was collected. |
| 7–15 | Keyboard reversal, progressive rear brake, slip hysteresis, filtered saturation, rear-wheel slowdown, sustained yaw, surface-aware recovery and bite, dry marks, powder and spray. Refill still requires active drift or airtime. | Stick dead zones, long countersteer holds and AI pace need comparison by drivers. The scripted exits are short input pulses. |
| 16–22 | R33Drive.Motion.cs and R33Race.cs add bounded local heave, pitch and roll, torque unloading, spring recovery, road motion, camera obstruction release and bend preview. | Check model and lamp alignment at full compression and all cameras on different refresh rates. |
| 23–29 | Speed-based FOV and masked verge blur, measured acceleration, actual boost delivery, transient flare, jet and camera release. | Judge near-empty activations, braking marker readability and comfort in motion. |
| 30–36 | R33Drive.Sound.cs layers coast, transmission, surface blend, compression knocks, near-wall rush and geometry-driven engine reflections. Existing weather loops are retained. Short mechanical sounds are generated at runtime. | Headphone, mono, laptop and high-load listening tests and peak measurements remain. |
| 37–44 | R33Drive.Pad.cs, R33Drive.cs and R33Effects.cs use collision direction, normal speed, relative scraping, impulse and material. Two-motor output blends impact, shift, grip, ABS, boost, limiter and road envelopes. | No physical controller was connected. Verify motor feel and disconnect behavior. Plowed shoulders use wheel forces and surface history. Steel stays metallic. |
| 45–52 | RidgeDetails.cs and RouteDetail.shader reuse the road, paint and guard meshes. Procedural wear, grit, seams, drainage marks, studs, reflections and contact shading combine with tree variation, snow tracks and local car finishes. | The follow-up adds procedural end caps, shoulder debris and understory. Placement, species transitions and contact shading await driver review. The effect applies to the existing route, with no collider changes. |
| 53–59 | R33Race.cs, RaceFinishManager.cs, RacePauseMenu.cs and the main menu scripts provide the grouped dashboard, gate comparisons, map markers, transient changes, saved controls and panel focus. | Confirm new-record persistence across launches, full display matrix, long labels, private race and menu navigation with hardware. |
| 60–65 | Regression script, camera captures, trace exports and standalone benchmark. | Three independent drivers, multi-client online play and physical controller sign-off remain open. |

## Evidence

Evidence directory — [comparison viewer](https://github.com/dopsiesenpai/VERSENY/blob/308979f121e5b6f1e9479d11bc1b8eb29dcfcb87/AgentBackup/Polish-20261227-183109/Compare.html) • [original frame data](https://github.com/dopsiesenpai/VERSENY/blob/308979f121e5b6f1e9479d11bc1b8eb29dcfcb87/AgentBackup/Polish-20261227-183109/before.csv) • [revised frame data](https://github.com/dopsiesenpai/VERSENY/blob/308979f121e5b6f1e9479d11bc1b8eb29dcfcb87/AgentBackup/Polish-20261227-183109/verified.csv) • [first handling trace](https://github.com/dopsiesenpai/VERSENY/blob/308979f121e5b6f1e9479d11bc1b8eb29dcfcb87/AgentBackup/Polish-20261227-183109/FirstTrace.csv).

- Unity Editor 6000.7.1f1, 1920 × 1080 Game view. Seven velocity cases returned 0, 36, 100.8, 180, 36 reverse, 36 lateral and approximately zero for pure vertical movement. Live gear direction distinguished reverse.
- At 26 m/s entry the short manual physics replay reached full drift on both the initial road and sample 801. Largest release step was 0.06897 dry and 0.05365 snow at 50 Hz. Both finished at zero. These values describe the assist blend. They do not measure how natural steering feels.
- Four initial speeds per surface, 30 frames per speed. Editor medians were 7.79 ms before and 7.47 ms after. Nearest-rank 95th percentiles were 12.45 and 14.42 ms. Capturing screenshots caused large hitches in both sets. These short runs cannot establish a performance improvement. The 150 km/h stills are [dry](https://github.com/dopsiesenpai/VERSENY/blob/308979f121e5b6f1e9479d11bc1b8eb29dcfcb87/AgentBackup/Polish-20261227-183109/verified-0-150.png) and [snow](https://github.com/dopsiesenpai/VERSENY/blob/308979f121e5b6f1e9479d11bc1b8eb29dcfcb87/AgentBackup/Polish-20261227-183109/verified-801-150.png).
- Fixed a shader keyword error and removed a dependency on missing collision-mesh UVs. Unity shader diagnostics for RouteDetail, SnowCover and VergeMotion were clean after correction. Earlier screenshots named after-* in the backup are rejected diagnostics. Use verified-* for comparison.
- A later concurrent edit changed snow shoulder contacts in R33Drive, RidgeSnow and SnowCover. The original Windows player build was stopped during shader compilation because it predated the new driving code. The later isolated Editor test included the updated vehicle code. The workspace C# build including those edits had 0 errors and 23 warnings. The script-eval test in the shared Editor was interrupted by a domain reload, so only completed test runs are used as evidence.


## Follow-up · physical impacts and audible grip

The existing sustained scrape drag still applies. Hard static wall hits now also remove a capped fraction of horizontal speed along the barrier after normal collision resolution. The fraction starts above 3.5 m/s of normal closing speed, reaches its maximum at 16 m/s and cannot exceed 18% by default. Engine drive recovers over at most 0.32 seconds. The penalty leaves vertical velocity, steering and brakes alone. Moving-car collisions keep Unity's rigidbody response. No permanent damage or repair system was added.

Front and rear warnings use separate, phase-offset sources from the existing Drift Asphalt clip, different pitches and load-based stereo balance. Combined braking and cornering reduce the lateral grip budget. Brake limiting triggers a pulsed mechanical cue. Breakaway, grip recovery, metal scraping, soft contact and hard strikes have distinct transients. Sound values were checked in Unity. The final mix still needs a listening test on real devices.

[Contact measurements](https://github.com/dopsiesenpai/VERSENY/blob/308979f121e5b6f1e9479d11bc1b8eb29dcfcb87/AgentBackup/Polish-20261227-183109/contact-results.txt) · [Driving regression](https://github.com/dopsiesenpai/VERSENY/blob/308979f121e5b6f1e9479d11bc1b8eb29dcfcb87/AgentBackup/Polish-20261227-183109/regression.txt) · [Contact test script](ContactRegression.cs)

- Tested the R33Ridge starting straight in an isolated Unity Editor copy. The five R33Drive source files matched the shared project by file hash. Entry velocity was 24 m/s along the road and either 2.6 or 14 m/s laterally. Both light contacts produced 22 scrape ticks and zero added penalty. Both hard contacts registered one strike, opposite horizontal directions and 4.024 m/s of extra tangential speed loss. Engine suppression recovered independently of steering.
- Both tire source volumes were zero on the straight. Forced slip gave 0.206 front and 0.383 rear with pitch multipliers of 1.33 and 0.95. These are source settings, not loudness measurements.
- All 18 regression groups passed, including ten releases on each surface, seven speed cases, boost drain and cancellation, empty tank, reset, pause, resume, gate ordering, duplicate rejection and restart. The isolated Editor logged a Unity Search indexing exception. The full Windows performance test, controller hardware, private networking and blind review remain open.
