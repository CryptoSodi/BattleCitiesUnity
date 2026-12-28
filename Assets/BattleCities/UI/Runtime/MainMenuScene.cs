using System;
using System.Collections.Generic;
using System.Globalization;
using BattleCities.Core;
using BattleCities.Multiplayer;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Screen = UnityEngine.Device.Screen;

namespace BattleCities.UI
{
    public enum MainMenuPlatform { Auto, Web, Psg1, Android, AndroidLandscape }


    [Serializable]
    public sealed class MainMenuLayoutSettings
    {
        [Header("Canvas and Header")]
        public Vector2 referenceResolution = new Vector2(1600, 1067);
        [Min(0)] public float outerPadding = 16;
        [Min(1)] public float headerHeight = 94;
        [Range(.2f, 1f)] public float headerWidthRatio = .65f;
        [Min(0)] public float headerToBodyGap = 12;

        [Header("Desktop Columns")]
        [Range(.15f, .6f)] public float leaderboardWidthRatio = .32f;
        [Min(0)] public float howItWorksHeight = 126;
        [Min(0)] public float desktopBottomSpacing = 32;
        [Min(0)] public float desktopColumnGap = 12;

        [Header("Compact Navigation")]
        [Range(.2f, 1f)] public float navigationWidthRatio = 1;
        [Min(0)] public float navigationSidePadding = 10;
        [Min(0)] public float navigationButtonGap = 4;
        [Min(0)] public float navigationVerticalPadding = 10;
        [Min(0)] public float controllerLegendHeight;
        [Min(0)] public float controllerLegendAutoHideSeconds;
        [Min(0)] public float navigationToLegendGap;
        [Min(0)] public float mainToNavigationGap = 12;
        [Min(0)] public float controllerLegendSideInset = 16;
        [Min(0)] public float portraitHowItWorksHeight = 200;
        [Min(0)] public float portraitHowToNavigationGap = 12;
        [Min(0)] public float mainToPortraitHowGap = 12;

        [Header("TV")]
        [Min(0)] public float tvFrameInset = 12;
        [Min(0)] public float contentInset = 28;

        [Header("Hero, Logo and Start")]
        [Range(.1f, 1f)] public float startWidthRatio = .58f;
        [Min(1)] public float startMaxWidth = 560;
        [Tooltip("Additional pixel offset for the Start button. Positive Y moves it downward.")]
        public Vector2 startButtonOffset;
        [Range(.05f, .8f)] public float logoHeightFromWidthRatio = .3066667f;
        [Range(.05f, .9f)] public float logoMaxHeroHeightRatio = .4f;
        [Min(0)] public float heroBlockSpacing = 16;
        [Range(0, 1)] public float heroTopFactor = .45f;
        [Range(0, .2f)] public float heroDownRatio = .03f;
        [Min(0)] public float heroDownMin = 8;
        [Min(0)] public float heroDownMax = 16;
        [Range(0, .2f)] public float logoStartGapRatio = .054f;
        [Min(0)] public float logoStartGapMin = 14;
        [Min(0)] public float logoStartGapMax = 24;

        [Header("Menu Labels")]
        [Range(0, 1)] public float menuLabelBottom = .09f;
        [Range(0, 1)] public float menuLabelTop = .27f;
        [Min(1)] public int menuLabelMinSize = 19;
        [Min(1)] public int menuLabelMaxSize = 29;

        public static MainMenuLayoutSettings Web()
        {
            return new MainMenuLayoutSettings();
        }

        public static MainMenuLayoutSettings Psg1()
        {
            return new MainMenuLayoutSettings
            {
                referenceResolution = new Vector2(1240, 1080),
                headerWidthRatio = 1208f / 1240f,
                headerToBodyGap = 4,
                navigationWidthRatio = .60f,
                navigationSidePadding = 10,
                navigationButtonGap = 4,
                navigationVerticalPadding = 10,
                controllerLegendHeight = 48,
                controllerLegendAutoHideSeconds = 30,
                navigationToLegendGap = 4,
                mainToNavigationGap = 20,
                controllerLegendSideInset = 34,
                portraitHowItWorksHeight = 0,
                startMaxWidth = 440,
                startButtonOffset = new Vector2(0,12),
                menuLabelBottom = .12f,
                menuLabelTop = .30f,
                menuLabelMinSize = 16,
                menuLabelMaxSize = 22
            };
        }

        public static MainMenuLayoutSettings Android()
        {
            return new MainMenuLayoutSettings
            {
                referenceResolution = new Vector2(940, 1672),
                outerPadding = 18,
                headerHeight = 112,
                headerWidthRatio = 904f / 940f,
                headerToBodyGap = 12,
                navigationWidthRatio = 1,
                navigationSidePadding = 10,
                navigationButtonGap = 4,
                navigationVerticalPadding = 10,
                controllerLegendHeight = 0,
                navigationToLegendGap = 0,
                mainToNavigationGap = 12,
                controllerLegendSideInset = 18,
                portraitHowItWorksHeight = 200,
                portraitHowToNavigationGap = 12,
                mainToPortraitHowGap = 12,
                startMaxWidth = 560,
            };
        }

        public static MainMenuLayoutSettings AndroidLandscape()
        {
            return new MainMenuLayoutSettings
            {
                referenceResolution = new Vector2(1871, 841),
                outerPadding = 12,
                headerHeight = 80,
                headerToBodyGap = 6,
                navigationWidthRatio = .64f,
                navigationSidePadding = 10,
                navigationButtonGap = 4,
                navigationVerticalPadding = 10,
                mainToNavigationGap = 8,
                portraitHowItWorksHeight = 0,
                startMaxWidth = 400,
            };
        }
    }

    /// <summary>Shared live UI with platform composition; art and labels are independent assets.</summary>
    [ExecuteAlways]
    public sealed partial class MainMenuScene : MonoBehaviour
    {
        [SerializeField] private MainMenuPlatform platform = MainMenuPlatform.Auto;
        [SerializeField] private string gameplayScene = "BattleCity";
        [SerializeField] private string quartersScene, shopScene, socialsScene;
        [SerializeField] private MenuTheme theme;

        [Header("Automatic Layout Defaults (used to initialize new platform layouts)")]
        [SerializeField] private MainMenuLayoutSettings webLayout = MainMenuLayoutSettings.Web();
        [SerializeField] private MainMenuLayoutSettings psg1Layout = MainMenuLayoutSettings.Psg1();
        [SerializeField] private MainMenuLayoutSettings androidLayout = MainMenuLayoutSettings.Android();
        [SerializeField] private MainMenuLayoutSettings androidLandscapeLayout = MainMenuLayoutSettings.AndroidLandscape();
        [SerializeField] private RectTransform safeArea, content, statusBar, mainFrame, hero, navigation, leaderboard, howItWorks, controls;
        [SerializeField] private RectTransform logo, startRect, modal;
        [SerializeField] private Button startButton, settingsButton, closeButton;
        [SerializeField] private Button[] tabs;
        [SerializeField] private Text playerLabel, scoreLabel, highScoreLabel, modalTitle, modalBody, leaderboardMessage, leaderboardDetail;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private InputSystemUIInputModule inputModule;
        [SerializeField] private MainMenuApiClient apiClient;
        private Canvas canvas;
        private Vector2 lastSize;
        private float lastWebPixelRatio=1;
        private Rect lastSafeArea;
        private MainMenuPlatform lastPlatform = (MainMenuPlatform)(-1);
        private bool lastControllerNavigation;
        private Selectable[] psg1MenuWithSettings;
        private readonly GameObject[] psg1PageFocus = new GameObject[5];
        private GameObject psg1PreviousSelection;
        private InputActionAsset liveInput;
        private InputAction cancel;
        private readonly List<InputActionReference> inputReferences = new List<InputActionReference>();
        private GameObject previousSelection;
        private Button walletLoginButton;
        private bool loading;
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void BattleCitiesSetCherryChatHomeVisible(int visible);
        private bool cherryChatHomeVisible;
#endif
        private float controllerLegendHideAt = -1;
        private bool controllerLegendHidden;
        private string[] rows = Array.Empty<string>();
        private Text roundLabel, roundHeading, rankingAvailability, rankingTitle, matchesColumn, rankingFooter, rankingFooterSubtitle;
        private RectTransform scoresPanel;
        private GameObject emptyTrophy;
        private MainMenuApiClient.RoundSnapshot roundSnapshot;
        private DateTimeOffset roundEndsAt;
        private bool hasRoundEnd;
        private float nextRoundUpdate;
        public MainMenuPlatform Platform { get => platform; set { platform = value; RefreshLayout(); } }
        public Button StartButton => soloButton ? soloButton : startButton;
        public Button[] Tabs => tabs;
        public bool IsModalOpen => modal && modal.gameObject.activeSelf;
        public RectTransform Content => content;

