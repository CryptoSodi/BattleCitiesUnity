# City

A canal divides the two halves of this 13 × 13 test arena. All four street walls use the same staggered Foundry brickwork as the two eagle guards. Two staggered rows of 16-unit damage cells make up each 32-unit wall. The outer row can break while the inner row still protects the eagle. The wooden bridges near the west and east edges and the central star plaza are permanent crossings. The gold star is paving. It has no capture or scoring effect. The water sits 0.68 tiles below street level. The masonry and supports inside the channel are decorative. Tanks can drive through the hedges. Shots clear the water, break the orange masonry and stop at the six fixed steel blocks.

In Unity, choose **Battle Cities → City → Play local 2v2** for normal player follow or **Inspect full board** for a paused overview. Local practice uses the four existing player slots and the normal game controls. **Validate arena** checks the routes, both directions over each bridge, the two HQs, damage, checkpoint and replay behavior and room isolation.

For a test room, use **Open test room lobby** on matching editors, choose 2v2 Brawl and check for CITY. Only the dedicated test WebGL configuration supports `?mode=2v2&arena=city` on the test host. The arena ID is 12004 and its room suffix is `-city-v1`.

The map lives in `Assets/BattleCities/Art/City/team.json`. The three ground-detail bridge rectangles cut the water using BattleBridgeLayout. CityMesh uses the supplied 1254 × 1254 art as an sRGB texture atlas. Preserve its dimensions. CityView batches the fixed scenery separately from the live Foundry masonry. The stage adds no colliders or custom game rules.
