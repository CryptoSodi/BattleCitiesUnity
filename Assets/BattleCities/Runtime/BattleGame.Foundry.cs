#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using System;
using System.Collections.Generic;
using BattleCities.Core;
using UnityEngine;

namespace BattleCities
{
    public sealed partial class BattleGame
    {
        [HideInInspector] public CopperFoundryAssets copperFoundry;
        CopperFoundryAssets FoundryArt
        {
            get
            {
#if UNITY_EDITOR
                if (!copperFoundry) copperFoundry = UnityEditor.AssetDatabase.LoadAssetAtPath<CopperFoundryAssets>(CopperFoundryAssets.AssetPath);
#else
                if (!DevelopmentOverlays.IsTestSite(Application.absoluteURL)) throw new InvalidOperationException("Test site required.");
#endif
                if (!copperFoundry) throw new InvalidOperationException("Missing Copper Foundry test art.");
                return copperFoundry;
            }
        }

        ITestArenaView foundry;
        int loadingArena;
        public int TestArenaId { get; private set; }
        public bool IsMetroCity => TestArenaId == CopperFoundryAssets.MetroMapId;
        public bool IsNeonCity => TestArenaId == CopperFoundryAssets.NeonMapId || IsMetroCity;
        public bool IsCity => TestArenaId == CopperFoundryAssets.CityMapId;
        public bool IsChristmasVillage => TestArenaId == CopperFoundryAssets.ChristmasMapId;
        public bool IsIceHill => TestArenaId == CopperFoundryAssets.IceMapId;
        public bool IsFoundry => foundry != null;
        public bool IsWideFoundry => TestArenaId == CopperFoundryAssets.WideMapId;
#if UNITY_EDITOR
        bool UsesFoundryPerimeter => IsFoundry || HasDraftDeck;
#else
        bool UsesFoundryPerimeter => IsFoundry;
#endif
        bool loadingFoundry => loadingArena != 0;
        void LoadFoundry(int arena)
        {
            loadingArena = arena;
            try { LoadStageMap(1, FoundryArt.ReadArena(arena)); }
            finally { loadingArena = 0; }
        }

        void SelectFoundryPresentation(MapData map)
        {
            foundry?.Dispose();
            foundry = null;
            hud.ResetFoundry();
            hud.FoundryTouch = false;
#if UNITY_EDITOR
            FoundryPractice = FoundryOverview = false;
#endif
            TestArenaId = loadingArena;
            if (!loadingFoundry && replayLoadingData?.mode == "2v2" && DevelopmentOverlays.Visible)
                TestArenaId = FoundryArt.ReplayArena(replayLoadingData.levelHash);
            if (TestArenaId == 0) return;
            terrainSurfaces.Clear();
            if ((IsMetroCity || Simulation.HasSleigh) && !IsReplaying && (!IsOnline || NetworkMatch.Object.HasStateAuthority))
                Simulation.SetReplaySeed(unchecked((uint)Guid.NewGuid().GetHashCode()) | 1u);
            if (IsNeonCity) foundry = new NeonCityView(stageRoot, Simulation, FoundryArt, weather, particleMaterial, map);
            else if (IsCity) foundry = new CityView(stageRoot, Simulation, FoundryArt, weather, map);
            else if (IsIceHill || IsChristmasVillage) foundry = new IceHillView(stageRoot, Simulation, FoundryArt, weather, particleMaterial, map, IsChristmasVillage);
            else foundry = new FoundryView(stageRoot, Simulation, FoundryArt, weather, particleMaterial, map);
            hud.BeginFoundry(FoundryArt);
            hud.FoundryTouch = HasTouchControls || RuntimePlatformInfo.UsesTouchGameplay;
        }

#if UNITY_EDITOR
        public bool FoundryPractice { get; private set; }
        public bool FoundryOverview;
        readonly Dictionary<int,Command> practiceInput = new Dictionary<int,Command>(4);
        // Local Play Mode only. Uses the real four-slot simulation and no session, fuel or rewards.
        public void PracticeFoundry(bool overview,bool wide=false) =>
            PracticeArena(overview, wide ? CopperFoundryAssets.WideMapId : CopperFoundryAssets.MapId);

        public void PracticeArena(bool overview,int arena)
        {
            if (IsOnline || tvReplay || LevelEditor.LevelEditorPlaytest.IsActive) return;
            LoadFoundry(arena);
            Simulation.ConfigureMultiplayer(BattleMode.TeamBattle, teamReinforcements: true);
            for (int i = 0; i < 4; i++) Simulation.SetParticipant(i, true);
            Simulation.BeginMatch();
            FoundryPractice = true;
            FoundryOverview = overview;
            Multiplayer.BattleSession.Instance?.Lobby?.Hide();
            paused = overview;
            UpdateCamera(1);
            // A paused overview receives no presentation delta to turn the north pair.
            if (overview) SyncActors(1);
        }

        void StepPractice(Command command)
        {
            ApplyPendingReplayEvents();
            practiceInput[0] = command;
            Simulation.StepMultiplayer(practiceInput);
        }
#endif
    }
}
#endif
