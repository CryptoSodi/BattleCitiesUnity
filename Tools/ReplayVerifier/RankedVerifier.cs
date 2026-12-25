using BattleCities.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Text.RegularExpressions;

internal static class RankedVerifier
{
    private static void Require(bool value)
    {
        if (!value) throw new FormatException("Ranked evidence mismatch.");
    }

    // Run only against a reviewed checkout. No replay or network input enters the registry.
    internal static void Export(string root, string output)
    {
        var version = File.ReadLines(Path.Combine(root, "ProjectSettings/ProjectSettings.asset"))
            .Select(x => Regex.Match(x, @"^\s*bundleVersion:\s*([\w.+-]+)\s*$")).Single(x => x.Success).Groups[1].Value;
        var entries = new List<object>();
        for (int stage = 1; stage <= 35; stage++)
        for (int tier = 0; tier < 4; tier++)
        {
            var file = Path.Combine(root, $"Assets/BattleCities/Resources/Maps/{stage:00}.json");
            var map = JsonConvert.DeserializeObject<MapData>(File.ReadAllText(file), ReplayJson.Settings);
            var sim = new BattleSimulation(map, stage, playerTier: tier);
            RankedRules.Configure(sim);
            var r = new ReplayRecorder(sim, map, version).Data;
            entries.Add(new { r.simulationVersion, r.buildVersion, r.levelNumber, r.levelHash, r.configHash, r.map, r.config });
        }
        File.WriteAllText(output, ReplayJson.Write(new { format = "ranked-content-v1", entries }));
    }

    internal static object Verify(string file)
    {
        Require(new FileInfo(file).Length <= 2 * BattleReplay.MaxBytes + 16384);
        var packet = JObject.Parse(File.ReadAllText(file));
        var token = (JObject)packet["replay"];
        var content = packet["content"];
        foreach (var key in new[] { "simulationVersion", "buildVersion", "levelNumber", "levelHash", "configHash", "map" })
            Require(content[key] != null && JToken.DeepEquals(token[key], content[key]));
        Require(JToken.DeepEquals(token["seed"], packet["seed"]));
        token["map"] = content["map"];
        Require(ReplayJson.Hash(token["config"].ToObject<ReplayConfig>()) == (string)content["configHash"]);
        token["config"] = content["config"];
        var data = ReplayJson.Read(token.ToString(Formatting.None));
        Require(data.mode == "single" && data.completion == "completed" && !data.debugUsed);
        var inventory = packet["inventory"] as JArray ?? new JArray();
        int use = 0;
        if (data.config.campaignStart != null)
            Require(data.levelNumber > 1 && data.config.campaignStart.Length == 1 &&
                data.config.campaignStart[0].slot == -1 && data.config.campaignStart[0].startingTier == data.config.playerTier);
        var sim = ReplayPlayer.CreateSimulation(data);
        RankedRules.Configure(sim);
        Require(ReplayJson.Hash(sim.ReplayConfiguration()) == data.configHash);
        int checkpoint = 0, nextEvent = 0, pending = 0, lastShot = 0;
        bool stepping = false;
        var collections = new List<object>();
        sim.DropRequested += () => pending++;
        sim.CurrencyClaimed += marker =>
        {
            // The simulator can auto-apply an item when no square is free.
            // Only physical collection during Step earns a ticket.
            if (stepping) collections.Add(new { index = int.Parse(marker), tick = sim.Tick });
        };
        void Check()
        {
            if (data.checkpoints[checkpoint].tick != sim.Tick) return;
            Require(data.checkpoints[checkpoint++].stateHash == sim.ReplayStateHash());
        }
        Check();
        sim.EquippedSecondary = (SecondaryAttack)(data.config.playerTier + 1);
        foreach (var run in data.inputs)
        {
            Require(run.enemyFire && run.secondaries[0] == (int)sim.EquippedSecondary && run.secondaries.Skip(1).All(x => x == 0));
            var command = ReplayRecorder.Unpack(run.commands[0]);
            for (int n = 0; n < run.count; n++)
            {
                int tick = sim.Tick + 1;
                Require(!sim.Won && !sim.Lost && tick == run.tick + n);
                // Derive each spawn from the previous simulation step. The recorded
                // event is only a consistency check and never supplies the item.
                int count = pending;
                pending = 0;
                for (int i = 0; i < count; i++)
                {
                    Require(nextEvent < data.events.Count);
                    var e = data.events[nextEvent];
                    Require(e.tick == tick && e.kind == "pickup" && e.value == null && e.slot == 0 && !e.connected);
                    sim.SpawnPickup(null, (nextEvent++).ToString());
                }
                // A server receipt is bound to exactly one tick. Never use the
                // replay's item type as the authority for an inventory effect.
                if (use < inventory.Count && (int)inventory[use]["tick"] == tick)
                {
                    string type = (string)inventory[use++]["type"];
                    Require(sim.CanAcceptPlayerFire && nextEvent < data.events.Count);
                    var e = data.events[nextEvent++];
                    Require(e.tick == tick && e.kind == "powerup" && !e.connected && e.slot == 0 &&
                        e.value == type && ReplayJson.Powerups.Contains(type) && !type.StartsWith("batc"));
                    sim.ApplyPowerupForSlot(type, 0);
                }
                Require(nextEvent == data.events.Count || data.events[nextEvent].tick > tick);
                Require(!command.PowerShot || (command.Fire && RankedRules.ChargePossible(tick, lastShot)));
                if (command.Fire)
                {
                    Require(sim.CanAcceptPlayerFire && sim.CanFire(sim.Player));
                    lastShot = tick;
                }
                stepping = true;
                sim.Step(command);
                stepping = false;
                Require(sim.Tick == tick);
                Check();
            }
        }
        var result = ReplayResult.From(sim);
        Require(checkpoint == data.checkpoints.Count && nextEvent == data.events.Count && (result.won ^ result.lost));
        Require(ReplayJson.Hash(result) == ReplayJson.Hash(data.claimedResult));
        Require(use == inventory.Count);
        var carry = sim.Won && sim.Stage < 35 ? sim.CampaignEndState() : null;
        var next = sim.ReplayConfiguration();
        next.campaignStart = carry;
        return new { reproduced = true, verifier = "ranked-v2", data.simulationVersion, result, collections,
            inventoryUses = use, carry, nextConfigHash = carry == null ? null : ReplayJson.Hash(next) };
    }

