using System;
using System.Collections;
using System.Text.RegularExpressions;
using BattleCities.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BattleCities.UI
{
    // Admin evidence is fetched with the API's existing session, never embedded in a URL.
    public static class AdminReplayLaunch
    {
        static BattleReplay pending;
        static string pendingPlayer;
        static bool consumed;

        public static string Incoming(string source)
        {
            if (consumed || !Uri.TryCreate(source, UriKind.Absolute, out var url)) return null;
            foreach (var part in url.Query.TrimStart('?').Split('&'))
            {
                var pair = part.Split(new[] { '=' }, 2);
                if (pair.Length != 2 || pair[0] != "adminReplay") continue;
                try
                {
                    var id = Uri.UnescapeDataString(pair[1]);
                    return Regex.IsMatch(id, @"^urp-[a-z0-9-]{1,116}$", RegexOptions.IgnoreCase) ? id : null;
                }
                catch (UriFormatException) { return null; }
            }
            return null;
        }

        public static IEnumerator Load(MainMenuApiClient api, string id, Action<bool, string> completed)
        {
            JObject response = null;
            long status = 0;
            string error = null;
            yield return api.Request("GET", "/api/admin/replays?id=" + Uri.EscapeDataString(id), null,
                (code, json, message) => { status = code; response = json; error = message; });
            if (status != 200 || !string.IsNullOrEmpty(error))
            {
                completed(false, status == 401 || status == 403 ? "ADMIN SESSION EXPIRED. SIGN IN TO THE ADMIN PANEL AND TRY AGAIN." : "REPLAY COULD NOT BE LOADED. TRY AGAIN.");
                yield break;
            }
            try
            {
                var item = response?["item"] as JObject;
                if ((string)item?["id"] != id || !(item?["replay"] is JObject replay)) throw new FormatException();
                pending = ReplayJson.Read(replay.ToString());
                pendingPlayer = (string)item["playerId"];
                completed(true, null);
            }
            catch (Exception)
            {
                pending = null;
                completed(false, "REPLAY IS DAMAGED OR NEEDS A DIFFERENT GAME VERSION.");
            }
        }

        public static bool Take(out BattleReplay replay, out string player)
        {
            replay = pending; player = pendingPlayer;
            if (replay == null) return false;
            pending = null; pendingPlayer = null; consumed = true;
            return true;
        }
    }
}
