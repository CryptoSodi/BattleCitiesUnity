using System;
using BattleCities.Core;
using BattleCities.Multiplayer;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BattleCities.UI
{
    // All state is supplied by the room. Empty seats never stand in for players.
    internal sealed class MatchmakingScreen
    {
        internal enum Phase { Connecting, Searching, Entering, Cancelling, Failed }

        readonly RectTransform root, body, footer;
        readonly Image header, titleIcon;
        readonly TMP_Text title, clock, heading, count, hint, cancelText;
        readonly Image[] progress = new Image[4];
        readonly Seat[] seats = new Seat[4];
        readonly Button cancel, retry;
        readonly MenuTheme theme;
        readonly PreBattleArt panels;
        readonly BattleResultsArt results;
        readonly ArcadeTextStyles styles;
        readonly bool pair;
        readonly string objective;
        int lastPilots, lastSeed;
        int firstOpen, lastSecond = -1, lastMask = -1, lastLocal = -1;
        float since;
        public Phase State { get; private set; }
        public bool Visible => root && root.gameObject.activeSelf;

        sealed class Seat
        {
            public Image Portrait, Badge;
            public TMP_Text Role, Status, Question;
        }

        public MatchmakingScreen(RectTransform parent, MenuTheme theme, ArcadeTextStyles styles, BattleMode mode,
            UnityEngine.Events.UnityAction onCancel, UnityEngine.Events.UnityAction onRetry)
        {
            this.theme = theme;
            this.styles = styles;
            panels = RemoteGameArt.Load<PreBattleArt>("PreBattleArt");
            results = RemoteGameArt.Load<BattleResultsArt>("BattleResultsArt");
            var profile = RemoteGameArt.Load<PlayerProfileArt>("PlayerProfileArt");
            pair = BattleModeRules.PlayerLimit(mode) == 2;
            bool coop = mode == BattleMode.Coop;
            objective = coop ? "Protect your eagle together." : BattleModeRules.IsFlagMode(mode)
                ? "Capture three flags to win." : "Defend your eagle. Destroy the rival base.";
            root = Rect(parent, "Matchmaking", 0, 0, 1, 1);
            // Keep the TV, navigation and leaderboard visible. The queue owns input until cancelled.
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 100;
            root.gameObject.AddComponent<GraphicRaycaster>();
            var blocker = Panel(root, "Input blocker", null, -5, -5, 11, 11);
            blocker.color = Color.clear;
            blocker.raycastTarget = true;
            header = Panel(root, "Title plate", panels.tankTitlePanel, 0, 0, 1, 1);
            header.pixelsPerUnitMultiplier = 4;
            titleIcon = Icon(header.transform, "Battle", profile ? profile.matches : theme.TrophyIcon, 0, 0, 1, 1);
            title = Label(header.transform, "Title", mode == BattleMode.TeamBattle ? "2V2 BATTLE" : BattleModeRules.Label(mode),
                0, 0, 1, 1, TvTitleHeaderLayout.TextSize, ArcadeTextTreatment.Gold, TextAlignmentOptions.MidlineLeft);
            Icon(header.transform, "Timer", theme.TimerIcon, .81f, .15f, .055f, .70f);
            clock = Label(header.transform, "Elapsed", "00:00", .87f, .08f, .105f, .84f, 30, ArcadeTextTreatment.WhiteButton);

            body = Rect(root, "Teams", 0, 0, 1, 1);
            heading = Label(body, "Search status", "", .03f,.012f,.94f,.133f,54,ArcadeTextTreatment.Gold);
            count = Label(body, "Player count", "", .04f,.144f,.92f,.079f,30,ArcadeTextTreatment.WhiteButton);
            int capacity = pair ? 2 : 4;
            for (int i = 0; i < capacity; i++)
            {
                float segment = .48f / capacity;
                progress[i] = Panel(body,"Seat "+i,theme.Rounded,.26f+i*segment,.238f,segment-.006f,.017f);
            }

            for (int column = 0; column < 2; column++)
            {
                bool left = column == 0;
                var team = Rect(body, left ? "Home" : "Away", left ? .018f : .572f, .291f, .41f, .68f);
                var banner = Panel(team,"Banner",panels.tankTitlePanel,0,0,1,.188f);
                banner.pixelsPerUnitMultiplier = 4;
                string name = pair ? (left ? "YOU" : coop ? "TEAMMATE" : "RIVAL") : left ? "YOUR TEAM" : "RIVALS";
                Label(banner.transform,"Name",name,.06f,.06f,.88f,.88f,34,ArcadeTextTreatment.Gold);
                int rows = pair ? 1 : 2;
                for(int row=0;row<rows;row++)
                {
                    var card = Panel(team, "Player "+row, theme.CreamPanel, 0, .205f + row*.405f, 1, pair ? .79f : .39f);
                    card.pixelsPerUnitMultiplier = 2;
                    var seat = new Seat();
                    seats[column*rows+row] = seat;
                    var face = Rect(card.transform, "Avatar", .045f, .11f, .322f, .78f);
                    seat.Portrait = Icon(face, "Commander", null, 0,0,1,1);
                    seat.Badge = Panel(face, "Empty", theme.Rounded, 0,0,1,1);
                    seat.Badge.color = new Color32(14,50,87,255);
                    seat.Question = Label(face, "Open seat", "?", 0,0,1,1,64,ArcadeTextTreatment.WhiteButton);
                    seat.Role = Label(card.transform, "Role", "", .40f,.14f,.57f,.41f,41,ArcadeTextTreatment.PrizeAmount,TextAlignmentOptions.MidlineLeft);
                    seat.Status = Label(card.transform, "State", "", .40f,.50f,.57f,.33f,31,ArcadeTextTreatment.PrizeAmount,TextAlignmentOptions.MidlineLeft);
                }
            }
            Icon(body,"Emblem",coop ? theme.NavigationIcons[1] : titleIcon.sprite,.436f,.489f,.128f,.2f);
            Label(body,"Versus",coop ? "+" : "VS", .43f,.683f,.14f,.14f,54,ArcadeTextTreatment.Gold);

            var bar = Panel(root, "Status", panels.statusPanel,0,0,1,1);
            TvStatusFooterLayout.ApplySkin(bar, panels.statusPanel);
            footer = bar.rectTransform;
            Icon(footer,"Eagle",theme.NavigationIcons[1],.02f,.088f,.07f,.824f);
            hint = Label(footer,"Objective",objective,.102f,.07f,.636f,.86f,29,ArcadeTextTreatment.PrizeAmount,TextAlignmentOptions.MidlineLeft);
            retry = Action(footer,"RETRY",onRetry);
            cancel = Action(footer,"CANCEL",onCancel);
            cancelText = cancel.GetComponentInChildren<TMP_Text>();
            TvStatusFooterLayout.PlaceAction(cancel.image.rectTransform);
            retry.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
        }

        public void Show(MainMenuScene menu)
        {
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            Layout(menu);
            since = Time.unscaledTime;
            lastSecond = lastMask = -1;
            Render(Phase.Connecting, 0, -1);
            Focus(cancel);
        }

        public void Layout(MainMenuScene menu)
        {
            menu.FitPreBattleScreen(root);
            var top = new TvTitleHeaderLayout(root);
            top.PlaceTitle(header.rectTransform,titleIcon.rectTransform,title.rectTransform,true);
            var bottom = new TvStatusFooterLayout(root);
            bottom.Place(footer);
            MainMenuScene.Place(body,4,top.Height+6,root.rect.width-8,root.rect.height-top.Height-bottom.Height-12);
            foreach (var segment in progress)
                if (segment && segment.sprite && segment.sprite.border.x > 0)
                    TvTitleHeaderLayout.FitSkin(segment, segment.rectTransform.rect.height, .46f);
            foreach(var seat in seats)
            {
                if(seat == null)continue;
                var face=(RectTransform)seat.Portrait.transform.parent;
                float side=Mathf.Min(face.rect.width,face.rect.height);
                foreach(var image in new[]{seat.Portrait,seat.Badge})
                {
                    var rt=image.rectTransform;
                    rt.anchorMin=rt.anchorMax=new Vector2(.5f,.5f);
                    rt.sizeDelta=Vector2.one*side;
                    rt.anchoredPosition=Vector2.zero;
                }
            }
        }

        internal static string ReadyText(int ready, int capacity, int pilots)
        {
            int cpu = 0;
            for (int slot = 0; slot < capacity; slot++)
                if ((pilots & (1 << slot)) != 0) cpu++;
            string summary = $"{ready} / {capacity} READY";
            return cpu == 0 ? summary : $"{summary}  ({cpu} CPU)";
        }

        public void Render(Phase phase, int mask, int local) => RenderRoom(phase, mask, local, 0, 0);

        public void RenderRoom(Phase phase, int mask, int local, int pilots, int seed)
        {
            int seconds = Mathf.FloorToInt(Time.unscaledTime-since);
            if (seconds != lastSecond && (phase == Phase.Searching || phase == Phase.Connecting))
            {
                clock.text = $"{seconds/60:00}:{seconds%60:00}";
                lastSecond = seconds;
            }
            if (lastMask == mask && lastLocal == local && State == phase && lastPilots == pilots && lastSeed == seed)
            {
                if ((phase == Phase.Searching || phase == Phase.Connecting) && firstOpen < progress.Length && progress[firstOpen])
                    progress[firstOpen].color = Color.Lerp(new Color32(30,93,163,255), new Color32(57,196,248,255),
                        .5f - .5f * Mathf.Cos((Time.unscaledTime - since) * 4f));
                return;
            }
            State = phase;
            lastMask = mask;
            lastPilots = pilots;
            lastSeed = seed;
            lastLocal = local;
            bool error = phase == Phase.Failed;
            bool locked = phase == Phase.Entering || phase == Phase.Cancelling;
            heading.text = error ? "CONNECTION LOST" : phase == Phase.Entering ? "MATCH FOUND" :
                phase == Phase.Cancelling ? "LEAVING QUEUE" : phase == Phase.Connecting ? "CONNECTING" : "FINDING PLAYERS";
            int ready = 0, capacity = pair ? 2 : 4;
            for(int i=0;i<capacity;i++)
            {
                // Slots 0 and 2 defend one eagle. Slots 1 and 3 defend the other.
                int me = local < 0 ? 0 : local;
                int slot = pair ? me ^ i : me ^ ((i%2)*2 + i/2);
                bool occupied = (mask & (1<<slot)) != 0;
                if(occupied)ready++;
                var seat=seats[i];
                seat.Portrait.enabled=occupied;
                seat.Portrait.sprite=results && results.portraits != null && slot < results.portraits.Length && results.portraits[slot]
                    ? results.portraits[slot] : theme.NavigationIcons[0];
                seat.Badge.enabled=seat.Question.enabled=!occupied;
                seat.Role.text = pair ? (i == 0 ? "PLAYER 1" : "PLAYER 2") :
                    i == 0 ? "YOU" : i == 1 ? "TEAMMATE" : "RIVAL " + (i-1);
                seat.Status.text = occupied && (pilots & (1 << slot)) != 0 ? BattleNetworkMatch.Callsign(seed, slot) : occupied ? "READY" : error ? "OFFLINE" : i == 0 ? "JOINING" : "SEARCHING";
                seat.Status.color = occupied ? new Color32(0,116,63,255) : new Color32(73,94,119,255);
            }
            firstOpen = ready;
            for (int i = 0; i < capacity; i++)
                progress[i].color = i < ready ? new Color32(255,207,43,255) : new Color32(30,93,163,255);
            count.text = error ? "Check your connection and try again." : ReadyText(ready, capacity, pilots & mask);
            hint.text = error ? "Loadout saved" :
                phase == Phase.Entering ? "Preparing the arena..." : objective;
            retry.gameObject.SetActive(error);
            cancel.interactable=!locked;
            cancelText.text=error?"BACK":locked?"PLEASE WAIT":"CANCEL";
            cancel.GetComponent<MenuActionVisual>().Refresh();
            cancel.navigation = new Navigation { mode=Navigation.Mode.Explicit,selectOnLeft=error ? retry : cancel, selectOnRight=error ? retry : cancel };
            retry.navigation = new Navigation { mode=Navigation.Mode.Explicit,selectOnRight=cancel,selectOnLeft=cancel };
            if(error)Focus(retry);
        }

        public void KeepFocus() => Psg1UiNavigation.KeepFocus(root,State==Phase.Failed?retry:cancel);
        public void Hide() => root.gameObject.SetActive(false);
        static void Focus(Button button)
        {
            if(EventSystem.current)EventSystem.current.SetSelectedGameObject(button.gameObject);
        }

        Button Action(RectTransform parent,string name,UnityEngine.Events.UnityAction action)
        {
            var image = Panel(parent,name,panels.tankCostButton,.53f,.11f,.22f,.78f);
            image.raycastTarget=true;
            var button=image.gameObject.AddComponent<Button>();
            button.targetGraphic=image;
            button.transition=Selectable.Transition.None;
            button.onClick.AddListener(action);
            var label=Label(image.transform,"Caption",name,.03f,.045f,.94f,.91f,32,ArcadeTextTreatment.PrizeAmount);
            image.gameObject.AddComponent<MenuActionVisual>().Configure(panels.tankCostButton,panels.tankCostButtonSelected,panels.tankCostButtonLocked,label,styles);
            return button;
        }

        static RectTransform Rect(Transform parent,string name,float x,float y,float width,float height)
        {
            var go=new GameObject(name,typeof(RectTransform));
            go.layer=parent.gameObject.layer;
            var rt=(RectTransform)go.transform;
            rt.SetParent(parent,false);
            rt.anchorMin=new Vector2(x,1-y-height);
            rt.anchorMax=new Vector2(x+width,1-y);
            rt.offsetMin=rt.offsetMax=Vector2.zero;
            return rt;
        }
        static Image Panel(Transform parent,string name,Sprite sprite,float x,float y,float width,float height)
        {
            var image=Rect(parent,name,x,y,width,height).gameObject.AddComponent<Image>();
            image.sprite=sprite;
            image.type=Image.Type.Sliced;
            image.raycastTarget=false;
            return image;
        }
        static Image Icon(Transform parent,string name,Sprite sprite,float x,float y,float width,float height)
        {
            var image=Panel(parent,name,sprite,x,y,width,height);
            image.type=Image.Type.Simple;
            image.preserveAspect=true;
            return image;
        }
        TMP_Text Label(Transform parent,string name,string value,float x,float y,float width,float height,float size,
            ArcadeTextTreatment treatment,TextAlignmentOptions alignment=TextAlignmentOptions.Center)
        {
            var label=Rect(parent,name,x,y,width,height).gameObject.AddComponent<TextMeshProUGUI>();
            label.text=value;
            label.font=ArcadeTextStyles.HeadingSdf;
            label.alignment=alignment;
            label.textWrappingMode=TextWrappingModes.NoWrap;
            label.fontSize=label.fontSizeMax=size;
            label.fontSizeMin=10;
            label.enableAutoSizing=true;
            label.raycastTarget=false;
            styles.Apply(label,treatment);
            return label;
        }
    }
}
