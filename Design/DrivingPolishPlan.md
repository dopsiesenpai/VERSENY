# Midnight Ridge | Driving feel and polish implementation plan

**Scope** One car, one familiar sequence of corners, every existing surface. Make the driver feel the grip change, judge speed without the HUD, and understand the result of each input. Keep the current race rules, routes and vehicle roster. Implementation work spans every phase. See the [implementation report](DrivingPolishReport.md) for what changed and the remaining checks. An open box means at least one acceptance check is still outstanding.

See the [latest implementation pass](DrivingPolishReport.md#latest-implementation-pass) for changes by checklist range. Acceptance checks remain open until driver review.

## Delivery order

| Pass | Depends on | Deliverable | Focused solo work estimate |
|---|---|---|---|
| 0 | Current project | Truthful speed, comparison runs and instrumentation | 1–2 days |
| 1 | 0 | Playable corner with progressive recovery and tire cues | 3–5 days |
| 2 | 1 | Chassis weight and chase camera | 3–5 days |
| 3 | 2 | Speed, airflow and boost sequence | 2–4 days |
| 4 | 1–3 | Driving mix and environmental audio | 3–6 days |
| 5 | 2, 4 | Impacts and controller feedback | 3–5 days |
| 6 | 3 | Road, weather, car lighting and reflections | 5–9 days |
| 7 | 1, 3 | HUD, timing, menus and transitions | 3–5 days |
| 8 | All | Regression, performance and blind comparison | 2–4 days |

Allow **25–45 working days** for one developer with usable assets. New recordings, asset production and device availability can extend that range. Treat numerical settings below as starting points for comparison. Keep a separate change set per pass so a poor result can be backed out independently.

## 0 · Establish a repeatable comparison

- [x] Remove the 260/180 factor from R33Drive. R33Race rounds physical planar km/h once for the digits and zero-speed RPM rule. Phase 0 preserved the original vibration curve, which Phase 2 then replaced with suspension-driven movement. Leave acceleration, gearing, boost force, AI pace and race times alone.
- [ ] Verify in Play Mode at rest, in reverse, on a slope, sideways and under boost. Compare HUD to 3.6 × magnitude of local forward and lateral velocity. At 10, 28 and 50 m/s expect 036, 101 and 180. Vertical bounce alone must not advance the digits. Verify the reverse gear indicator independently.
- [ ] Record a baseline from R33Ridge and R33Ridge White. Use the same car setup, route positions, time of day and camera for every A/B pair. Capture a straight at 60/100/150/200 km/h, braking into a hairpin, a drifting exit, rough pavement, a crest, a scrape and a heavy impact. Include rain, snow and dry asphalt. Save HUD-on and HUD-off clips with sound.
- [x] In R33Drive.FixedUpdate gather per-wheel contact, load, suspension travel and velocity, lateral velocity, surface blend and available grip. Record body slip, yaw rate, acceleration in local axes, inputs, speed and gear. Reuse existing wheel hit data. Keep a small fixed-size development log and export only on request.
- [ ] Separate continuous values from one-shot events. Emit gear change, touchdown, breakaway, grip regained, impact and boost start/end once per transition. Use a sequence number so multiple physics steps in one rendered frame cannot double-play or lose cues. Reset history on grid hold, respawn, replay jumps and restart. Only local driving should move the player camera or gamepad.
- [ ] Add independent debug toggles for grip assist, body motion, camera motion, speed effects, audio layers and rumble. Record frame times, allocations and voice count on the same PC and quality preset before changes. Keep tuning fields grouped with their existing owners.

**Exit test** Reproduce the same corner twice and match entry speed within 3 km/h. Save the baseline and the input trace before tuning.

## 1 · Make a corner feel controllable

Primary files — R33Drive.cs, R33Race.cs, R33SkidMark.cs, RainWheelSpray.cs, SnowWheelSpray.cs.

- [ ] **Steering.** Measure time to full lock, recenter and reverse lock on keyboard and stick. Start from the current 3.8 units/s attack and 6 units/s return. Give keyboard reversals an explicit crossover rate. Check the existing input dead zone before adding another. Preserve small analog corrections near center and the speed-sensitive grip limit. Test a low-speed slalom and a fast lane change.
- [ ] **Initiation.** Separate the drift request from the physical slide. Keep the current speed, upright and wheel-contact checks. Ramp rear braking and grip loss over roughly 0.15–0.20 s. A stationary press or straight-line tap must not fake a slide.
- [ ] **Breakaway.** Enter sustained slip using measured rear lateral motion and body angle. Try 7° entry and 3° exit with a short dwell to prevent chatter. Ramp yaw assist as rear grip falls. Check that entering a slide produces one cue and no instantaneous rotation.
- [ ] **Sustain.** Blend steering limits, rear grip, rear wheel rotation and yaw assistance continuously. Replace the instant rear wheel visual lock with deceleration matching the brake request. Let countersteer and throttle change the angle. Test steady, tightening and opening corners.
- [ ] **Recovery.** Replace the immediate zero in R33Drive with a 0.25–0.45 s starting blend. Extend it on low grip or large residual slip. Fade rear braking out and lateral correction back in alongside the steering limits. Blend from the current value when drift is pressed again. Keep the camera tracking actual slip throughout.
- [ ] **Hook-up.** Detect stable contact, falling rear slip and alignment with travel. Restore normal grip smoothly. Trigger one short tire bite, a chassis settle and a small tactile pulse. Do not award free acceleration or repeat the cue during steering oscillation.
- [ ] **Tire warning.** Remove the handbrake requirement from the tire audio gain. Estimate front and rear saturation separately from lateral demand and load before force clamping. Fade scrub in before the peak, increase squeal into a slide and decay with real slip after release. Distinguish front push from rear breakaway. Suppress at parking speed and in the air.
- [ ] **Contact visuals.** Match dry smoke and rubber marks to actual slip, wheel load and surface. Preserve existing snow tracks and spray. Blend wet spray and powder at surface boundaries. Stop trails at lift-off, teleport and respawn. Check the current dry emission gate and snow-only mark path.
- [ ] **Rules.** Keep boost earning separate from cosmetic recovery. Log current rewards for the same drift and airtime. Check that the new recovery cannot farm boost. Re-run R33Pack rivals because they share the solver.

**Exit test** Release at shallow, medium and large angles on dry, wet and snow, then reapply during recovery. The trace should show continuous rear grip and steering authority. With eyes on the exit, the driver should hear the limit without pressing drift and recognize the moment traction returns.

## 2 · Give the car weight and keep the road readable

Primary files — R33Drive.LateUpdate, R33Race.LateUpdate, R33Lamps.cs and R33Sidewalls.cs.

- [ ] **Body motion.** Measure existing rigidbody pitch and roll before adding visual offsets. Use filtered longitudinal and lateral acceleration plus wheel travel. Apply only the missing motion to the visual body relative to its saved rest pose. Keep physics, hubs, contact points and colliders independent. Check lamps, wing, steering wheel and wheel arches in every view.
- [ ] **Braking and launch.** Start with up to 1.5° extra nose dive under hard braking and 1° squat under acceleration. Show rear unloading on braking. Ease into compression faster than release. Follow the same input with a small forward camera movement under braking and rearward movement on launch.
- [ ] **Cornering.** Load the outside suspension progressively. Start with 1–2° extra roll at peak cornering and reduce it if the physics body already leans. Reverse smoothly in an S bend. Keep the horizon stable enough to follow the exit.
- [ ] **Gear changes.** Use the existing 0.14 s torque cut to time a short unloading movement, shift sound and small return as torque comes back. Separate upshift and downshift intensity. No movement while stationary or on a reset.
- [ ] **Rough road.** Replace the fixed-frequency visual vibration gradually with filtered left/right suspension velocities. Separate small road texture from isolated bumps. Smooth asphalt should feel calmer at the same speed. Stop ground noise and motion when wheels leave the road.
- [ ] **Landing.** Scale compression by pre-contact vertical speed and wheel load. Allow one damped rebound, then settle. Account for one-sided landings. Suppress duplicate hits as the remaining wheels touch. Do not treat a respawn as a landing.
- [ ] **Camera.** Blend heading and velocity with measured slide. Look slightly into the route tangent ahead, cap the offset and ease it out on straights. Smooth the existing obstruction sphere cast on return while pulling inward immediately when blocked. Clear accumulated offsets on reset, reverse, view changes and cinematics. Reduce motion in hood view.

**Exit test** Watch a muted HUD-free pass. Identify braking, launch, gear change, direction change and landing by movement alone. Check for floating wheels, body clipping, camera snaps and oscillation at 30, 60 and 120 fps.

## 3 · Sell speed and give boost a distinct rhythm

Primary files — RidgeAirflow.cs, RidgeVerge.cs, PineMoon.cs, R33Race.cs, R33Effects.cs and R33Drive.UpdateBoost.

- [ ] **FOV and distance.** Compare the scene's 57–70° range with a curve that opens earlier through 80–160 km/h. Keep a separate short acceleration pull and a bounded boost addition. Use smoothed physics acceleration so repeated render frames do not create false kicks. Preserve the dynamic FOV toggle.
- [ ] **Peripheral motion.** Tune the existing VergeMotion pass first. Mask by screen radius, depth and speed. Keep the car, HUD, upcoming apex and skyline sharp. Check for trails on tree silhouettes, guardrails, spray and headlights. Test night and snow separately. Provide an off setting.
- [ ] **Ground flow.** Use world-scale aggregate, seams, faded lane paint and intermittent edge reflectors as speed references. Check texture filtering at grazing angles. Avoid scrolling road textures or shimmer. Add near posts in safe clusters and vary their spacing away from corner guidance markers.
- [ ] **Air pressure.** Match wind, close passes, road noise and fine camera vibration to real speed and contact. Compare identical speeds on smooth and uneven roads. Keep a clear rise from 100 to 150 even when boost is inactive.
- [ ] **Boost ignition.** On the actual off-to-on transition, synchronize an ignition transient, quick exhaust flare, meter response, controller pulse and short camera pull. Start with an 80–120 ms attack. Test activation with a nearly empty tank.
- [ ] **Sustain.** Retain existing exhaust plumes, wind and FOV. Vary plume length and light with delivered thrust. Keep the exit visible. Separate the charge-draining state from real propulsion while braking, reversing or airborne. Avoid signaling acceleration when there is none.
- [ ] **Discharge.** On cancellation or depletion play one tail, fade plume and wind, ease camera back over 0.25–0.4 s and settle the meter. Test rapid toggles, empty tank, simultaneous gear change and race finish. Preserve the existing toggle controls and charge rates.

**Exit test** Randomize HUD-free 60/100/150/200 clips. Ask drivers to order them and identify boost onset and cutoff. Repeat with reduced motion. Any effect that obscures braking markers loses priority.

## 4 · Make the sound explain the driving

Primary files — R33Drive.MixDrivingAudio, Ridge Race Mix.mixer, RidgeRain.cs and RidgeSnow.cs. Inventory Audio and existing weather clips before sourcing missing layers.

- [ ] **Powertrain.** Crossfade idle, pull and high RPM with matched pitch at crossover points. Use delivered torque for load and a separate coast/engine-braking layer. Compare full throttle and lift at the same RPM. Keep existing lift pops selective. Check loop seams during a slow sweep.
- [ ] **Transmission.** Add restrained drivetrain whine following shaft speed and gear. Shape the cut, mechanical click and return around the actual gear event. Use a lower downshift accent. Verify the shift reads through wind without overpowering tire warnings.
- [ ] **Surfaces.** Blend per-wheel contact beds using load. Dry asphalt gets rolling texture and scrub, wet asphalt gets hiss and puddle splashes, snow gets crunch and powder, ice gets a thin sliding sound, gravel gets scattered impacts. Separate ambient weather from contact so parked rain remains audible. Check mixed left/right surfaces and transitions through slush.
- [ ] **Suspension.** Drive small knocks from rapid travel and a deeper bottom-out from high compression. Vary pitch and clip, rate-limit adjacent wheels, reserve the heavy thump for hard landings. Keep normal joints quieter than a gear change.
- [ ] **Near passes.** Use nearest roadside geometry and relative speed to trigger short left/right whooshes at closest approach. Group continuous rails into a sustained filtered rush. Rate-limit posts. No retriggers when stopped beside a barrier.
- [ ] **Reflections.** Stagger short side probes to mix early reflections near rock walls and enclosed sections. Fade sends in the open valley. Verify the effect switches sides on the return journey and never smears the tire warning.
- [ ] **Mix.** Route layers to existing engine, wind, impact and weather groups where applicable. Pool one-shots, vary repeated samples, prioritize tire and collision information, and briefly duck competing beds on major events. Check simultaneous high RPM, thunder, boost and impact for clipping. Compare headphones, laptop speakers and mono.

**Exit test** With video hidden, identify acceleration versus coast, shift, front scrub, rear slide, surface transition, hook-up, wall proximity and landing. Log unclear pairs and adjust one layer at a time.

## 5 · Make contact directional and tactile

Primary files — R33Drive.OnCollisionEnter/Stay, R33Effects.Scrape, R33Race and RacePauseMenu. Share contact data across sound, camera, particles and rumble.

- [ ] **Classify.** Use normal closing speed, tangential speed, contact side in car space, material and impulse. Start with the existing 2.8–17 m/s impact range. Group contacts from the same object. Keep continuous scrape intensity independent of the initial hit. Confirm which snowbanks actually have colliders.
- [ ] **Light rail brush.** Place a short metallic attack and sparse sparks at contact. Sustain scratch, mild vibration and friction while sliding. Fade promptly at separation. No repeated crash attack across rail segments.
- [ ] **Heavy side impact.** Apply a directionally signed camera impulse with damped return, visual body roll, localized debris and a heavier sound. Use existing physical contact response before considering extra force. Verify mirrored impacts look and feel different.
- [ ] **Head-on hit.** Add restrained forward camera compression, low thump and momentary reduction of wind and engine volume. Restore the mix quickly. Preserve steering, clock and online simulation. Avoid global time changes and full-screen flashes.
- [ ] **Snowbank.** Replace metallic sparks with displaced powder, muffled thud and soft drag where snow is present. Distinguish snow-covered steel from deep powder. Check the material beneath the snow.
- [ ] **Hard landing.** Synchronize the pass 2 compression peak with a bottom-out sound, vertical camera impulse and low pulse. Keep small hops quiet. Replace dominant random shake with signed impulses and cap combined motion.
- [ ] **Gamepad mixer.** Use one local owner and combine continuous levels with short envelopes. Start with low-frequency weight for impacts and high-frequency texture for slip. Typical two-motor pads differ in frequency and do not guarantee spatial left/right output. Use spatial audio and camera direction for side cues. Use directional actuators only where supported.

| Cue | Starting envelope | Verification |
|---|---|---|
| Tire slip | Rise with saturation, decay with real slip | Ordinary corner warns before drift |
| Redline | Short, restrained pulses near limiter | Stops after upshift |
| Shift | 40–70 ms tap on torque return | One tap per change |
| Road texture | Low continuous level scaled by suspension motion | Silent airborne |
| Left/right hit | Different attack textures plus signed camera motion | Both sides recognizable |
| ABS | Pulse only when measured brake limiting is active | No pulse on gentle braking |
| Boost | Firm ignition tap fading to light sustain | Ends on cancel or empty |
| Landing | 80–180 ms low pulse scaled by touchdown | Small hops stay subtle |
| Grip recovery | One short tap when rear tires settle | No repeat at threshold |

- [ ] Add master intensity and off settings. Stop motors on pause, focus loss, disconnect, device change, finish, scene exit and disable. Test reconnect and keyboard-only play. Verify AI and remote collisions never vibrate the local pad.

**Exit test** Repeat each impact at low and high speed on both sides. Check the first frame of contact, 0.2 s later and after recovery. No stuck vibration, duplicate bangs, persistent debris or lost steering.

## 6 · Finish the visible road corridor and vehicle

Primary files — RidgeVerge.cs, RidgeForest.cs, RidgeStreaming.cs, RidgeSurfaceState.cs, RidgeReflections.cs, R33Lamps.cs and the active car and road materials.

- [ ] **Pilot section.** Dress one 300–500 m approach, apex and exit before propagating rules. Concentrate on the first 10 m beside the road. Use repeatable placement seeds and exclude the driving line, sight lines, barriers and checkpoint triggers from decorative clutter.
- [ ] **Trees.** Vary silhouettes, crown density, age, height and rotation in small groups. Break repeated skylines with gaps and understory. Ground trunks on slopes. Check shadows, distant billboards and streaming transitions while boosting.
- [ ] **Guardrails.** Add joints, bolts, end caps, localized wear, dirt and consistent reflective studs. Vary weathering separately from safety marker spacing. Check headlight response, post grounding, rail joins and collision alignment.
- [ ] **Road.** Layer aggregate normals, patch repairs, sparse cracks, seams, faded paint and wheel-path roughness. Add shallow shoulder variation, drainage channels, gravel, leaves and grit. Blend asphalt into gravel and soil with irregular edges. Keep decorative relief out of physics until deliberately tested.
- [ ] **Snow and water.** Accumulate deeper powder along rails, banks and sheltered edges. Thin or dirty the tire paths. Blend packed snow, slush, ice and puddles using the same surface data as grip and spray. Verify tracks remain anchored and readable across streaming boundaries.
- [ ] **Grounding.** Check contact shadows beneath tires, chassis, trunks, posts and rocks. Tune bias and distance for floating objects or acne. Preserve shadow detail at dusk and avoid black halos on snow.
- [ ] **Car finish.** Compare paint, glass, carbon, rubber, rims and metal under open sky, lamps, tree cover and wet conditions. Separate roughness and specular response. Tune reflection update cadence, prevent self-reflection and check for abrupt probe changes. Keep brake lights readable through spray. Check wheel spin, steering, ride height and visual clipping during full compression.
- [ ] **Budget.** Instance repeated props, batch compatible materials, simplify distant shadows and stagger reflection updates. Check worst-case rain plus headlights plus rivals. Remove details that produce shimmer, visible popping or repeated frame spikes.

**Exit test** Compare matched stills and full-speed footage in both directions at noon-like bright exposure where available, dusk, night, rain and snow. Expand placement rules only after the pilot improves depth and speed without hiding the road.

## 7 · Turn the HUD into useful driving feedback

Primary files — R33Race.OnGUI, DrawMap, DrawBoost, DrawRivalGap, RaceFinishManager.PassGate, MainMenuController, RacePauseMenu and FinishCinematic.

- [ ] **Hierarchy.** Keep speed and gear dominant. Group RPM and boost near them. Move timing and checkpoint information into a separate aligned block. Use consistent tabular digits, upright secondary labels and restrained italics. Reserve red for urgency and active states. Replace large slabs with smaller contrast backings that remain legible over snow.
- [ ] **Tachometer.** Keep digits stable across gear widths. Animate each shift once with a short scale or luminance pulse. Give an approaching-shift cue based on the actual automatic shift threshold, then a separate limiter warning if reachable. Use shape and brightness alongside color. Check reverse and idle.
- [ ] **Boost.** Collapse the full idle meter into a compact indicator. Animate only newly earned charge, briefly expand during refill or use and show a clear empty state. Match the ignition and tail events from pass 3. Show one restrained reward cue on a clean exit with earned charge.
- [ ] **Map.** Match stroke weights, typography, margins and accent colors to the speed cluster. Improve contrast over sky and snow, emphasize upcoming bends and distinguish player, rival, next checkpoint and finish by shape. Retain the hide option.
- [ ] **Timing.** Capture cumulative times on valid ordered gates. Store the split array with the matching personal-best run, keyed by route and compatible mode. Compare against the previous best before overwriting it. Format best and elapsed consistently. Animate a signed delta briefly, then return to distance. Hide the delta on first runs or incompatible saves. Keep online rival gaps separate. Exclude debug jumps, duplicate triggers and invalid runs.
- [ ] **Transitions.** Fade instruments with countdown, wrong-way, pause, resume and finish. Give safety warnings priority over rewards. Clear transient messages on restart. Verify only the active menu panel is visible and interactive during menu transitions, including narrow windows. Match hover, focus, confirm and back feedback for mouse and controller.
- [ ] **Options.** Expose independent camera shake, FOV motion, peripheral blur, vibration and HUD scale. Persist choices. Check 720p, 1080p, 1440p, 4K, 16:10 and ultrawide. Test long times, three-digit speed, partial charge, rival gap and checkpoint notification simultaneously. Cache recurring labels and avoid unnecessary per-frame string and texture creation.

**Exit test** A driver can read speed, gear, charge and the next corner in a glance. No overlap, clipped text, jittering numbers or hidden controls in any supported layout.

## 8 · Final verification and sign-off

- [ ] **Automated checks.** Cover speed magnitude and rounding, recovery continuity, slip hysteresis, event counts, boost drain and refill, valid split ordering, and reset cleanup. Use the project's available test harness or a development-only deterministic replay. Keep debug shortcuts disabled for scored runs.
- [ ] **Driving matrix.** Run keyboard and gamepad on dry, wet, ice, mixed and snow surfaces. Include front push, power slide, countersteer, handbrake release, boost while braking, reverse, airborne landing and a wall scrape. Repeat in close chase, far chase and hood views. Verify reduced-motion settings.
- [ ] **Race regression.** Check countdown, respawn, pause, restart, finish, best-time persistence, AI pace and private races. Verify remote cars render locally appropriate effects without controlling the local HUD, audio events, camera or pad. Confirm no new networking dependency.
- [ ] **Performance.** Compare three identical warm runs in a standalone development build on the same hardware. Track median and 95th/99th percentile CPU and GPU frame times, allocations, active voices and streaming hitches. For a 60 fps target use 16.7 ms as the frame budget. Investigate regressions over 5% against baseline and any new recurring allocations in driving feedback. Repeat on the lowest intended preset.
- [ ] **Blind review.** Randomize baseline and revised footage. Ask at least three drivers when grip first faded, which end slid, when the car recovered, how fast it felt and which impact side they perceived. Then have them drive the same corner. Record missed cues, unnecessary steering corrections and discomfort. Revisit the specific layer causing confusion.
- [ ] **Evidence.** Save paired clips, setup values, build revision, hardware, measured results and remaining defects per pass. Mark an item complete only after its stated check. Keep untested devices or modes explicitly open.

### First playable milestone

Start with one dry hairpin and its snowy equivalent. Deliver the true speed readout, a slip trace, progressive drift release, tire scrub without the drift button and a camera that stays with the slide. Compare ten exits against baseline before adding stronger visual effects. This isolates handling problems while they are still cheap to change.
