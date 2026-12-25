using BattleCities.Multiplayer;
using UnityEngine.EventSystems;
using Phase = BattleCities.UI.MatchmakingScreen.Phase;

namespace BattleCities.UI
{
    public sealed partial class MainMenuScene
    {
        MatchmakingScreen matchmaking;
        public bool IsMatchmaking => matchmaking != null && matchmaking.Visible;

        private async void FindPlayers()
        {
            var session = BattleSession.Instance;
            if (!session || session.MenuMatchmaking || session.Busy || session.Online) return;
            session.SelectedMode = preBattle.SelectedMode;
            SetBattleLoading(true);
            if (preBattle.IsOpen) preBattle.Close(false);
            matchmaking ??= new MatchmakingScreen(mainFrame, theme, playStyles, session.SelectedMode, CancelSearch, FindPlayers);
            matchmaking.Show(this);
            SetHeroVisible(false, false);
            SetTankSelectorBackdrop(true);
            RefreshLayout();
            if (await session.FindMenuMatch(() =>
            {
                UpdateMatchmaking(); // Lock the Cancel button before requesting Fuel.
                return preBattle.ConfirmMatchFuel();
            }) || !this) return;
            if (!string.IsNullOrEmpty(preBattle.MatchFuelError))
            {
                CloseMatchmaking();
                ShowDialog("FUEL NOT CONFIRMED", preBattle.MatchFuelError);
            }
            else if (session && session.CancellingSearch) CloseMatchmaking();
            else matchmaking.Render(Phase.Failed, 0, -1);
        }

        private void UpdateMatchmaking()
        {
            var session = BattleSession.Instance;
            if (!session || !session.MenuMatchmaking) return;
            var match = session.Match;
            bool seated = match && match.Object && match.Object.IsValid && match.LocalSlot >= 0;
            var phase = session.CancellingSearch ? Phase.Cancelling : session.EnteringArena ? Phase.Entering :
                seated ? Phase.Searching : Phase.Connecting;
            matchmaking.RenderRoom(phase, seated ? match.SeatMask : 0, seated ? match.LocalSlot : -1,
                seated ? match.PilotMask : 0, seated ? match.PilotSeed : 0);
        }

        private void CancelSearch()
        {
            if (!IsMatchmaking) return;
            if (matchmaking.State == Phase.Failed) CloseMatchmaking();
            else if (BattleSession.Instance) BattleSession.Instance.CancelMenuMatch();
        }

        private void CloseMatchmaking()
        {
            matchmaking.Hide();
            SetBattleLoading(false);
            RefreshLayout();
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(competeButton.gameObject);
        }
    }
}
