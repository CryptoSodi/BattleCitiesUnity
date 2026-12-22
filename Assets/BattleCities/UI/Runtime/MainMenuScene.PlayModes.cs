using BattleCities.Core;
using BattleCities.Multiplayer;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BattleCities.UI
{
    public sealed partial class MainMenuScene
    {
        private Button soloButton, competeButton;
        private readonly ArcadeTextStyles playStyles = new ArcadeTextStyles();
        public Button CompeteButton => competeButton;

        private void EnsurePlayModes()
        {
            if (!Application.isPlaying || soloButton || !startRect) return;

            // Retain the authored Start rectangle as the layout anchor on every platform.
            // Its original artwork includes the word START and cannot be relabelled.
            var art = RemoteGameArt.Load<PreBattleArt>("PreBattleArt");
            var profile = RemoteGameArt.Load<PlayerProfileArt>("PlayerProfileArt");
            var tank = theme.NavigationIcons != null && theme.NavigationIcons.Length > 0 ? theme.NavigationIcons[0] : null;
            var swords = profile && profile.matches ? profile.matches : theme.TrophyIcon;
            var visual = startRect.GetComponent<MenuButtonVisual>();
            if (visual) visual.enabled = false;
            startButton.enabled = false;
            startRect.GetComponent<Image>().enabled = false;
            foreach (Transform child in startRect) child.gameObject.SetActive(false);

            soloButton = CreatePlayButton("SOLO", tank, art, 0f, .48f, StartSolo);
            competeButton = CreatePlayButton("COMPETE", swords, art, .52f, 1f, StartCompete);
            if (EventSystem.current && EventSystem.current.firstSelectedGameObject == startButton.gameObject)
                EventSystem.current.firstSelectedGameObject = soloButton.gameObject;
        }

        private Button CreatePlayButton(string title, Sprite icon, PreBattleArt art, float left, float right,
            UnityEngine.Events.UnityAction action)
        {
            RectTransform Child(Transform parent, string name, float x, float y, float w, float h)
            {
                var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
                rect.gameObject.layer = parent.gameObject.layer;
                rect.SetParent(parent, false);
                rect.anchorMin = new Vector2(x, y);
                rect.anchorMax = new Vector2(x + w, y + h);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                return rect;
            }

            var panel = Child(startRect, title, left, 0, right - left, 1);
            var plate = panel.gameObject.AddComponent<Image>();
            plate.type = Image.Type.Sliced;
            var button = panel.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(action);
            if (icon)
            {
                var picture = Child(panel, "Icon", .045f, .13f, .24f, .76f).gameObject.AddComponent<Image>();
                picture.sprite = icon;
                picture.preserveAspect = true;
                picture.raycastTarget = false;
            }
            float inset = icon ? .29f : .055f;
            var caption = Child(panel, "Caption", inset, .065f, .945f - inset, .89f)
                .gameObject.AddComponent<TextMeshProUGUI>();
            caption.text = title;
            caption.font = ArcadeTextStyles.HeadingSdf;
            caption.alignment = TextAlignmentOptions.Center;
            caption.textWrappingMode = TextWrappingModes.NoWrap;
            caption.fontSizeMin = 12;
            caption.fontSize = caption.fontSizeMax = 46;
            caption.enableAutoSizing = true;
            caption.raycastTarget = false;
            panel.gameObject.AddComponent<MenuActionVisual>().Configure(
                art && art.tankCostButton ? art.tankCostButton : theme.BlueFrame,
                art && art.tankCostButtonSelected ? art.tankCostButtonSelected : theme.GoldPanel,
                art ? art.tankCostButtonLocked : null, caption, playStyles);
            return button;
        }

        private void OnDestroy() => playStyles.Dispose();

        private void StartSolo() => OpenBattle(BattleMode.Offline, StartButton);

        private void StartCompete()
        {
            // Explicit links and test launchers pin their multiplayer mode in BattleSession.
            var mode = BattleLaunchOptions.HasModeFlag ? BattleLaunchOptions.Mode : BattleMode.TeamBattle;
            if (mode == BattleMode.Offline && BattleLaunchOptions.Error == null)
            {
                ShowDialog("OFFLINE MODE", "Relaunch without the offline option to play Compete.");
                return;
            }
            OpenBattle(mode, competeButton);
        }

        private void SetBattleLoading(bool value)
        {
            loading = value;
            StartButton.interactable = !value;
            if (competeButton) competeButton.interactable = !value;
        }
    }
}
