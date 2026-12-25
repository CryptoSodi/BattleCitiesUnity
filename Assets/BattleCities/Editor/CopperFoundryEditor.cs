using BattleCities.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BattleCities
{
    // No Resources entry, scene edit or production dependency. Only dedicated WebGL
    // test builds keying off the project symbol receive the serialized art pack.
    public sealed class CopperFoundryEditor : IProcessSceneWithReport
    {
        public int callbackOrder => 500;
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || report.summary.platform != BuildTarget.WebGL || scene.name != "BattleCity") return;
            if (!System.Array.Exists(PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.WebGL).Split(';'),
                    d => d == "BATTLE_COPPER_TEST")) return;
            var art = AssetDatabase.LoadAssetAtPath<CopperFoundryAssets>(CopperFoundryAssets.AssetPath);
            if (!art || !art.blueprint || !art.wideBlueprint || !art.iceBlueprint || !art.frost || !art.frostSheet || !art.crystalRidge ||
                !art.cityBlueprint || !art.canal || !art.piazza ||
                !art.metroBlueprint || !art.metro || !art.neonBlueprint || !art.neon || !art.nightMarket) throw new BuildFailedException("Copper Foundry kit is missing.");
            foreach (var root in scene.GetRootGameObjects())
                foreach (var game in root.GetComponentsInChildren<BattleGame>(true)) game.copperFoundry = art;
        }

        const string Path = "Battle Cities/Copper Foundry/";
        const string Launch = CopperFoundryAssets.EditorLaunchKey;
        const string Online = "CopperFoundry.Online";
        const string Prior = "CopperFoundry.PreviousScene";
        [MenuItem(Path+"Play local 2v2")]
        static void Play() => Start("practice");
        [MenuItem(Path+"Inspect full board")]
        static void Overview() => Start("overview");
        [MenuItem(Path+"Open test room lobby")]
        static void Lobby() => Start("online");

        [MenuItem(Path+"Horizontal/Play local 2v2")]
        static void PlayWide() => Start("practice",CopperFoundryAssets.WideMapId);
        [MenuItem(Path+"Horizontal/Inspect full board")]
        static void InspectWide() => Start("overview",CopperFoundryAssets.WideMapId);
        [MenuItem(Path+"Horizontal/Open test room lobby")]
        static void LobbyWide() => Start("online",CopperFoundryAssets.WideMapId);

        const string Winter = "Battle Cities/Ice Hill/";
        [MenuItem(Winter+"Play local 2v2")]
        static void PlayIce() => Start("practice",CopperFoundryAssets.IceMapId);
        [MenuItem(Winter+"Inspect full board")]
        static void InspectIce() => Start("overview",CopperFoundryAssets.IceMapId);
        [MenuItem(Winter+"Open test room lobby")]
        static void LobbyIce() => Start("online",CopperFoundryAssets.IceMapId);

        const string Christmas = "Battle Cities/Christmas Village/";
        [MenuItem(Christmas+"Play local 2v2")]
        static void PlayChristmas() => Start("practice",CopperFoundryAssets.ChristmasMapId);
        [MenuItem(Christmas+"Inspect full board")]
        static void InspectChristmas() => Start("overview",CopperFoundryAssets.ChristmasMapId);
        [MenuItem(Christmas+"Open test room lobby")]
        static void LobbyChristmas() => Start("online",CopperFoundryAssets.ChristmasMapId);

        const string City = "Battle Cities/City/";
        [MenuItem(City+"Play local 2v2")]
        static void PlayCity() => Start("practice",CopperFoundryAssets.CityMapId);
        [MenuItem(City+"Inspect full board")]
        static void InspectCity() => Start("overview",CopperFoundryAssets.CityMapId);
        [MenuItem(City+"Open test room lobby")]
        static void LobbyCity() => Start("online",CopperFoundryAssets.CityMapId);

        const string Metro = "Battle Cities/Cyberphunk City 2/";
        [MenuItem(Metro+"Play local 2v2")]
        static void PlayMetro() => Start("practice",CopperFoundryAssets.MetroMapId);
        [MenuItem(Metro+"Inspect full board")]
        static void InspectMetro() => Start("overview",CopperFoundryAssets.MetroMapId);
        [MenuItem(Metro+"Open test room lobby")]
        static void LobbyMetro() => Start("online",CopperFoundryAssets.MetroMapId);

        const string Neon = "Battle Cities/Cyberphunk City 1/";
        [MenuItem(Neon+"Play local 2v2")]
        static void PlayNeon() => Start("practice",CopperFoundryAssets.NeonMapId);
        [MenuItem(Neon+"Inspect full board")]
        static void InspectNeon() => Start("overview",CopperFoundryAssets.NeonMapId);
        [MenuItem(Neon+"Open test room lobby")]
        static void LobbyNeon() => Start("online",CopperFoundryAssets.NeonMapId);

        const string Arena = "CopperFoundry.Arena";
        static void Start(string mode,int arena=CopperFoundryAssets.MapId)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                var game = Object.FindAnyObjectByType<BattleGame>();
                if (mode!="online" && game && game.FoundryPractice) game.PracticeArena(mode=="overview",arena);
                else Debug.LogWarning("Stop Play Mode before switching sessions.");
                return;
            }
            SessionState.SetString(Prior,AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            SessionState.SetString(Launch,mode);
            SessionState.SetInt(Arena,arena);
            EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/BattleCities/Scenes/BattleCity.unity");
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Register()
        {
            EditorApplication.playModeStateChanged-=Changed;
            EditorApplication.playModeStateChanged+=Changed;
        }

        static void Changed(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(Online);
                SessionState.EraseInt(Arena);
                if (SessionState.GetString(Launch,"")!="")
                {
                    string old=SessionState.GetString(Prior,"");
                    EditorSceneManager.playModeStartScene=string.IsNullOrEmpty(old)?null:AssetDatabase.LoadAssetAtPath<SceneAsset>(old);
                    SessionState.EraseString(Prior); SessionState.EraseString(Launch);
                }
            }
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            var mode=SessionState.GetString(Launch,"");
            if (mode=="") return;
            var game=Object.FindAnyObjectByType<BattleGame>();
            if (mode=="online")
            {
                SessionState.SetBool(Online,true);
                var session=Multiplayer.BattleSession.Instance;
                session.SelectedMode=BattleMode.TeamBattle;
                game.Paused=true;
                EditorApplication.delayCall+=()=>{if(session)session.Lobby.Show();};
            }
            else game.PracticeArena(mode=="overview",SessionState.GetInt(Arena,CopperFoundryAssets.MapId));
        }
    }
}
