# Cyberphunk City 2

In Unity, choose **Battle Cities → Cyberphunk City 2 → Play local 2v2**. The same menu has a paused **Inspect full board** view, **Validate arena** and **Open test room lobby**. A dedicated test WebGL player selects this arena with `?mode=2v2&arena=cyberphunk-city-2` on a test host. Room pool `-cyberphunk-city-2-v1`, map 12006.

The street is clear between trains. A horn sounds once per second during the three-second countdown. Follow the amber arrows to see which way the train will travel. Drive fully off the striped track before it reaches you. The train costs one life even with shields, then the usual respawn rules apply. The track itself never deals damage.

The schedule uses the match's initial seed and 60 Hz simulation ticks. Each 18-second interval has one warning starting 5–11 seconds into it. Train entries are 12–24 seconds apart. The three-car train takes 2.4 seconds to clear the board. Contact uses only its moving hull, including the trailing car. It cannot destroy walls, buildings or bases. The host resolves hits. Test peers use the replicated seed and state tick. Replay playback uses the recording's seed and host migration restores the same seed from the checkpoint.

The `neon-rail` ground marker in `Assets/BattleCities/Art/NeonCity/rail.json` enables the test hazard. The market uses the existing City 1 sign atlas. The tracks and train are separate meshes with a shared shader. The crossing horn and wheel sounds are synthesized and use the existing effects level.
