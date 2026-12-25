#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using BattleCities.Core;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

namespace BattleCities.Multiplayer
{
    // Standalone editor check. No Photon connection, wallet, Fuel or API required.
    public static class CompetePilotChecks
    {
        static void CheckPilotSteering(MapData map, Action<bool,string> check)
        {
            var sim = new BattleSimulation(map);
            sim.ConfigureMultiplayer(BattleMode.TeamBattle);
            for (int slot = 0; slot < 4; slot++) sim.SetParticipant(slot, true);
            sim.BeginMatch();

            // A rival one unit off the routing grid in a single-tank lane used
            // to make the pilot reverse every time it recalculated the path.
            var pilot = sim.Tanks.Single(t => t.Slot == 2);
            var rival = sim.Tanks.Single(t => t.Slot == 3);
            pilot.X = rival.X = 544;
            pilot.Y = 520;
            rival.Y = 319;
            var commands = new Dictionary<int,Command>();
            bool fired = false;
            for (int tick = 0; tick < 210; tick++)
            {
                var input = sim.PilotCommand(2);
                check(input.Move == null || input.Move == Facing.Up, "pilot reverses in a clear lane");
                if (tick >= 90)
                {
                    check(input.Move == null && input.Aim == Facing.Up, "hold the firing lane");
                    fired |= input.Fire;
                }
                input.Fire = false; // Keep the stationary target alive for the full check.
                commands[2] = input;
                sim.StepMultiplayer(commands);
            }
            check(fired && pilot.Y - rival.Y >= 64 && pilot.Y - rival.Y <= 88, "advance and engage the rival");
            float stoppedAt = pilot.Y;
            sim.SetParticipant(3, false);
            for (int tick = 0; tick < 60; tick++)
            {
                commands[2] = sim.PilotCommand(2);
                sim.StepMultiplayer(commands);
            }
            check(pilot.Y <= stoppedAt - 64, "resume advancing after a rival leaves");
        }

        static void CheckSpawnRules(MapData map, Action<bool,string> check)
        {
            var idle = new Dictionary<int,Command>();
            BattleSimulation Start(bool reinforcements = false)
            {
                var battle = new BattleSimulation(map) { DisableEnemyFire = true };
                battle.ConfigureMultiplayer(BattleMode.TeamBattle, teamReinforcements: reinforcements);
                for (int i = 0; i < 4; i++) battle.SetParticipant(i, true);
                battle.BeginMatch();
                return battle;
            }

            var sim = Start();
            for (int tick = 0; tick < 1200; tick++)
            {
                sim.StepMultiplayer(idle);
                check(sim.Tanks.Count == 4 && sim.Tanks.All(t => t.Player), "no support waves in online 2v2");
            }
            for (int slot = 0; slot < 4; slot++)
            {
                var tank = sim.Tanks.Single(t => t.Slot == slot);
                float x = sim.Width / 2 + (slot < 2 ? -128 : 128);
                float y = slot % 2 == 0 ? sim.Height - 32 : 32;
                check(tank.X == x && tank.Y == y, "home pad " + slot);
                var blocker = sim.Tanks.Single(t => t.Slot == (slot ^ 2));
                float oldX = blocker.X;
                sim.Tanks.Remove(tank);
                sim.Participants[slot].Lives = 2;
                sim.Participants[slot].Respawn = 0;
                blocker.X = x;
                for (int i = 0; i < 30; i++) sim.StepMultiplayer(idle);
                check(sim.Tanks.Count == 3 && !sim.Tanks.Any(t => t.Slot == slot), "blocked pad must wait " + slot);
                blocker.X = oldX;
                sim.StepMultiplayer(idle);
                var returned = sim.Tanks.Single(t => t.Slot == slot);
                check(returned.X == x && returned.Y == y && sim.Participants[slot].Lives == 2,
                    "return to own pad without losing an extra life " + slot);
            }

            var resumed = Start(true);
            resumed.RestoreNetworkCheckpoint(sim.SaveNetworkCheckpoint());
            for (int i = 0; i < 60; i++) resumed.StepMultiplayer(idle);
            check(resumed.Tanks.Count == 4 && resumed.Tanks.All(t => t.Player), "migration keeps the four-seat rule");

            foreach (bool legacy in new[] { false, true })
            {
                var battle = new BattleSimulation(map);
                battle.ConfigureMultiplayer(BattleMode.TeamBattle, teamReinforcements: legacy);
                var recorder = new ReplayRecorder(battle, map, "pilot-spawn-check");
                for (int i = 0; i < 4; i++) battle.SetParticipant(i, true);
                battle.BeginMatch();
                for (int tick = 0; tick < 60; tick++)
                {
                    recorder.BeforeStep(default, idle);
                    battle.StepMultiplayer(idle);
                    recorder.AfterStep();
                }
                recorder.Finish("aborted");
                string json = ReplayJson.Write(recorder.Data);
                check(json.Contains("rosterOnly2v2") == !legacy, "legacy replay format");
                var playback = new ReplayPlayer(ReplayJson.Read(json));
                while (!playback.Complete && playback.Error == null) playback.Step();
                check(playback.Complete && playback.Simulation.Tanks.Any(t => !t.Player) == legacy,
                    "replay uses the recorded spawn rules " + playback.Error);
            }
        }

