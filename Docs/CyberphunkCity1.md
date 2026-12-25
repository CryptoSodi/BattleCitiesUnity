# Cyberphunk City 1

A test-only 13 × 13 night market for four players. Choose **Battle Cities → Cyberphunk City 1 → Play local 2v2** in Unity. **Inspect full board** opens a paused overview. **Validate arena** runs the offline checks. **Open test room lobby** selects the dedicated test room pool in the editor.

In a dedicated test WebGL build, use `?mode=2v2&arena=cyberphunk-city-1`. The map ID is 12005 and the room suffix is `-cyberphunk-city-1-v1`. Production URLs never select this arena.

The blueprint in `Assets/BattleCities/Art/NeonCity/team.json` controls collision and cover. The club, kiosks, four stores, six cross-braced blocks and four striped barriers are protected steel. Four two-cell brick runs and both double HQ guards are breakable. The inside lanes either side of the club have 80 units of clearance for a 64-unit tank. Road paint, steam, rain ripples and the rooftop perimeter are cosmetic.

The original 1254 × 1254 artwork in `NightMarket.png` supplies the texture atlas. Keep the pixel dimensions and sRGB import. The static mesh builder maps individual storefronts and roof parts onto the footprints. `Market.shader` uses a shared clock and a small linear texture for colored light spill and contact shadows. At the standard 70° view the shop, kiosk and club roofs cover roughly half the tank at the back of each building. The front wall ends at the footprint. Other viewing angles naturally change the overlap. Only the contact channel changes on terrain damage. The Foundry masonry batch follows the live wall cells. No additional gameplay colliders are used.
