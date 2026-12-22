#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using UnityEngine;
using BattleCities.Core;
using Newtonsoft.Json;
using System;

namespace BattleCities
{
    // Referenced by a scene processor only for a dedicated test player.
    public sealed class CopperFoundryAssets : ScriptableObject
    {
#if UNITY_EDITOR
        public const string EditorLaunchKey = "CopperFoundry.Launch";
#endif
        public const int MapId = 12001;
        public const int WideMapId = 12002;
        public const string WidePool = "-copper-wide-v1";
        public const int IceMapId = 12003;
        public const int ChristmasMapId = 12007;
        public const string ChristmasPool = "-christmas-village-v2";
        public const int MetroMapId = 12006;
        public const string MetroPool = "-cyberphunk-city-2-v1";
        public const int NeonMapId = 12005;
        public const string NeonPool = "-cyberphunk-city-1-v1";
        public const int CityMapId = 12004;
        public const string CityPool = "-city-v1";
        public const string IcePool = "-ice-hill-v1";
        public static bool IsArena(int id) => id == MapId || id == WideMapId || id == IceMapId || id == CityMapId || id == NeonMapId || id == MetroMapId || id == ChristmasMapId;
        public static string RoomSuffix(int id) => id == ChristmasMapId ? ChristmasPool : id == MetroMapId ? MetroPool : id == NeonMapId ? NeonPool : id == CityMapId ? CityPool : id == IceMapId ? IcePool : id == WideMapId ? WidePool : id == MapId ? Pool : "";
        public static string Label(int id) => id == ChristmasMapId ? "CHRISTMAS VILLAGE" : id == MetroMapId ? "CYBERPHUNK CITY 2" : id == NeonMapId ? "CYBERPHUNK CITY 1" : id == CityMapId ? "CITY" : id == IceMapId ? "ICE HILL" : id == WideMapId ? "FOUNDRY WIDE" : "COPPER FOUNDRY";
        public const string Pool = "-copper-foundry-v2";
        // Existing replays carry their own v1 map (destructible steel). Only the art is shared.
        const string V1Hash = "8ce6396464720aadcab2c9bff875275e2bfb81100f1bed299eedd8e999b4e699";
        public int ReplayArena(string hash)
        {
            if (hash == V1Hash || hash == ReplayJson.Hash(Read())) return MapId;
            if (wideBlueprint && hash == ReplayJson.Hash(Read(true))) return WideMapId;
            // The original village recording contains a plain road and no Santa.
            if (christmasBlueprint && (hash == "5088188401a9cdd63b459048b7a8948f34cee929a189df49f7b1eb495ac0d938"
                || hash == ReplayJson.Hash(ReadArena(ChristmasMapId)))) return ChristmasMapId;
            if (metroBlueprint && hash == ReplayJson.Hash(ReadArena(MetroMapId))) return MetroMapId;
            if (neonBlueprint && hash == ReplayJson.Hash(ReadArena(NeonMapId))) return NeonMapId;
            if (cityBlueprint && hash == ReplayJson.Hash(ReadArena(CityMapId))) return CityMapId;
            if (iceBlueprint && hash == ReplayJson.Hash(ReadArena(IceMapId))) return IceMapId;
            return 0;
        }
        public bool MatchesReplay(string hash) => ReplayArena(hash) != 0;
        public const string AssetPath = "Assets/BattleCities/Art/CopperFoundry/CopperFoundry.asset";
        public TextAsset blueprint, wideBlueprint, iceBlueprint;
        public TextAsset christmasBlueprint;
        public Texture2D yule;
        public Shader village;
        public Shader frost;
        public TextAsset metroBlueprint;
        public Shader metro;
        public TextAsset neonBlueprint;
        public Shader neon;
        public Texture2D nightMarket;
        public TextAsset cityBlueprint;
        public Shader canal;
        public Texture2D piazza;
        public Texture2D frostSheet, crystalRidge;
        public GameObject crossTie, plate, smelter, pourBay, exhaust;
        public Shader enamel, playerIcon;
        public Texture2D sheet, wear, hud, eagle;

        public MapData Read(bool wide=false) => ReadArena(wide ? WideMapId : MapId);

        public MapData ReadArena(int id)
        {
            if (!IsArena(id)) throw new ArgumentOutOfRangeException(nameof(id));
            var asset = id == ChristmasMapId ? christmasBlueprint : id == MetroMapId ? metroBlueprint : id == NeonMapId ? neonBlueprint : id == CityMapId ? cityBlueprint : id == IceMapId ? iceBlueprint : id == WideMapId ? wideBlueprint : blueprint;
            if (!asset) throw new InvalidOperationException("Missing " + Label(id) + " blueprint.");
            return JsonConvert.DeserializeObject<MapData>(asset.text);
        }

        public static int SelectArena(string url, BattleMode mode)
        {
            if (mode != BattleMode.TeamBattle || !DevelopmentOverlays.IsTestSite(url)) return 0;
            int selected = 0;
            foreach (var field in new Uri(url).Query.TrimStart('?').Split('&'))
            {
                var pair = field.Split(new[]{'='}, 2);
                if (Uri.UnescapeDataString(pair[0]) != "arena") continue;
                if (selected != 0 || pair.Length != 2) return 0;
                switch (Uri.UnescapeDataString(pair[1]))
                {
                    case "christmas-village": selected=ChristmasMapId; break;
                    case "cyberphunk-city-2": selected=MetroMapId; break;
                    case "cyberphunk-city-1": selected=NeonMapId; break;
                    case "city": selected=CityMapId; break;
                    case "ice-hill": selected=IceMapId; break;
                    case "copper-foundry": selected=MapId; break;
                    case "copper-foundry-wide": selected=WideMapId; break;
                    default: return 0;
                }
            }
            return selected;
        }

        public static int RequestedMap(BattleMode mode)
        {
#if UNITY_EDITOR
            if (mode != BattleMode.TeamBattle || !UnityEditor.SessionState.GetBool("CopperFoundry.Online",false)) return 0;
            return UnityEditor.SessionState.GetInt("CopperFoundry.Arena",MapId);
#else
            return Multiplayer.BattleLaunchOptions.HasModeFlag && Multiplayer.BattleLaunchOptions.Error == null
                && Multiplayer.BattleLaunchOptions.Mode == mode ? SelectArena(Application.absoluteURL, mode) : 0;
#endif
        }

        public static bool Compatible(int selected, BattleMode mode, int map) =>
            selected == 0 ? !IsArena(map) : IsArena(selected) && mode == BattleMode.TeamBattle && map == selected;
    }
}
#endif