        [MenuItem("Battle Cities/Validate Compete pilots")]
        public static void Validate()
        {
            void Check(bool condition, string description)
            {
                if (!condition) throw new InvalidOperationException("Compete pilots: " + description);
            }
            var queue = new PilotQueue();
            Check(queue.Advance(0,0,true,60) == 0, "an empty host must not start a game");
            Check(queue.Advance(1,0,false,60) == 0, "disabled");
            Check(queue.Advance(1,0,true,11) == 0, "first player grace");
            Check(queue.Advance(1,0,true,1) == 2, "rival 1 first");
            Check(queue.Advance(1,2,true,5) == 2, "staggered arrivals");
            Check(queue.Advance(1,2,true,1) == 6, "teammate second");
            Check(queue.Advance(1,6,true,6) == 14, "rival 2 last");
            Check(PilotQueue.NextSeat(0,0,true) == 0, "first player");
            Check(PilotQueue.NextSeat(1,0,true) == 1, "second player is rival 1");
            Check(PilotQueue.NextSeat(1,2,true) == 2, "new player takes open teammate seat");
            Check(PilotQueue.NextSeat(5,2,true) == 3, "new player takes open rival 2 seat");
            Check(queue.Advance(5,2,true,6) == 10, "mixed room fills rival 2");
            Check(PilotQueue.NextSeat(5,10,true) == 1, "accepted connection wins last-seat race");
            Check(queue.Advance(7,10,true,0) == 8, "human priority");
            Check(PilotQueue.NextSeat(15,0,true) == -1, "never displace a person");
            Check(queue.Advance(15,8,true,0) == 0, "all humans");
            Check(queue.Advance(1,6,false,1) == 0, "disable clears waiting pilots");
            Check(queue.Advance(1,0,true,1) == 0, "fresh wait after disable");
            for (int local = 0; local < 4; local++)
            {
                int people = 1 << local;
                int pilots = 0;
                queue = new PilotQueue();
                for (int offset = 1; offset < 4; offset++)
                {
                    int expected = local ^ offset;
                    Check(PilotQueue.NextSeat(people, pilots, true) == expected, "human arrival order " + local);
                    int next = queue.Advance(people, pilots, true, offset == 1 ? 12 : 6);
                    Check(next == (pilots | (1 << expected)), "pilot arrival order " + local);
                    pilots = next;
                }
            }
            for (int people = 1; people < 16; people++)
            {
                queue = new PilotQueue();
                int mask = 0;
                for (int i = 0; i < 3; i++) mask = queue.Advance(people, mask, true, i == 0 ? 12 : 6);
                Check((people | mask) == 15 && (mask & people) == 0, "seat allocation " + people);
            }
            for (int seed = 0; seed < 8; seed++)
            {
                var names = new HashSet<string>();
                for (int i = 0; i < 4; i++) Check(names.Add(BattleNetworkMatch.Callsign(seed, i)), "distinct callsigns");
            }

            var map = JsonConvert.DeserializeObject<MapData>(Resources.Load<TextAsset>("Maps/01-team").text);
            CheckSpawnRules(map, Check);
            CheckPilotSteering(map, Check);
            var sim = new BattleSimulation(map);
            sim.ConfigureMultiplayer(BattleMode.TeamBattle);
            for (int slot = 0; slot < 4; slot++) sim.SetParticipant(slot, true);
            sim.BeginMatch();
            var commands = new Dictionary<int,Command>();
            int moved = 0, fired = 0;
            for (int frame = 0; frame < 240 && !sim.Won && !sim.Lost; frame++)
            {
                for (int slot = 1; slot < 4; ++slot) commands[slot] = sim.PilotCommand(slot);
                sim.StepMultiplayer(commands);
                Check(sim.Tanks.Count <= 4 && sim.Tanks.All(t => t.Player), "a pilot must only drive a roster tank");
                foreach (var t in sim.Tanks)
                    if (t.Player && t.Slot > 0 && t.Y > 128 && t.Y < sim.Height - 128) moved |= 1 << t.Slot;
                foreach (var shot in sim.Shots)
                    if (shot.Player && shot.OwnerSlot > 0) fired |= 1 << shot.OwnerSlot;
            }
            Check(moved == 14, "all three tanks should leave their spawn lanes");
            Check(fired == 14, "each pilot must fire through the ordinary simulation");
            Debug.Log("Compete pilot checks passed");
        }
    }
}
#endif
