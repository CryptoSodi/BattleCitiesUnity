# Ice Hill

Ice Hill is a 13 × 13 test arena for 2v2 Brawl. It uses the existing BattleCity scene and the test arena HUD, player colours, camera, controls and base models.

## Play in Unity

- Choose **Battle Cities → Ice Hill → Play local 2v2** and focus the Game view. Drive the green tank with WASD. The other three player slots stay idle in local practice. Standard AI reinforcements join during the match.
- From the south-left spawn, go left into the gap between the low brick wall and the blue brace. Drive up onto the ice, turn right and release movement. The tank will skid along the lower lane. Repeat on snow to compare.
- Choose **Inspect full board** for a paused view. **Play local 2v2** restarts the match with player follow at the normal zoom. Only inspection fits the whole board.
- Choose **Validate arena** to check spawn routes, surface coverage, sliding, prediction, collision, checkpoint recovery, replay, destructibility, HQ victory and test-room isolation.

## Terrain and rendering

The map lives in `Assets/BattleCities/Art/IceHill/team.json`. Its first four regions define the north, south, west and east strips of one continuous frozen track. Keep them in that order for the shader. Only the turquoise track uses the existing slippery terrain rule. While driving, any overlap of a player tank with ice arms a half-second coast on release. Steering immediately resumes control. Driving completely clear onto snow removes the coast. The player simulation, network prediction, replay and checkpoint formats are unchanged.

Five faceted crystals sit on a snow-covered rock shelf in the middle of the arena. They share one indestructible five-tile steel strip. The four blue braces are also invulnerable. The crystals use their actual mesh depth. The peaks hide the overlapping parts of tanks in the north lane, while tanks in the south lane pass in front of the shelf. The snow-covered masonry retains the same destructible cells as Copper Foundry. The mountain border, icicles, pines and flags sit outside the playable field. The snow caps are regenerated from live brick cells on terrain changes. The five crowns and their rock shelf use the supplied artwork in `CrystalRidge.png`. The geometry in `IceHillMesh.CrystalLedge` maps each cut to the original 472 × 170 texture. Keep that texture in sRGB with no resizing. The shader adds glints to the crystal faces.

The frost shader uses a linear packed texture with relief, cracks and powder detail in the red, green and blue channels. The snowfall, powder and fading tread marks are local visual effects.

## Test rooms

On four matching Editor clients, choose **Battle Cities → Ice Hill → Open test room lobby**. Select 2v2 Brawl and check for **ICE HILL** before creating or joining a room. The test arena uses map ID 12003 and its own Photon suffix `-ice-hill-v1`. Ordinary 2v2, CTF and the two Foundry variants have separate pools. A dedicated test WebGL player using the existing BATTLE_COPPER_TEST configuration can select `?mode=2v2&arena=ice-hill` on the test domain. No production build setting or public release is required.
