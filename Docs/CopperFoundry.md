# Copper Foundry

Copper Foundry is an opt-in 2v2 Brawl arena for test sessions. The stock BattleCity scene loads a separate map and art kit at runtime. Leave the shared map, build list, release defines and scene files unchanged.

## Launch in the Unity Editor

1. Open the BattleCitiesUnity project in Unity 6000.6.0f1. Let the assets import and wait for compilation to finish. Start outside Play Mode.
2. Choose **Battle Cities → Copper Foundry → Horizontal → Play local 2v2** for the 32 × 18 arena. Choose **Battle Cities → Copper Foundry → Play local 2v2** for the original 13 × 13 arena. Focus the Game view. P1 is the green tank at the south start, marked by a white outline on the minimap. Tank paint follows the shared player palette (P1 green, P2 yellow, P3 blue, P4 purple). The HUD eagle emblems identify the two teams (south gold, north green). P1 and P3 appear to the left of Score, P2 and P4 to the right of Rivals. The clock stays centred. Equipped power-ups sit below the left edge. The other three human slots stay idle in local practice. Normal AI reinforcements run under the existing rules.
3. Use **WASD** to drive, **arrows** to aim, **Space** to fire or hold and release, and **E** or the **right mouse button** for the special. Existing tank and loadout restrictions apply. Continue on the local results screen starts another practice round.
4. Stop Play Mode to leave the test session. For an inspection view, use **Inspect full board** instead of Play local 2v2. It starts with the simulation paused and frames all four starts. During local practice, either menu command resets the arena in its respective view. Normal matches retain the existing gameplay camera.
5. Run **Validate arena** in the same menu for the automated map, simulation, replay and selector checks.

## Horizontal layout

**Horizontal → Inspect full board** opens a paused overview. Only this inspection view fits both HQs and the border below the HUD. During gameplay the camera follows the local player at the same tile scale as the square arena. Both versions use the configured zoom and Zoom Out power-up, with tracking limits based on their own map dimensions. The horizontal version extends the straight pipes and adds couplings and service panels. The elbows, animated gauges and four steam vents retain their original size.

The art project's `docs/levels/fullscreen-2v2/copper-foundry-team.json` defines the 2,048 × 1,152 unit field. Unity's `Art/CopperFoundry/team-wide.json` adds the existing invulnerability rule to all seven steel regions. The 6 × 6 central furnace and two 3 × 6 lava bays reuse the square kit. Both eagles have the square arena's two staggered rows of bricks on each exposed side. Elsewhere the renderer groups adjacent fragments into larger blocks and rebuilds them after damage. Collision and damage still use the original 16-unit fragments.

**Validate arena** checks both versions. The horizontal checks cover 1,004 terrain cells, four routes per spawn, destructibility, HQ wins, checkpoint recovery, replay and room compatibility.

## Multiplayer QA

Choose **Open test room lobby** on each of four separate Editor clients in the same region. Leave **2V2 BRAWL** selected and verify **COPPER FOUNDRY** is displayed. Have one create the room and the others join with its full code. For quick match every participant must also select this variant. Ordinary 2v2 and CTF stay in their original pools. Test joining, reconnecting, host migration and rematching together before any release.

- For horizontal multiplayer choose **Horizontal → Open test room lobby** on all clients and check for **FOUNDRY WIDE**. Its map ID is `12002` and Photon suffix is `-copper-wide-v1`.
- Map ID `12001` is reserved for square Foundry in the session. The stage parameter used by the legacy team simulation remains 1.
- Square Foundry uses the test Photon version with `-copper-foundry-v2` appended. Bump the suffix when changing the map or compatibility requirements. The session keeps this choice during recovery. The network match verifies mode and map agreement before binding the game.
- Foundry menu launches use the test API profile until leaving Play Mode. A regular Editor launch keeps the existing default. Replay presentation uses the team replay's map hash.

## Dedicated WebGL test player

Only a separate WebGL player compiled with `BATTLE_COPPER_TEST` in the WebGL Player Settings scripting defines can include Foundry. This symbol is off in the checked-in project. Apply it only in a dedicated test workspace, before compiling, so the scene build processor can also see it. The processor injects the art reference into the build copy of BattleCity. Do not set it on a shared or production build.

After publishing a dedicated test player, use `https://test.battlecities.com/?mode=2v2&arena=copper-foundry-wide` for the horizontal version or `?mode=2v2&arena=copper-foundry` for the square version. The selector requires the exact HTTPS test origin and TeamBattle mode. A localhost player, Magic, production, a query on another domain, or a default player cannot activate it. No site update is part of these instructions.

## Assets and rendering

- The kit in `Assets/BattleCities/Art/CopperFoundry` holds a copy of the approved `team.json`, five referenced GLBs, the packed plate, flow and grain sheet, the wear masks, the URP shader and explicit Unity references. Keep the kit outside Resources.
- In the source art repository, `blender assets/copper-foundry/CopperFoundry.blend` contains the editable models. The Blender 5.2 script `build.py` recreates the blend, metrics and individual GLBs. The companion Python script `surfaces.py` uses Pillow for the packed sheet. Regenerating will overwrite art in the working folder. Preserve manual edits first.
- The furnace, braced tile, plain tile and trough each use one material. UV0.x encodes the surface finish as an index divided by 16. Retain that channel and the linear vertex colours when re-exporting the models. The five round bars, end sockets, dark washers and turned rivets are geometry.
- Run `node scale.cjs` with Sharp available in the art directory to regenerate the 512 × 512 linear material map. The red, green and blue channels encode oxidation, roughness and scratches. Steam and dark smoke use separate particle pools. The reduced effects setting halves the soot capacity from 96 to 48.
- Reuse the imported Unity .meta files when updating the copies. Check the kit references, keep the texture linear, run the Editor validation and refresh the source catalog with `rtk proxy node "blender assets/build_asset_browser_manifest.cjs"`.
- The furnace foundation and both X-braced steel bars are indestructible. Both layouts protect every permanent steel cell (52 square, 200 horizontal). Brick walls and HQ guards remain breakable. Temporary defence power-ups keep the game's existing rules. Version 1 replays keep their original damage behaviour and grate visuals. Decorative meshes have no colliders. The wall contact mask updates on terrain rebuilds, including checkpoint restore.
- Both arena layouts build the copper supply lines, cable bundles, gauges, indicator lamps and return vents as one fixed mesh outside the field. The camera leaves space for these details at the arena edges. Both HQs use the complete standard eagle model with its original dark pedestal and materials. Team colors stay on the HUD. No border geometry participates in collisions.
- A separate mesh lays two staggered courses of bricks across the surviving 16-unit cells whenever terrain changes. Fragments, gaps and checkpoint restores follow the simulation. Smoke, gauge pressure, impact lighting, bubbles and sparks use local presentation time. The visual effects never write to match state.
- The low-effects path omits the furnace point light and reduces particle counts and frequency for touch, mobile, reported graphics memory below 2000 MB or a viewport below 550 pixels high. All clients use the same simulation.
