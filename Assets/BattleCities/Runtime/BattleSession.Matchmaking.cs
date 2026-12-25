using System;
using System.Threading.Tasks;
using BattleCities.Core;
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BattleCities.Multiplayer
{
    public sealed partial class BattleSession
    {
        public bool MenuMatchmaking { get; private set; }
        public bool EnteringArena { get; private set; }
        public bool CancellingSearch { get; private set; }
        private bool lostRoom;
        private bool interrupted;

        internal bool TakeInterruptedMatch()
        {
            bool pending = interrupted;
            interrupted = false;
            return pending;
        }
#if UNITY_EDITOR
        // Exercise the menu lifecycle against an offline runner without joining a public queue.
        public Func<Task> EditorMatchConnector { get; set; }
#endif

        public void CancelMenuMatch()
        {
            if (!MenuMatchmaking || EnteringArena || CancellingSearch) return;
            CancellingSearch = true;
            CancelConnection();
        }

        // The same runner owns the queue and the battle. Never reconnect to a
        // different room when leaving the menu, or recreate a paid deployment.
        public async Task<bool> FindMenuMatch(Func<Task<bool>> confirmFuel)
        {
            if (Busy || Online || MenuMatchmaking) return false;
            MenuMatchmaking = true;
            lostRoom = CancellingSearch = false;
            bool started = false;
            try
            {
#if UNITY_EDITOR
                await (EditorMatchConnector ?? QuickMatch)();
#else
                await QuickMatch();
#endif
                float seatDeadline = Time.realtimeSinceStartup + 35f;
                while (this && Online && !lostRoom && !CancellingSearch)
                {
                    bool seated = Match && Match.Object && Match.Object.IsValid && Match.Mode == SelectedMode && Match.LocalSlot >= 0;
                    if (seated) seatDeadline = Time.realtimeSinceStartup + 35f;
                    else if (Time.realtimeSinceStartup >= seatDeadline) break;
                    if (seated && Match.OccupiedCount >= Match.RequiredPlayers)
                    {
                        // Only commit the deployment once the room is full and no longer cancellable.
                        EnteringArena = true;
                        var room = Match;
                        if (!await confirmFuel() || !this || !Online || lostRoom || !room || Match != room ||
                            !room.Object || !room.Object.IsValid || room.LocalSlot < 0 || room.Mode != SelectedMode ||
                            room.OccupiedCount < room.RequiredPlayers) break;
                        var load = SceneManager.LoadSceneAsync("BattleCity");
                        while (this && !load.isDone) await Task.Yield();

                        // All peers must deliver real tank input before the authority
                        // starts. A missing peer during loading must not leave a frozen board.
                        float deadline = Time.realtimeSinceStartup + 35f;
                        while (this && Online && Match && Match.Object && Match.Object.IsValid && !lostRoom)
                        {
                            if (Match.Game && Match.Started)
                            {
                                started = true;
                                BattleFuelReceipt.MarkStarted(BattlePreparation.ApiUrl, BattlePreparation.OwnerId, BattlePreparation.FuelRequestId);
                                return true;
                            }
                            if (Time.realtimeSinceStartup >= deadline || Match.OccupiedCount < Match.RequiredPlayers) break;
                            await Task.Yield();
                        }
                        break;
                    }
                    await Task.Yield();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Matchmaking interrupted: " + e.Message);
            }
            finally
            {
                try
                {
                    if (this && !started)
                    {
                        QuickMatching = false;
                        try { await ShutdownRunner(); }
                        catch (Exception e) { Debug.LogWarning("Room cleanup: " + e.Message); }
                        if (this && EnteringArena && SceneManager.GetActiveScene().name == "BattleCity")
                        {
                            interrupted = true;
                            await SceneManager.LoadSceneAsync("MainMenu");
                        }
                    }
                }
                finally { MenuMatchmaking = EnteringArena = false; }
            }
            return false;
        }

        // Fusion creates separate root objects for the match and its terrain and
        // recovery chunks. Move each to the runner's persistent scene on spawn.
        internal void KeepQueueObject(NetworkRunner runner, GameObject root)
        {
            if (MenuMatchmaking && Runner == runner) runner.MakeDontDestroyOnLoad(root);
        }
    }
}
