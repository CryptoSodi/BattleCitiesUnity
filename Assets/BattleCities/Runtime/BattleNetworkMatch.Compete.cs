using System;
using System.Collections;
using System.Collections.Generic;
using BattleCities.Core;
using BattleCities.UI;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BattleCities.Multiplayer
{
    public sealed partial class BattleNetworkMatch
    {
        string registeredRun;
        bool observingResult;
        internal CompeteEntry Entry { get; private set; }

        void BeginCompete()
        {
            if (Mode != BattleMode.TeamBattle || !BattleSession.Instance.QuickMatching || Round != 1) return;
            if (PilotRun.Length == 0) PilotRun = Guid.NewGuid().ToString("N");
            RegisterSeat();
        }

        void RegisterSeat()
        {
            if (Mode != BattleMode.TeamBattle || Round != 1 || PilotRun.Length == 0 ||
                LocalSlot < 0 || IsPilot(LocalSlot) || !BattlePreparation.Ready ||
                string.IsNullOrEmpty(BattlePreparation.FuelRequestId) ||
                string.IsNullOrEmpty(BattlePreparation.OwnerId) || registeredRun != null) return;
            registeredRun = PilotRun.ToString();
            Entry = new CompeteEntry {
                run = registeredRun, slot = LocalSlot, host = Object.HasStateAuthority,
                mask = PilotMask, seed = PilotSeed, tier = BattlePreparation.TankTier,
                build = Application.version + (MainMenuApiClient.IsMagicBlock ? "+magic" : ""),
                stage = Simulation.Stage, receipt = BattlePreparation.FuelRequestId,
                expectedPlayerId = BattlePreparation.OwnerId
            };
            BattleReplayService.Instance.RegisterCompete(Entry, BattlePreparation.ApiUrl);
        }

        void ObserveCompete()
        {
            if (!Started || Mode != BattleMode.TeamBattle || !BattleSession.Instance.QuickMatching || Round != 1) return;
            RegisterSeat();
            if (Entry == null || observingResult || (!Won && !Lost)) return;
            observingResult = true;
            BattleReplayService.Instance.RegisterCompete(Entry, BattlePreparation.ApiUrl, true);
        }
    }
}

namespace BattleCities
{
    [Serializable]
    public sealed class CompeteEntry
    {
        public string run, build, receipt, expectedPlayerId;
        public int slot, mask, seed, stage, tier;
        public bool host;
        public JObject Request(string action)
        {
            var request = action == "join" ? JObject.FromObject(this) : new JObject();
            request["action"] = action;
            request["run"] = run;
            request["expectedPlayerId"] = expectedPlayerId;
            return request;
        }
    }

    public sealed partial class BattleGame
    {
        void CaptureCompeteFrame()
        {
            if (replayArchive == null || !NetworkMatch || NetworkMatch.Round != 1 || replayRecorder.Error != null ||
                NetworkMatch.Entry == null || !NetworkMatch.Entry.host ||
                !Simulation.MatchStarted || Simulation.Tick <= 0) return;
            if (Simulation.Tick % 30 != 0 && !Simulation.Won && !Simulation.Lost) return;
            // Never attach incomplete evidence after a migration or a missing start.
            var frames = replayArchive.competeFrames ??= new List<int[]>();
            if (frames.Count < (Simulation.Tick + 29) / 30) frames.Add(Simulation.CompeteFrame());
            if (replayRecorder.Data.completion != "completed" || replayRecorder.Data.debugUsed ||
                frames.Count != (Simulation.Tick + 29) / 30) return;
            replayArchive.compete = NetworkMatch.Entry;
            replayArchive.apiUrl = BattlePreparation.ApiUrl;
            replayArchive.uploadStatus = "Sending Compete result";
        }
    }

    public sealed partial class BattleReplayService
    {
        const string CompetePath = "/api/compete/results";
        public void RegisterCompete(CompeteEntry entry, string url, bool observe = false)
        {
            if (CurrentNetwork(url)) StartCoroutine(SeatRequest(entry, url, observe));
        }

        IEnumerator SeatRequest(CompeteEntry entry, string url, bool observe)
        {
            var api = CreateApi(url);
            var request = entry.Request(observe ? "status" : "join");
            try
            {
                for (int i = 0; i < 8; i++)
                {
                    if (i > 0) yield return new WaitForSecondsRealtime(Mathf.Min(12, i * 2));
                    long status = 0;
                    JObject response = null;
                    yield return api.Request("POST", CompetePath, request,
                        (code, json, error) => { status = code; response = json; });
                    if (status == 200 && (bool?)response?["ok"] == true)
                    {
                        if (!observe) yield break;
                        if ((string)response["status"] != "open") { ResultsChanged?.Invoke(); yield break; }
                    }
                    if (PermanentCompeteError(status) || status == 401) yield break;
                }
            }
            finally { ReleaseApi(api); }
        }

        static bool PermanentCompeteError(long code) =>
            code == 400 || code == 409 || code == 410 || code == 413 || code == 422;

        IEnumerator SubmitCompete(MainMenuApiClient api, ReplayArchive archive)
        {
            var entry = archive.compete;
            if (!entry.host || entry.expectedPlayerId != archive.ownerId || archive.replay.mode != "2v2" ||
                archive.replay.completion != "completed" || archive.competeFrames == null)
            {
                archive.uploadStopped = true;
                archive.uploadStatus = "Incomplete Compete recording";
                yield break;
            }
            // Rejoin is idempotent and recovers a transient registration failure after scene exit.
            foreach (var action in new[] { "join", "finish" })
            {
                var request = entry.Request(action);
                if (action == "finish")
                {
                    request["replay"] = JObject.FromObject(archive.replay);
                    request["frames"] = JArray.FromObject(archive.competeFrames);
                }
                long status = 0;
                JObject response = null;
                yield return api.Request("POST", CompetePath, request,
                    (code, json, error) => { status = code; response = json; });
                if (status != 200 || (bool?)response?["ok"] != true)
                {
                    archive.uploadStopped = PermanentCompeteError(status) || status == 403;
                    archive.uploadStatus = archive.uploadStopped ? "Compete unranked • recording retained" :
                        "Compete saved • retry scheduled";
                    if (status == 425) archive.retryAfterUtcTicks = DateTime.UtcNow.AddSeconds(5).Ticks;
                    yield break;
                }
                if (action == "finish")
                {
                    archive.matchId = entry.run;
                    archive.competitiveStatus = (string)response["status"];
                    archive.uploadStatus = archive.competitiveStatus == "rejected" ? "Compete result rejected" :
                        "Compete result recorded";
                    archive.uploadAttempts = 0;
                    archive.retryAfterUtcTicks = 0;
                    ResultsChanged?.Invoke();
                }
            }
        }
    }
}