    // Produces a deterministic integration recording using the real recorder.
    internal static void Fixture(string manifest, uint seed, string output)
    {
        var entry = JObject.Parse(File.ReadAllText(manifest))["entries"][0];
        var map = entry["map"].ToObject<MapData>();
        var sim = new BattleSimulation(map, (int)entry["levelNumber"], playerTier: (int)entry["config"]["playerTier"]);
        RankedRules.Configure(sim);
        var recorder = new ReplayRecorder(sim, map, (string)entry["buildVersion"]);
        recorder.Reseed(seed);
        sim.EquippedSecondary = (SecondaryAttack)(sim.SelectedTankTier + 1);
        int pending = 0;
        sim.DropRequested += () => pending++;
        while (!recorder.Finished)
        {
            int count = pending;
            pending = 0;
            for (int i = 0; i < count; i++)
            {
                recorder.RecordEvent(new ReplayEvent { kind = "pickup" });
                sim.SpawnPickup();
            }
            var cmd = new Command { Fire = sim.CanAcceptPlayerFire && sim.CanFire(sim.Player), Aim = Facing.Up };
            if (sim.PickupType != null && sim.Player != null)
            {
                float dx = sim.PickupX - sim.Player.X, dy = sim.PickupY - sim.Player.Y;
                cmd.Move = Math.Abs(dx) > Math.Abs(dy) ? dx < 0 ? Facing.Left : Facing.Right : dy < 0 ? Facing.Up : Facing.Down;
                cmd.Aim = cmd.Move;
            }
            recorder.BeforeStep(cmd);
            sim.Step(cmd);
            recorder.AfterStep();
        }
        File.WriteAllText(output, ReplayJson.Write(recorder.Data));
    }
}