        public void SetHeroVisible(bool visible,bool animateTv=true)
        {
            if(logo)logo.gameObject.SetActive(visible);
            if(startRect)startRect.gameObject.SetActive(visible);
            if(homeFuelIndicator)homeFuelIndicator.gameObject.SetActive(visible);
            if(statusBar && (lastPlatform==MainMenuPlatform.Psg1 || lastPlatform==MainMenuPlatform.AndroidLandscape))
                statusBar.gameObject.SetActive(visible);
            if(controls && lastPlatform==MainMenuPlatform.Psg1)
                controls.gameObject.SetActive(visible && !controllerLegendHidden && !ResponsiveWebLayout.IsBrowserSurface);
            if(howItWorks && (lastPlatform==MainMenuPlatform.Psg1 || lastPlatform==MainMenuPlatform.AndroidLandscape))
                howItWorks.gameObject.SetActive(visible && (lastPlatform==MainMenuPlatform.AndroidLandscape || controllerLegendHidden || ResponsiveWebLayout.IsBrowserSurface));
            SetAndroidTvVisible(!visible,animateTv);
        }

        public void Configure(MenuTheme skin, RectTransform safe, RectTransform root, RectTransform header, RectTransform frame,
            RectTransform battlefield, RectTransform nav, RectTransform board, RectTransform info, RectTransform hints,
            RectTransform brand, RectTransform play, RectTransform dialog, Button start, Button settings,
            Button close, Button[] buttons, Text player, Text score, Text highScore, Text title, Text body, Text boardMessage, Text boardDetail,
            InputActionAsset actions, InputSystemUIInputModule module)
        {
            theme=skin;safeArea=safe;content=root;statusBar=header;mainFrame=frame;hero=battlefield;navigation=nav;
            leaderboard=board;howItWorks=info;controls=hints;logo=brand;startRect=play;modal=dialog;
            startButton=start;settingsButton=settings;closeButton=close;tabs=buttons;
            playerLabel=player;scoreLabel=score;highScoreLabel=highScore;modalTitle=title;modalBody=body;
            leaderboardMessage=boardMessage;leaderboardDetail=boardDetail;inputActions=actions;inputModule=module;
            canvas=GetComponent<Canvas>();
        }
        // A saved Editor preview must not become the player's launch page.
        private void ResetStartupView()
        {
            if(mainFrame)foreach(string page in new[]{"Pre-battle screens","Shop screen","Ranking screen","Operations screen","Settings screen","Player profile screen"})
            {
                var screen=mainFrame.Find(page);if(screen)screen.gameObject.SetActive(false);
            }
            if(modal)modal.gameObject.SetActive(false);
            profileReturnScreen=settingsReturnScreen=null;
            SetHeroVisible(true,false);
        }
#if UNITY_EDITOR
        // With both domain and scene reload disabled, Unity retains the active
        // preview objects and may not run Awake again on the next Play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ResetRetainedEditorStartupView()
        {
            foreach(var menu in FindObjectsByType<MainMenuScene>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                menu.ResetStartupView();
        }
#endif
        private void Awake()
        {
            canvas=GetComponent<Canvas>();
            if(Application.isPlaying){ResetStartupView();EnsureApiClient();}
        }
        public MainMenuLayoutSettings WebLayout => webLayout;
        public MainMenuLayoutSettings Psg1Layout => psg1Layout;
        public MainMenuLayoutSettings AndroidLayout => androidLayout;
        public MainMenuLayoutSettings AndroidLandscapeLayout => androidLandscapeLayout;

        private MainMenuLayoutSettings GetLayout(MainMenuPlatform target)
        {
            if(target==MainMenuPlatform.Psg1)return psg1Layout ?? (psg1Layout=MainMenuLayoutSettings.Psg1());
            if(target==MainMenuPlatform.Android)return androidLayout ?? (androidLayout=MainMenuLayoutSettings.Android());
            if(target==MainMenuPlatform.AndroidLandscape)return androidLandscapeLayout ?? (androidLandscapeLayout=MainMenuLayoutSettings.AndroidLandscape());
            return webLayout ?? (webLayout=MainMenuLayoutSettings.Web());
        }

        private void OnValidate()
        {
            lastSize=new Vector2(-1,-1);
            lastPlatform=(MainMenuPlatform)(-1);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall-=RefreshLayoutAfterValidation;
            UnityEditor.EditorApplication.delayCall+=RefreshLayoutAfterValidation;
#endif
        }

#if UNITY_EDITOR
        private void RefreshLayoutAfterValidation()
        {
            UnityEditor.EditorApplication.delayCall-=RefreshLayoutAfterValidation;
            if(this && !Application.isPlaying && isActiveAndEnabled && content && safeArea)RefreshLayout();
        }
#endif

        private void ResetControllerLegendTimer()
        {
            controllerLegendHidden=false;
            float delay=GetLayout(MainMenuPlatform.Psg1).controllerLegendAutoHideSeconds;
            controllerLegendHideAt=delay>0?Time.unscaledTime+delay:-1;
        }

        public void SetControllerLegendVisible(bool visible)
        {
            controllerLegendHidden=!visible;
            if(visible)ResetControllerLegendTimer();
            RefreshLayout();
        }

        private void OnEnable()
        {
            if (!Application.isPlaying) return;
            instructionsPageElapsed = 0f;
            SetInstructionsPage(false);
            EnsureApiClient();
            if(mainFrame && mainFrame.Find("Pre-battle screens"))
            {
                EnsurePreBattle();
                if(preBattle.IsOpen)preBattle.Open();
            }
            if(mainFrame && mainFrame.Find("Shop screen"))EnsureShop();
            if(mainFrame && mainFrame.Find("Ranking screen"))EnsureRanking();
            if(mainFrame && mainFrame.Find("Operations screen"))EnsureOperations();
            if(mainFrame && mainFrame.Find("Settings screen"))EnsureSettings();
            if(mainFrame && mainFrame.Find("Player profile screen"))EnsurePlayerProfile();
            SetPlayer(PlayerPrefs.GetString("battlecities.playerName","COMMANDER"), PlayerPrefs.GetInt("battlecities.lastScore",0), PlayerPrefs.GetInt("battlecities.highScore",0));
            BindApiClient();
            if(IsPlayerProfileOpen)profileScreen.Resume();
            ResetControllerLegendTimer();
            if(!inputActions){RefreshLayout();return;}
            liveInput=Instantiate(inputActions);
            RefreshLayout();
        }
        private void Start()
        {
            if (!Application.isPlaying) return;
            RefreshLayout();
            var session = BattleSession.Instance;
            if (session && session.TakeInterruptedMatch())
            {
                if (EventSystem.current) EventSystem.current.SetSelectedGameObject(competeButton.gameObject);
                ShowDialog("MATCH INTERRUPTED", "The room closed before the battle started. Choose Compete to try again.");
                return;
            }
            if(BattlePreparation.TryTakeRestart(out int restartTier,out int restartStage))
            {EnsureApiClient();EnsurePreBattle();preBattle.OpenRestart(restartTier,restartStage);return;}
            if (AdminReplayLaunch.Take(out var adminReplay, out var replayPlayer))
            {
                try
                {
                    OpenPlayerProfile(ProfileLinks.ValidPlayerId(replayPlayer) ? replayPlayer : "ply-replay-viewer");
                    profileScreen.ShowReplay(adminReplay);
                }
                catch (Exception error)
                {
                    Debug.LogWarning("Admin replay could not be opened: " + error.Message);
                    ShowDialog("REPLAY UNAVAILABLE", "This recording could not be opened. Please try again.");
                }
                return;
            }
            string incomingProfile=ProfileLinks.IncomingPlayer();
            if(!string.IsNullOrEmpty(incomingProfile))OpenPlayerProfile(incomingProfile);
            else if(IsPlayerProfileOpen){EnsurePlayerProfile();profileScreen.Resume();}
            else if(IsSettingsOpen){EnsureSettings();settingsScreen.Open();}
            else if(preBattle && preBattle.IsOpen)preBattle.Open();
            else if(IsShopOpen){EnsureShop();shop.Open();}
            else if(IsRankingOpen){EnsureRanking();rankingScreen.Open();}
            else if(IsOperationsOpen){EnsureOperations();operations.Resume();}
            else if (EventSystem.current) EventSystem.current.SetSelectedGameObject(StartButton.gameObject);
        }
        private void OnDisable()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if(cherryChatHomeVisible) { BattleCitiesSetCherryChatHomeVisible(0); cherryChatHomeVisible=false; }
#endif
            SetInstructionsPage(false);
            ResetFuelRefill();
            ReleasePaperBackdropMaterials();
            if(androidTvReveal!=null){StopCoroutine(androidTvReveal);androidTvReveal=null;}
            androidTvVisible=false;
            var tvGroup=mainFrame?mainFrame.GetComponent<CanvasGroup>():null;
            if(tvGroup)tvGroup.alpha=1f;
            UnbindApiClient();
            if (cancel != null) cancel.performed -= OnCancel;
            cancel=null;
            if (liveInput) { liveInput.Disable(); Destroy(liveInput); liveInput=null; }
            ClearInputReferences();
        }
        private void Update()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            var cherryLobby=BattleCities.Multiplayer.BattleSession.Instance?.Lobby;
            bool showCherryChat=Application.isPlaying&&!loading&&!IsModalOpen&&!IsTvScreenOpen&&!(cherryLobby&&cherryLobby.Visible);
            if(showCherryChat!=cherryChatHomeVisible) { cherryChatHomeVisible=showCherryChat; BattleCitiesSetCherryChatHomeVisible(showCherryChat?1:0); }
#endif
            if(Application.isPlaying && IsMatchmaking)UpdateMatchmaking();
            if(Application.isPlaying)UpdatePsg1MenuShortcuts();
            if(Application.isPlaying)UpdateFuelRefill();
            if (Application.isPlaying) UpdateInstructionsPage(Time.unscaledDeltaTime);
            if (Application.isPlaying && Time.unscaledTime >= nextRoundUpdate)
            {
                nextRoundUpdate = Time.unscaledTime + 1;
                UpdateRoundCountdown();
            }
            if (!content || !safeArea) return;
            var size=new Vector2(Screen.width,Screen.height);
            var resolved=Resolve(new Vector2(Screen.safeArea.width,Screen.safeArea.height));
            if(Application.isPlaying&&resolved==MainMenuPlatform.Psg1&&!ResponsiveWebLayout.IsBrowserSurface&&psgLegendArtRevision!=ScreenUpdates.Revision)ConfigurePsg1MenuLegend();
            if(Application.isPlaying && resolved==MainMenuPlatform.Psg1 && !ResponsiveWebLayout.IsBrowserSurface && !controllerLegendHidden && controllerLegendHideAt>=0)
            {
                if(controls && controls.TryGetComponent<CanvasGroup>(out var legendGroup))
                    legendGroup.alpha=Mathf.Clamp01((controllerLegendHideAt-Time.unscaledTime)/.4f);
                if(Time.unscaledTime>=controllerLegendHideAt)
                {
                    controllerLegendHidden=true;
                    RefreshLayout();
                }
            }
            float webPixelRatio=RuntimePlatformInfo.IsWeb?BattleHudLayout.BrowserPixelRatio:1;
            if(size!=lastSize || Screen.safeArea!=lastSafeArea || resolved!=lastPlatform || lastControllerNavigation!=RuntimePlatformInfo.UsesControllerNavigation || !Mathf.Approximately(webPixelRatio,lastWebPixelRatio)) RefreshLayout();
        }
        public MainMenuPlatform Resolve(Vector2 size)
        {
            if(Application.isPlaying && RuntimePlatformInfo.IsAndroid)
                return RuntimePlatformInfo.IsPsg1 ? MainMenuPlatform.Psg1 : MainMenuPlatform.AndroidLandscape;
            if(platform!=MainMenuPlatform.Auto)
                return platform==MainMenuPlatform.Android && size.x>size.y ? MainMenuPlatform.AndroidLandscape : platform;
            if(RuntimePlatformInfo.IsPsg1)return MainMenuPlatform.Psg1;
            if(RuntimePlatformInfo.Current==GameRuntimePlatform.Android)
                return size.x>size.y ? MainMenuPlatform.AndroidLandscape : MainMenuPlatform.Android;
            if(RuntimePlatformInfo.IsWeb){float ratio=Mathf.Max(1,BattleHudLayout.BrowserPixelRatio);return ResponsiveWebLayout.ForViewport(size.x/ratio,size.y/ratio);}
            if(size.x/Mathf.Max(1,size.y)<.8f)return MainMenuPlatform.Android;
            return MainMenuPlatform.Web;
        }
        public void RefreshLayout()
        {
            if(!content || !safeArea)return;
            RemoteScreenView.Bind("home",content);
            if(!canvas)canvas=GetComponent<Canvas>();
            lastSize=new Vector2(Screen.width,Screen.height);lastSafeArea=Screen.safeArea;
            lastWebPixelRatio=RuntimePlatformInfo.IsWeb?BattleHudLayout.BrowserPixelRatio:1;
            var safe=lastSafeArea;
            safeArea.anchorMin=new Vector2(safe.xMin/Mathf.Max(1,Screen.width),safe.yMin/Mathf.Max(1,Screen.height));
            safeArea.anchorMax=new Vector2(safe.xMax/Mathf.Max(1,Screen.width),safe.yMax/Mathf.Max(1,Screen.height));
            safeArea.offsetMin=safeArea.offsetMax=Vector2.zero;
            Canvas.ForceUpdateCanvases();
            ApplyLayout(Resolve(new Vector2(safe.width,safe.height)),safeArea.rect.size);
        }
        /// <summary>Also used by the editor preview and layout checks at exact platform resolutions.</summary>
        public void ApplyLayout(MainMenuPlatform target, Vector2 available)
        {
            if(target==MainMenuPlatform.Android && available.x>available.y)
                target=MainMenuPlatform.AndroidLandscape;
            EnsurePlayModes();
            ConfigureWebHeaderActions(target==MainMenuPlatform.Web||target==MainMenuPlatform.Psg1||ResponsiveWebLayout.IsBrowserSurface);
            if(editLayoutInScene && !generatingLayout)
            {
                ApplyAuthoredLayout(target,available);
                ApplyArenaBackdrop(target,available);
                ApplyMenuPresentation();
                return;
            }
            bool psg=target==MainMenuPlatform.Psg1;
            bool portrait=target==MainMenuPlatform.Android && available.y>available.x;
            bool compact=psg || target==MainMenuPlatform.Android || target==MainMenuPlatform.AndroidLandscape;
            var layout=GetLayout(target);
            bool hideControllerLegend=psg && (controllerLegendHidden || ResponsiveWebLayout.IsBrowserSurface);
            Vector2 reference=layout.referenceResolution;
            float scale=Mathf.Min(available.x/reference.x,available.y/reference.y);
            if(scale<=0)return;
            content.anchorMin=content.anchorMax=new Vector2(.5f,.5f);content.pivot=new Vector2(.5f,.5f);
            content.anchoredPosition=Vector2.zero;content.localScale=Vector3.one*scale;
            content.sizeDelta=available/scale;
            float w=content.sizeDelta.x,h=content.sizeDelta.y;
            float pad=layout.outerPadding,headerHeight=layout.headerHeight;
            float headerWidth=w*layout.headerWidthRatio;
            Place(statusBar,(w-headerWidth)/2,pad,headerWidth,headerHeight);
            LayoutHeaderCards();
            float bodyY=pad+headerHeight+layout.headerToBodyGap;
            float compactGap=layout.navigationButtonGap,compactSide=layout.navigationSidePadding,compactVertical=layout.navigationVerticalPadding;
            if(!compact)
            {
                float boardW=w*layout.leaderboardWidthRatio,footH=layout.howItWorksHeight;
                float bodyH=h-bodyY-footH-layout.desktopBottomSpacing;
                float navH=bodyH;
                float navW=((navH-2*compactVertical-4*compactGap)/5)*NavigationAspect+2*compactSide;
                Place(navigation,pad,bodyY,navW,navH);
                Place(mainFrame,pad+navW+layout.desktopColumnGap,bodyY,w-boardW-navW-4*pad,bodyH);
                Place(leaderboard,w-pad-boardW,bodyY,boardW,h-bodyY-pad);
                float leftColumnWidth=mainFrame.anchoredPosition.x+mainFrame.sizeDelta.x-pad;
                Place(howItWorks,pad,h-pad-footH,leftColumnWidth,footH);
            }
            else if(psg)
            {
                float hintsH=hideControllerLegend?0:layout.controllerLegendHeight;
                float hintsGap=hideControllerLegend?0:layout.navigationToLegendGap;
                float bodyH=h-bodyY-pad-hintsH-hintsGap;
                float buttonH=(bodyH-2*compactVertical-4*compactGap)/tabs.Length;
                float navW=buttonH*NavigationAspect+2*compactSide;
                Place(navigation,pad,bodyY,navW,bodyH);
                Place(mainFrame,pad+navW+layout.mainToNavigationGap,bodyY,w-2*pad-navW-layout.mainToNavigationGap,bodyH);
                float controlsInset=layout.controllerLegendSideInset;
                Place(controls,controlsInset,h-pad-hintsH,w-2*controlsInset,hintsH);
            }
            else
            {
                float availableNavW=w-2*pad;
                float navW=availableNavW*layout.navigationWidthRatio;
                float navButtonW=(navW-compactSide*2-compactGap*4)/5;
                float navH=navButtonW/NavigationAspect+compactVertical*2,hintsH=hideControllerLegend?0:layout.controllerLegendHeight,howH=portrait?layout.portraitHowItWorksHeight:0;
                float navControlsGap=hideControllerLegend?0:layout.navigationToLegendGap;
                float navY=h-pad-navH-hintsH-navControlsGap;
                Place(navigation,(w-navW)*.5f,navY,navW,navH);
                float mainBottom=navY-layout.mainToNavigationGap;
                if(portrait){Place(howItWorks,pad,navY-howH-layout.portraitHowToNavigationGap,w-2*pad,howH);mainBottom=navY-howH-layout.portraitHowToNavigationGap-layout.mainToPortraitHowGap;}
                Place(mainFrame,pad,bodyY,w-2*pad,mainBottom-bodyY);
                float controlsInset=layout.controllerLegendSideInset;
                Place(controls,controlsInset,h-pad-hintsH,w-2*controlsInset,hintsH);
            }
            leaderboard.gameObject.SetActive(!compact);howItWorks.gameObject.SetActive(!compact||portrait);controls.gameObject.SetActive(psg&&!hideControllerLegend);
            float fw=mainFrame.sizeDelta.x,fh=mainFrame.sizeDelta.y;
            float tvInset=layout.tvFrameInset,contentInset=layout.contentInset;
            float innerW=fw-contentInset*2,innerH=fh-contentInset*2;
            var television=(RectTransform)mainFrame.Find("TV Frame");
            if(television!=null)Place(television,tvInset,tvInset,fw-tvInset*2,fh-tvInset*2);
            var televisionViewport=(RectTransform)mainFrame.Find("TV Background Viewport");
            if(televisionViewport!=null)Place(televisionViewport,contentInset,contentInset,innerW,innerH);
            var televisionBackground=televisionViewport!=null?televisionViewport.Find("TV Background") as RectTransform:null;
            if(televisionBackground!=null)
            {
                var backgroundImage=televisionBackground.GetComponent<UnityEngine.UI.Image>();
                var platformBackground=psg&&theme&&theme.PsgBattlefield?theme.PsgBattlefield:theme?theme.Battlefield:null;
                if(backgroundImage&&platformBackground)backgroundImage.sprite=platformBackground;
                float backgroundAspect=backgroundImage.sprite?backgroundImage.sprite.rect.width/backgroundImage.sprite.rect.height:1;
                float viewportAspect=innerW/innerH;
                televisionBackground.anchorMin=televisionBackground.anchorMax=televisionBackground.pivot=new Vector2(.5f,.5f);
                televisionBackground.anchoredPosition=Vector2.zero;
                televisionBackground.sizeDelta=backgroundAspect>viewportAspect
                    ?new Vector2(innerH*backgroundAspect,innerH)
                    :new Vector2(innerW,innerW/backgroundAspect);
            }
            Place(hero,contentInset,contentInset,innerW,innerH);
            float hw=hero.sizeDelta.x,hh=hero.sizeDelta.y;
            float startW=Mathf.Min(hw*layout.startWidthRatio,layout.startMaxWidth);
            var startSprite=startRect.GetComponent<UnityEngine.UI.Image>().sprite;
            float startAspect=startSprite?startSprite.rect.width/startSprite.rect.height:1400f/335f;
            float startH=startW/startAspect;
            float logoH=Mathf.Min(hw*layout.logoHeightFromWidthRatio,Mathf.Max(40,hh*layout.logoMaxHeroHeightRatio));
            float logoW=logoH*1.5f;
            float blockH=logoH+startH+layout.heroBlockSpacing;
            float top=Mathf.Max(8,(hh-blockH)*layout.heroTopFactor);
            float heroDown=Mathf.Clamp(hh*layout.heroDownRatio,layout.heroDownMin,layout.heroDownMax);
            float heroGap=Mathf.Clamp(hh*layout.logoStartGapRatio,layout.logoStartGapMin,layout.logoStartGapMax);
            float logoVisualH=logoH*Mathf.Abs(logo.localScale.y);
            top+=heroDown;
            Place(logo,(hw-logoW*Mathf.Abs(logo.localScale.x))*.5f,top,logoW,logoH);
            Place(startRect,(hw-startW*Mathf.Abs(startRect.localScale.x))*.5f+layout.startButtonOffset.x,top+logoVisualH+heroGap+layout.startButtonOffset.y,startW,startH);
            for(int i=0;i<tabs.Length;i++)
            {
                float nw=navigation.sizeDelta.x,nh=navigation.sizeDelta.y;
                if(psg || !compact)
                {
                    float buttonH=(nh-2*compactVertical-4*compactGap)/tabs.Length;
                    Place((RectTransform)tabs[i].transform,compactSide,compactVertical+i*(buttonH+compactGap),nw-2*compactSide,buttonH);
                }
                else if(compact)
                {
                    float buttonW=(nw-compactSide*2-compactGap*4)/5;
                    Place((RectTransform)tabs[i].transform,compactSide+i*(buttonW+compactGap),compactVertical,buttonW,buttonW/NavigationAspect);
                }
                var tabLabel=tabs[i].GetComponentInChildren<UnityEngine.UI.Text>(true);
                if(tabLabel!=null)
                {
                    var labelRect=tabLabel.rectTransform;
                    labelRect.anchorMin=new Vector2(.06f,layout.menuLabelBottom);
                    labelRect.anchorMax=new Vector2(.94f,layout.menuLabelTop);
                    labelRect.offsetMin=labelRect.offsetMax=Vector2.zero;
                    tabLabel.resizeTextMinSize=layout.menuLabelMinSize;
                    tabLabel.resizeTextMaxSize=layout.menuLabelMaxSize;
                    tabLabel.transform.SetAsLastSibling();
                }
            }
            var modalPanel=(RectTransform)modal.Find("Dialog");
            float mw=Mathf.Min(w-70,720),mh=portrait?520:440;
            Place(modalPanel,(w-mw)/2,(h-mh)/2,mw,mh);
            ConfigureNavigation(compact);
            if(Application.isPlaying && (target!=lastPlatform || inputModule.actionsAsset!=liveInput || lastControllerNavigation!=RuntimePlatformInfo.UsesControllerNavigation))ConfigureInput(psg && !ResponsiveWebLayout.IsBrowserSurface);
            lastPlatform=target;
            ApplyArenaBackdrop(target,available);
            ApplyMenuPresentation();
        }
        private void ApplyMenuPresentation()
        {
            LayoutLeaderboardEdges();
            LayoutHomeRankCards();
            ArcadeTextStyles.ApplyGold(scoreLabel,theme?theme.HeadingFont:null);
            ArcadeTextStyles.ApplyGold(leaderboard?leaderboard.Find("Heading/Title")?.GetComponent<Text>():null,
                theme?theme.HeadingFont:null);
            ApplyPrizeAmountTextStyle(leaderboard?leaderboard.Find("Heading/Availability")?.GetComponent<Text>():null);
            ArcadeTextStyles.ApplyGold(leaderboard?leaderboard.Find("Footer/Label")?.GetComponent<Text>():null,
                theme?theme.HeadingFont:null);
            ApplyPrizeAmountTextStyle(leaderboard?leaderboard.Find("Footer/Subtitle")?.GetComponent<Text>():null);
            ArcadeTextStyles.ApplyWhiteLabels(transform,theme?theme.HeadingFont:null);
            var availability=leaderboard?leaderboard.Find("Heading/Availability")?.GetComponent<Text>():null;
            if(availability)availability.color=Color.white;
            // Saved scenes may still contain the old control; exclude it from every platform profile.
            var retry=leaderboard?leaderboard.Find("Scores/Retry"):null;
            if(retry)
            {
                retry.gameObject.SetActive(false);
                if(retry.TryGetComponent<Button>(out var button))
                {
                    button.interactable=false;
                    button.navigation=new Navigation { mode=Navigation.Mode.None };
                }
            }
            ScreenContent.BindAuthored(content,"home");
            ApplyNavigationTypography();
            RefreshNavigationState();
            LayoutWebFullscreen();
            if(IsMatchmaking)matchmaking.Layout(this);
        }
        // Navigation plates fill their slots; their reference composition is slightly wider than tall.
        private const float NavigationAspect=9f/8f;
        public static void Place(RectTransform rt,float x,float y,float width,float height)
        { rt.anchorMin=rt.anchorMax=new Vector2(0,1);rt.pivot=new Vector2(0,1);rt.anchoredPosition=new Vector2(x,-y);rt.sizeDelta=new Vector2(width,height); }
        private void LayoutHeaderCards()
        {
            float cell=statusBar.sizeDelta.x/3f;
            for(int i=0;i<3;i++)
            {
                var card=(RectTransform)statusBar.GetChild(i);
                var image=card.GetComponent<Image>();
                if(!image||!image.sprite)continue;
                float width=(cell-12)*(i==1?.8f:.86f);
                if(i==1)width=Mathf.Min(width,statusBar.sizeDelta.y*image.sprite.rect.width/image.sprite.rect.height);
                float height=statusBar.sizeDelta.y;
                image.preserveAspect=true;
                card.localScale=Vector3.one;
                Place(card,i*cell+(cell-width)/2,(statusBar.sizeDelta.y-height)/2,width,height);
            }
        }
        private static void Link(Button b,Selectable up,Selectable down,Selectable left,Selectable right)
        { if(b)b.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=up,selectOnDown=down,selectOnLeft=left,selectOnRight=right}; }
        private void ConfigureNavigation(bool compact)
        {
            var settings=ActiveSettingsButton;
            Link(StartButton,settings,tabs[0],tabs[0],competeButton?competeButton:tabs[4]);
            Link(competeButton,settings,tabs[0],StartButton,tabs[4]);
            Link(settings,compact?tabs[0]:null,StartButton,tabs[0],StartButton);
            for(int i=0;i<tabs.Length;i++)Link(tabs[i],compact?StartButton:(i==0?settings:tabs[i-1]),compact?StartButton:tabs[(i+1)%tabs.Length],compact?tabs[(i+tabs.Length-1)%tabs.Length]:StartButton,compact?tabs[(i+1)%tabs.Length]:StartButton);
            Link(closeButton,closeButton,closeButton,closeButton,closeButton);
        }
        private void ConfigureInput(bool psg)
        {
            if(!liveInput || !inputModule)return;
            lastControllerNavigation=RuntimePlatformInfo.UsesControllerNavigation;
            psg|=lastControllerNavigation;
            if(cancel!=null)cancel.performed-=OnCancel;
            // The UI module can enable its asset as soon as it is assigned.
            // Detach it while adding the keyboard and scroll bindings, especially
            // when scripts reload during Play mode.
            inputModule.actionsAsset=null;
            liveInput.Disable();
            var map=liveInput.FindActionMap(psg?"PSG1":"UI",true);
            if(psg)Psg1UiInput.BindKeyboard(map.FindAction("Navigate",true),map.FindAction("Submit",true),map.FindAction("Cancel",true));
            if(RuntimePlatformInfo.IsPsg1){
                // Space mirrors R1 in the PSG1 menu; Enter remains the submit key.
                var submit=map.FindAction("Submit",true);
                for(int i=0;i<submit.bindings.Count;i++)if(submit.bindings[i].path=="<Keyboard>/space")submit.ApplyBindingOverride(i,new InputBinding{overridePath=""});
            }
            var wheel=map.FindAction("ScrollWheel");
            if(wheel==null){wheel=map.AddAction("ScrollWheel",InputActionType.PassThrough,"<Mouse>/scroll");wheel.expectedControlType="Vector2";}
            inputModule.actionsAsset=liveInput;
            ClearInputReferences();
            inputModule.point=Reference(map.FindAction("Point"));
            inputModule.leftClick=Reference(map.FindAction("Click"));
            inputModule.scrollWheel=Reference(wheel);
            inputModule.move=Reference(map.FindAction("Navigate"));
            inputModule.submit=Reference(map.FindAction("Submit"));
            inputModule.cancel=null;
            cancel=map.FindAction("Cancel");cancel.performed+=OnCancel;
            inputModule.moveRepeatDelay=.35f;inputModule.moveRepeatRate=.13f;
            map.Enable();
        }
        private InputActionReference Reference(InputAction action)
        { var reference=InputActionReference.Create(action);inputReferences.Add(reference);return reference; }
        private void ClearInputReferences()
        { foreach(var reference in inputReferences)if(reference)Destroy(reference);inputReferences.Clear(); }
        private void OnCancel(InputAction.CallbackContext ctx) { Back(); }
        private void UpdatePsg1MenuShortcuts()
        {
            if(!RuntimePlatformInfo.IsPsg1||loading||!EventSystem.current||tabs==null||tabs.Length<5)return;
            var pad=Gamepad.current;var keyboard=Keyboard.current;
            var lobby=BattleCities.Multiplayer.BattleSession.Instance?.Lobby;
            if((lobby&&lobby.Visible)||IsReferralOpen||IsModalOpen||(IsPlayerProfileOpen&&profileScreen&&profileScreen.ReplayViewerOpen)||
               (IsShopOpen&&shop&&shop.HasBlockingNotice)||(IsRankingOpen&&rankingScreen&&rankingScreen.IsPickerOpen)||
               (IsOperationsOpen&&operations&&operations.IsLinkNoticeOpen)||(preBattle&&preBattle.IsOpen&&preBattle.BlocksMenuShortcuts))return;
            var selectedObject=EventSystem.current.currentSelectedGameObject;
            var textInput=selectedObject?selectedObject.GetComponent<TMPro.TMP_InputField>():null;
            var legacyInput=selectedObject?selectedObject.GetComponent<InputField>():null;
            bool typing=(textInput&&textInput.isFocused)||(legacyInput&&legacyInput.isFocused);
            if((pad!=null&&pad.selectButton.wasPressedThisFrame)||(!typing&&keyboard!=null&&keyboard.minusKey.wasPressedThisFrame)){if(!IsSettingsOpen)OpenSettings();return;}
            if((pad!=null&&pad.startButton.wasPressedThisFrame)||(!typing&&keyboard!=null&&keyboard.equalsKey.wasPressedThisFrame))
            {
                if(IsSettingsOpen)CloseSettings(true);
                if(!(preBattle&&preBattle.IsOpen))
                {
                    if(competeButton && selectedObject==competeButton.gameObject)StartCompete();
                    else if(soloButton && selectedObject==soloButton.gameObject)StartSolo();
                    else StartBattle();
                }
                return;
            }
            if((pad!=null&&pad.buttonNorth.wasPressedThisFrame)||(!typing&&keyboard!=null&&keyboard.xKey.wasPressedThisFrame)){if(!IsPlayerProfileOpen)OpenOwnProfile();return;}
            bool left=(pad!=null&&pad.leftShoulder.wasPressedThisFrame)||(!typing&&keyboard!=null&&keyboard.eKey.wasPressedThisFrame);
            bool right=(pad!=null&&pad.rightShoulder.wasPressedThisFrame)||(!typing&&keyboard!=null&&keyboard.spaceKey.wasPressedThisFrame);
            if(left==right)return;
            if(IsSettingsOpen)CloseSettings(true);
            int current=IsPlayerProfileOpen?profileNavigationIndex:IsOperationsOpen?(IsSocialsOpen?4:3):IsRankingOpen?2:IsShopOpen?1:0;
            var selected=EventSystem.current.currentSelectedGameObject;
            if(selected&&selected.transform.IsChildOf(mainFrame))psg1PageFocus[current]=selected;
            int next=(current+(left?-1:1)+tabs.Length)%tabs.Length;
            if(!tabs[next]||!tabs[next].interactable)return;
            tabs[next].onClick.Invoke();
            var prior=psg1PageFocus[next];
            var selectable=prior?prior.GetComponent<Selectable>():null;
            if(Psg1UiNavigation.Available(selectable)&&prior.transform.IsChildOf(mainFrame)){
                EventSystem.current.SetSelectedGameObject(prior);Psg1UiNavigation.Reveal(selectable);
            }
        }
        public void Back()
        {
            if(IsMatchmaking){CancelSearch();return;}
            // The lobby owns B while it is open, including its room-code keypad.
            if (BattleCities.Multiplayer.BattleSession.Instance && BattleCities.Multiplayer.BattleSession.Instance.Lobby.Visible) return;
            if(IsReferralOpen){referrals.Close();return;}
            if(IsModalOpen)
            {
                modal.gameObject.SetActive(false);
                modalNavigationPage=-1;
                RefreshNavigationState();
                SetHeroVisible(!IsTvScreenOpen);
                if(EventSystem.current)EventSystem.current.SetSelectedGameObject(previousSelection?previousSelection:StartButton.gameObject);
            }
            else if(IsPlayerProfileOpen){EnsurePlayerProfile();if(profileScreen.ReplayViewerOpen)profileScreen.CloseReplayViewer();else ClosePlayerProfile();}
            else if(IsSettingsOpen)CloseSettings();
            else if(IsRankingOpen){EnsureRanking();rankingScreen.Back();}
            else if(IsOperationsOpen){EnsureOperations();operations.Back();}
            else if(IsShopOpen){EnsureShop();shop.Back();}
            else if(preBattle && preBattle.IsOpen)preBattle.Back();
            else if(EventSystem.current)EventSystem.current.SetSelectedGameObject(StartButton.gameObject);
        }
        private void LateUpdate()
        {
            if (!Application.isPlaying || ((lastPlatform != MainMenuPlatform.Psg1||ResponsiveWebLayout.IsBrowserSurface)&&!RuntimePlatformInfo.UsesControllerNavigation) || !EventSystem.current) return;
            var lobby = BattleCities.Multiplayer.BattleSession.Instance ? BattleCities.Multiplayer.BattleSession.Instance.Lobby : null;
            if (lobby && lobby.Visible) {psg1PreviousSelection=null;return;}
            if(IsMatchmaking){matchmaking.KeepFocus();return;}
            if(IsReferralOpen){referrals.KeepControllerFocus();return;}
            RememberPsg1ReturnDirection();
            if (IsModalOpen) { Psg1UiNavigation.KeepFocus(modal, closeButton); return; }
            if (IsPlayerProfileOpen) { EnsurePlayerProfile();profileScreen.KeepControllerFocus();return; }
            if (IsSettingsOpen) { EnsureSettings();settingsScreen.KeepControllerFocus();return; }
            if (IsRankingOpen) { EnsureRanking();rankingScreen.KeepControllerFocus();return; }
            if (IsOperationsOpen) { EnsureOperations();operations.KeepControllerFocus();return; }
            if (IsShopOpen) { EnsureShop();shop.KeepControllerFocus();return; }
            if (preBattle && preBattle.IsOpen) { preBattle.KeepControllerFocus(); return; }
            var online = lobby ? lobby.OpenButton : null;
            if(lastPlatform==MainMenuPlatform.Psg1&&!ResponsiveWebLayout.IsBrowserSurface){
                if(psg1MenuWithSettings==null||psg1MenuWithSettings.Length!=tabs.Length+1)psg1MenuWithSettings=new Selectable[tabs.Length+1];
                Array.Copy(tabs,psg1MenuWithSettings,tabs.Length);psg1MenuWithSettings[tabs.Length]=ActiveSettingsButton;
                Psg1UiNavigation.Rows(new Selectable[] { webAvatarButton, walletLoginButton, online },new Selectable[] { StartButton, competeButton },psg1MenuWithSettings);
            }else Psg1UiNavigation.Rows(new Selectable[] { webAvatarButton, walletLoginButton, ActiveSettingsButton, fullscreenButton, online },
                new Selectable[] { StartButton, competeButton }, tabs);
            var selected = EventSystem.current.currentSelectedGameObject;
            // ONLINE belongs to the persistent multiplayer canvas, outside this menu's hierarchy.
            if (online && selected == online.gameObject && Psg1UiNavigation.Available(online))
                Psg1UiNavigation.KeepFocus(online.transform.parent, online);
            else Psg1UiNavigation.KeepFocus(content, StartButton);
        }
        private void RememberPsg1ReturnDirection()
        {
            var current=EventSystem.current.currentSelectedGameObject;
            var previous=psg1PreviousSelection;psg1PreviousSelection=current;
            if(!RuntimePlatformInfo.IsPsg1||!IsTvScreenOpen||!current||!previous||current==previous||!inputModule||!inputModule.move||inputModule.move.action==null)return;
            var from=previous.GetComponent<Selectable>();var to=current.GetComponent<Selectable>();
            if(!Psg1UiNavigation.Available(from)||!Psg1UiNavigation.Available(to)||!from.transform.IsChildOf(mainFrame)||!to.transform.IsChildOf(mainFrame))return;
            var direction=inputModule.move.action.ReadValue<Vector2>();if(direction.sqrMagnitude<.25f)return;
            var source=from.navigation;var destination=to.navigation;
            if(Mathf.Abs(direction.x)>Mathf.Abs(direction.y)){
                if(direction.x>0&&source.selectOnRight==to)destination.selectOnLeft=from;
                else if(direction.x<0&&source.selectOnLeft==to)destination.selectOnRight=from;
                else return;
            }else{
                if(direction.y>0&&source.selectOnUp==to)destination.selectOnDown=from;
                else if(direction.y<0&&source.selectOnDown==to)destination.selectOnUp=from;
                else return;
            }
            to.navigation=destination;
        }
        private PreBattleScreen preBattle;
        private void EnsurePreBattle()
        {
            if(!preBattle)preBattle=GetComponent<PreBattleScreen>();
            if(!preBattle)preBattle=gameObject.AddComponent<PreBattleScreen>();
            if(!preBattle.IsConfigured)
                preBattle.Configure(mainFrame,theme,apiClient,LaunchPreparedBattle,StartButton);
        }
        // Notifications and launch automation can still request a specific mode.
        public void StartBattle() => OpenBattle(BattleLaunchOptions.Mode,
            BattleLaunchOptions.Mode == BattleMode.Offline ? StartButton : competeButton);

        private void OpenBattle(BattleMode mode, Button returnTo)
        {
            if (loading || IsModalOpen || (preBattle && preBattle.IsOpen)) return;
            if (BattleLaunchOptions.Error != null) { ShowDialog("INVALID LAUNCH MODE", BattleLaunchOptions.Error); return; }
            if (Application.isPlaying && !Application.CanStreamedLevelBeLoaded(gameplayScene))
            {
                ShowDialog("BATTLE UNAVAILABLE", "The gameplay scene is not included in this build.");
                return;
            }
            var session = BattleSession.Instance;
            if (mode != BattleMode.Offline && (!session || !session.Lobby || session.Busy || session.Online))
            {
                ShowDialog("BATTLE UNAVAILABLE", "Multiplayer is not ready. Please try again.");
                return;
            }
            CloseSettingsForNavigation();
            CloseOperationsForNavigation();
            CloseRankingForNavigation();
            if(IsShopOpen){EnsureShop();shop.Close(false);}
            EnsureApiClient();
            EnsurePreBattle();
            preBattle.OpenForMode(mode, returnTo ? returnTo : StartButton);
        }

        private async void LaunchPreparedBattle()
        {
            if (loading) return;
            if (preBattle.SelectedMode == BattleMode.Offline)
            {
                SetBattleLoading(true);
                await SceneManager.LoadSceneAsync(gameplayScene);
                return;
            }
            var session = BattleSession.Instance;
            if (!session || !session.Lobby) { ShowDialog("BATTLE UNAVAILABLE", "The multiplayer session has not initialized."); return; }
            FindPlayers();
        }
        public void PlayTab()
        {
            CloseSettingsForNavigation();
            CloseOperationsForNavigation();
            CloseRankingForNavigation();
            if(IsShopOpen){EnsureShop();shop.Close(false);}
            if(preBattle&&preBattle.IsOpen)preBattle.Close(false);
            if(EventSystem.current)EventSystem.current.SetSelectedGameObject(StartButton.gameObject);
        }
        public void OpenQuarters() { OpenOperations(false); }
        public void OpenSocials() { OpenOperations(true); }
        private void OpenDestination(string scene,string title,int navigationPage)
        {
            if(!string.IsNullOrWhiteSpace(scene)&&Application.CanStreamedLevelBeLoaded(scene)){SceneManager.LoadSceneAsync(scene);return;}
            ShowDialog(title,"This page has not been converted to Unity yet.\n\nYour main menu is ready. Choose SOLO or COMPETE to enter a battle.",navigationPage);
        }
        public void ConnectWallet()
        {
            EnsureApiClient();
            if(apiClient)apiClient.ConnectWallet();
        }
        public void ContinueAsGuest()
        {
            EnsureApiClient();
            if(apiClient)apiClient.ContinueAsGuest();
        }
        private void ShowDialog(string title,string message,int navigationPage=-1)
        {
            previousSelection=EventSystem.current?EventSystem.current.currentSelectedGameObject:null;
            SetHeroVisible(false);
            modalTitle.text=title;modalBody.text=message;modal.gameObject.SetActive(true);modal.SetAsLastSibling();
            modalNavigationPage=navigationPage;
            RefreshNavigationState();
            if(EventSystem.current)EventSystem.current.SetSelectedGameObject(closeButton.gameObject);
        }
        private void EnsureApiClient()
        {
            if(apiClient)return;
            apiClient=GetComponent<MainMenuApiClient>();
            if(!apiClient)apiClient=gameObject.AddComponent<MainMenuApiClient>();
        }

        private void BindApiClient()
        {
            if(!apiClient)return;
            ResolveLeaderboardUi();
            BattleReplayService.ResultsChanged-=OnBattleResultsChanged;
            if(Application.isPlaying)BattleReplayService.ResultsChanged+=OnBattleResultsChanged;
            apiClient.PlayerLoaded-=OnApiPlayerLoaded;
            apiClient.RankingsLoaded-=OnApiRankingsLoaded;
            apiClient.RoundLoaded-=OnApiRoundLoaded;
            apiClient.StatusChanged-=OnApiStatusChanged;
            apiClient.PlayerLoaded+=OnApiPlayerLoaded;
            apiClient.RankingsLoaded+=OnApiRankingsLoaded;
            apiClient.RoundLoaded+=OnApiRoundLoaded;
            apiClient.StatusChanged+=OnApiStatusChanged;
            EnsureReferrals();
            if(playerLabel)
            {
                var walletTarget=playerLabel.transform.parent.gameObject;
                walletLoginButton=walletTarget.GetComponent<Button>();
                if(!walletLoginButton)walletLoginButton=walletTarget.AddComponent<Button>();
                walletLoginButton.transition=Selectable.Transition.None;
                walletLoginButton.onClick.RemoveListener(ConnectWallet);
                walletLoginButton.onClick.RemoveListener(OpenOwnProfile);
                walletLoginButton.onClick.AddListener(OpenOwnProfile);
            }
            if (apiClient.LastPlayer != null) OnApiPlayerLoaded(apiClient.LastPlayer);
            if (apiClient.LastRankings != null) OnApiRankingsLoaded(apiClient.LastRankings);
            if (apiClient.LastRound != null) OnApiRoundLoaded(apiClient.LastRound);
            apiClient.RefreshNow();
        }

        private void UnbindApiClient()
        {
            BattleReplayService.ResultsChanged-=OnBattleResultsChanged;
            if(!apiClient)return;
            apiClient.PlayerLoaded-=OnApiPlayerLoaded;
            apiClient.RankingsLoaded-=OnApiRankingsLoaded;
            apiClient.RoundLoaded-=OnApiRoundLoaded;
            apiClient.StatusChanged-=OnApiStatusChanged;
            if(walletLoginButton)walletLoginButton.onClick.RemoveListener(ConnectWallet);
            if(walletLoginButton)walletLoginButton.onClick.RemoveListener(OpenOwnProfile);
        }

        private void OnBattleResultsChanged()
        {
            if(!this||!apiClient||!Application.isPlaying)return;
            apiClient.RefreshAfterBattle();
            var ranking=GetComponent<RankingScreen>();if(ranking&&ranking.IsOpen)ranking.RefreshData();
        }

        private void OnApiPlayerLoaded(MainMenuApiClient.PlayerSnapshot player)
        {
            if(player==null)return;
            if(Application.isPlaying){EnsureReferrals();if(referrals)referrals.CheckPlayer(player);}
            if(Application.isPlaying)BattleReplayService.Instance.RetryPending();
            var lastScore=BattleScoreCache.Last(apiClient.BaseUrl,player.id);
            var highScore=player.highscorePrimary;
            PlayerPrefs.SetString("battlecities.playerName",player.displayName??"COMMANDER");
            PlayerPrefs.SetInt("battlecities.highScore",highScore);
            PlayerPrefs.Save();
            SetPlayer(player.displayName,lastScore,highScore);
            var commander=statusBar?statusBar.Find("Player/Readout"):null;
            if(commander)
            {
                var level=commander.Find("Value");
                if(level)level.GetComponent<Text>().text="LVL "+Mathf.Max(1,player.level);
                var progress=commander.Find("Progress/Fill");
                if(progress)progress.GetComponent<Image>().fillAmount=Mathf.Clamp01((float)player.levelPoints/Mathf.Max(1,player.levelPointsRequired));
            }
        }

        private void ResolveLeaderboardUi()
        {
            if (!leaderboard) return;
            roundLabel = leaderboard.Find("Round status/Label")?.GetComponent<Text>();
            roundHeading = leaderboard.Find("Round status/Heading")?.GetComponent<Text>();
            rankingAvailability = leaderboard.Find("Heading/Availability")?.GetComponent<Text>();
            rankingTitle = leaderboard.Find("Heading/Title")?.GetComponent<Text>();
            matchesColumn = leaderboard.Find("Columns/Reward")?.GetComponent<Text>();
            rankingFooter = leaderboard.Find("Footer/Label")?.GetComponent<Text>();
            rankingFooterSubtitle = leaderboard.Find("Footer/Subtitle")?.GetComponent<Text>();
            scoresPanel = leaderboard.Find("Scores") as RectTransform;
            emptyTrophy = leaderboard.Find("Scores/Empty state trophy")?.gameObject;
            if (rankingTitle) rankingTitle.text = "PLAYER RANKINGS";
            if (matchesColumn) matchesColumn.text = "MATCHES";
            if (rankingFooter) rankingFooter.text = "CYCLE STANDINGS";
            if (rankingFooterSubtitle)
            {
                rankingFooterSubtitle.resizeTextForBestFit = true;
                rankingFooterSubtitle.resizeTextMinSize = 15;
                rankingFooterSubtitle.resizeTextMaxSize = 21;
            }
            if (rankingAvailability) rankingAvailability.text = "LOADING RANKINGS";
            if (leaderboardMessage) leaderboardMessage.text = "LOADING RANKINGS";
            if (leaderboardDetail) leaderboardDetail.text = "Fetching live player standings.";
        }

        private void OnApiRankingsLoaded(MainMenuApiClient.RankingsSnapshot snapshot)
        {
            // Season standings are pass-gated. They must never replace the public cycle board.
        }

        private void RenderCycleRankings(MainMenuApiClient.RoundSnapshot snapshot)
        {
            var ranked = snapshot?.rows;
            var hasRows = ranked != null && ranked.Length > 0;
            if (rankingAvailability) rankingAvailability.text = snapshot == null ? "RANKINGS UNAVAILABLE" :
                "LIVE  •  CURRENT CYCLE";
            if (emptyTrophy)
            {
                emptyTrophy.SetActive(!hasRows);
                var shadow=emptyTrophy.transform.parent.Find(emptyTrophy.name+" ground shadow");
                if(shadow)shadow.gameObject.SetActive(!hasRows);
            }
            if (leaderboardMessage)
            {
                leaderboardMessage.gameObject.SetActive(!hasRows);
                leaderboardMessage.text = snapshot == null ? "RANKINGS UNAVAILABLE" : "NO PLAYERS RANKED YET";
            }
            if (leaderboardDetail)
            {
                leaderboardDetail.gameObject.SetActive(!hasRows);
                leaderboardDetail.text = snapshot == null ? "Waiting for live player standings." : "Play a ranked match to join this cycle.";
            }
            rows = hasRows ? new string[ranked.Length] : Array.Empty<string>();
            for (var index = 0; index < rows.Length; index++)
            {
                var row = ranked[index];
                rows[index] = string.Format(CultureInfo.InvariantCulture, "{0}. {1}  •  {2:N0} points  •  {3:N0} matches",
                    row.rank, row.displayName, row.totalPoints, row.matches);
            }
            RenderHomeRankCards(snapshot);
        }

        private void OnApiRoundLoaded(MainMenuApiClient.RoundSnapshot snapshot)
        {
            roundSnapshot = snapshot;
            RenderCycleRankings(snapshot);
            hasRoundEnd = snapshot != null && DateTimeOffset.TryParse(snapshot.endsAt,
                CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out roundEndsAt);
            if (roundHeading) roundHeading.text = "TOP 10 EVERY 30 MINUTES";
            if (rankingFooterSubtitle)
            {
                var count = snapshot?.rows?.Length ?? 0;
                rankingFooterSubtitle.text = snapshot == null ? "Round status unavailable" :
                    string.Format(CultureInfo.InvariantCulture, "{0}  •  PAYOUTS {1}",
                        count==10?"TOP 10":count.ToString(CultureInfo.InvariantCulture)+(count==1?" SCORE":" SCORES"), snapshot.payoutsEnabled ? "ACTIVE" : "PAUSED");
            }
            UpdateRoundCountdown();
        }

        private void UpdateRoundCountdown()
        {
            UpdateRoundProgress();
            if (!roundLabel) return;
            if (!hasRoundEnd)
            {
                roundLabel.text = roundSnapshot == null ? "ROUND UNAVAILABLE" : "ROUND TIME UNAVAILABLE";
                return;
            }
            var remaining = roundEndsAt - DateTimeOffset.UtcNow;
            if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
            roundLabel.text = string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}",
                (int)remaining.TotalHours, remaining.Minutes, remaining.Seconds);
        }

        private void OnApiStatusChanged(string title,string detail)
        {
            // Authentication status is unrelated to the public rankings and round panels.
        }

        public void SetPlayer(string displayName,int score,int highScore)
        { playerLabel.text=string.IsNullOrEmpty(displayName)?"COMMANDER":displayName;scoreLabel.text=Mathf.Max(0,score).ToString("D6");highScoreLabel.text=Mathf.Max(0,highScore).ToString("D6"); }
        public void SetLeaderboard(string[] formattedRows)
        {
            rows=formattedRows??Array.Empty<string>();
            if (leaderboardMessage) leaderboardMessage.text=rows.Length>0?string.Join("\n",rows):"RANKINGS UNAVAILABLE";
            if (leaderboardDetail) leaderboardDetail.text=rows.Length>0?"":"Waiting for live player standings.";
        }
    }
}
