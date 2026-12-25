using System;
using System.Collections;
using System.Text;
using BattleCities.Core;
using BattleCities.UI;
using Fusion;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace BattleCities.Multiplayer
{
    // The queue is advanced only by state authority. No simulated Photon players,
    // account credentials, power-up receipts or network inputs are created.
    internal sealed class PilotQueue
    {
        internal const float FirstDelay = 12f, NextDelay = 6f;
        float remaining = FirstDelay;

        // The menu uses XOR offsets 0, 1, 2, 3 for you, rival 1, teammate, rival 2.
        // Keep that order relative to the remaining player after a pregame departure.
        internal static int NextSeat(int people, int pilots, bool incomingPlayer = false)
        {
            int anchor = 0;
            while (anchor < 3 && people != 0 && (people & (1 << anchor)) == 0) anchor++;
            // A connection already accepted while the last pilot joined takes priority.
            int taken = incomingPlayer && (people | pilots) == 15 ? people : people | pilots;
            for (int offset = 0; offset < 4; offset++)
            {
                int slot = anchor ^ offset;
                if ((taken & (1 << slot)) == 0) return slot;
            }
            return -1;
        }

        internal int Advance(int people, int pilots, bool enabled, float dt)
        {
            if (!enabled || people == 0)
            {
                remaining = FirstDelay;
                return 0;
            }
            pilots &= ~people;
            if ((people | pilots) == 15) return pilots;
            remaining -= dt;
            if (remaining <= 0)
            {
                int slot = NextSeat(people, pilots);
                if (slot >= 0) pilots |= 1 << slot;
                remaining = NextDelay;
            }
            return pilots;
        }
    }

    public sealed partial class BattleNetworkMatch
    {
        [Networked] public int PilotMask { get; set; }
        [Networked] public int PilotSeed { get; set; }
        [Networked] NetworkString<_32> PilotRun { get; set; }
        readonly PilotQueue pilotQueue = new PilotQueue();
        bool checkingPolicy, allowPilots;
        float nextPolicyCheck, policyExpires, lastWaitTime = -1;
        int reportingRound, completedRound;
        bool hiddenForPilots;
        public bool PilotResultPending { get; private set; }
        static readonly string[] Callsigns = { "EMBER", "COMET", "ROOK", "NOVA", "FLINT", "JAVELIN", "ONYX", "ECHO" };
        public static string Callsign(int seed, int slot) => Callsigns[(seed + slot) % Callsigns.Length];
        public bool IsPilot(int slot) => (PilotMask & (1 << slot)) != 0;
        public int OccupiedCount
        {
            get
            {
                int mask = SeatMask, occupied = 0;
                while (mask != 0) { occupied += mask & 1; mask >>= 1; }
                return occupied;
            }
        }

#if UNITY_EDITOR
        // Local Fusion tests never contact the public API.
        public static string OfflinePilotEndpoint;
#endif
        string Endpoint
        {
            get
            {
                if (Runner.GameMode == GameMode.Single)
                {
#if UNITY_EDITOR
                    return OfflinePilotEndpoint;
#else
                    return null;
#endif
                }
                return (BattlePreparation.ApiUrl ?? MainMenuApiClient.DefaultApiBaseUrl).TrimEnd('/') + "/api/compete/pilots";
            }
        }

        void UpdatePilots()
        {
            if (Mode != BattleMode.TeamBattle || !BattleSession.Instance.QuickMatching ||
                Started || Simulation?.MatchStarted == true) return;
            int people = 0;
            for (int i = 0; i < 4; ++i)
                if (Players[i] != PlayerRef.None) people |= 1 << i;
            // Keep the roster fixed through scene loading. A real connection
            // already accepted by Photon may still take a pilot's place.
            bool full = (PilotMask | people) == 15 && people != 0;
            float now = Time.realtimeSinceStartup;
            if (!full && people != 0 && !checkingPolicy && now >= nextPolicyCheck)
            {
                nextPolicyCheck = now + 5;
                if (!string.IsNullOrEmpty(Endpoint)) StartCoroutine(ReadPolicy(Endpoint));
            }

            // Fusion may catch up multiple ticks in one rendered frame.
            bool enabled = allowPilots && now < policyExpires;
            float elapsed = lastWaitTime < 0 ? 0 : now - lastWaitTime;
            lastWaitTime = !full && enabled && people != 0 ? now : -1;
            int before = PilotMask;
            PilotMask = full ? before & ~people : pilotQueue.Advance(people, before, enabled, elapsed);
            if (before != PilotMask && Simulation != null)
            {
                for (int i = 0; i < 4; ++i)
                    if ((before & (1 << i)) != 0 && !IsPilot(i) && Players[i] == PlayerRef.None)
                        Simulation.SetParticipant(i, false);
            }
            full = (people | PilotMask) == 15;
            bool hide = PilotMask != 0 && full;
            if (hide != hiddenForPilots && Runner.SessionInfo.IsValid)
            {
                hiddenForPilots = hide;
                Runner.SessionInfo.IsVisible = !hide;
            }
        }

        IEnumerator ReadPolicy(string url)
        {
            checkingPolicy = true;
            try
            {
                using var request = UnityWebRequest.Get(url);
                request.timeout = 4;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success) yield break;
                try
                {
                    var policy = JObject.Parse(request.downloadHandler.text);
                    allowPilots = policy["enabled"]?.Type == JTokenType.Boolean && (bool)policy["enabled"];
                    policyExpires = Time.realtimeSinceStartup + 15;
                }
                catch (Newtonsoft.Json.JsonException) { allowPilots = false; }
            }
            finally { checkingPolicy = false; }
        }

        // Only the host reports results. The persistent session owns the upload
        // so leaving the arena immediately after a win doesn't cancel it.
        void RecordPilots()
        {
            if (PilotMask == 0 || !Simulation.MatchStarted || completedRound == Round) return;
            if (reportingRound == Round && !Simulation.Won && !Simulation.Lost) return;
            if (string.IsNullOrEmpty(Endpoint)) return;
            if (reportingRound != Round)
            {
                reportingRound = Round;
                if (PilotRun.Length == 0) PilotRun = Guid.NewGuid().ToString("N");
                BattleSession.Instance.StartCoroutine(Report(Endpoint, new JObject {
                    { "action", "start" }, { "run", PilotRun.ToString() }, { "mask", PilotMask }, { "seed", PilotSeed }
                }));
            }
            if (Simulation.Won || Simulation.Lost)
            {
                completedRound = Round;
                PilotResultPending = true;
                BattleSession.Instance.StartCoroutine(FinishReport(Endpoint, PilotRun.ToString(), BattleSimulation.TeamForSlot(Simulation.WinnerSlot)));
            }
        }

        IEnumerator FinishReport(string url, string run, int winner)
        {
            yield return Report(url, new JObject { { "action", "finish" }, { "run", run }, { "winner", winner } });
            PilotResultPending = false;
        }

        static IEnumerator Report(string url, JObject data)
        {
            var bytes = Encoding.UTF8.GetBytes(data.ToString(Newtonsoft.Json.Formatting.None));
            for (int attempt = 0; attempt < 3; attempt++)
            {
                using var request = new UnityWebRequest(url, "POST");
                request.uploadHandler = new UploadHandlerRaw(bytes);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 5;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success) yield break;
                if (request.responseCode == 400 || request.responseCode == 403) break;
                if (attempt < 2) yield return new WaitForSecondsRealtime(1 + attempt * 2);
            }
            Debug.LogWarning("Compete pilot statistics could not be saved.");
        }
    }
}
