using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BattleCities.UI;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BattleCities.Editor
{
    public static class LoadoutChecks
    {
        public static string Status {get;private set;}="Not started";
        public static void Run()=>new SocialFixturePump().Run(Test);
        static Button Proceed(PreBattleScreen screen)=>screen.Root.GetComponentsInChildren<Button>(true).First(button=>button.name=="Continue");
        static IEnumerator Wait(PreBattleScreen screen){for(int i=0;i<100&&(screen.IsBusy||screen.IsInventoryLoading);i++)yield return null;for(int i=0;i<8;i++)yield return null;if(screen.IsBusy||screen.IsInventoryLoading)throw new Exception("Loadout fixture timed out.");}
        static void CheckFuelReceiptPersistence(Action<bool,string> check)
        {
            string apiUrl="https://loadout-"+Guid.NewGuid().ToString("N")+".invalid",owner="loadout-fixture",requestId=Guid.NewGuid().ToString("D");
            string key=BattleFuelReceipt.Key(apiUrl,owner);
            string receipt=new JObject{["requestId"]=requestId,["tankTier"]=0,["expectedPlayerId"]=owner}.ToString();
            try
            {
                check(key!=BattleFuelReceipt.Key(apiUrl,"other-fixture")&&key!=BattleFuelReceipt.Key(apiUrl+"/other",owner),"pending Fuel storage is isolated by account and API");
                PlayerPrefs.SetString(key,receipt);PlayerPrefs.Save();
                BattleFuelReceipt.MarkStarted(apiUrl,owner,Guid.NewGuid().ToString("D"));
                check(PlayerPrefs.GetString(key)==receipt,"starting an unrelated receipt leaves the paid attempt recoverable");
                BattleFuelReceipt.MarkStarted(apiUrl,"other-fixture",requestId);
                check(PlayerPrefs.GetString(key)==receipt,"another account cannot clear the paid attempt");
                BattleFuelReceipt.MarkStarted(apiUrl,owner,requestId);
                check(!PlayerPrefs.HasKey(key),"starting the matching paid attempt clears its persisted receipt");
            }
            finally {PlayerPrefs.DeleteKey(key);PlayerPrefs.Save();}
        }
        static IEnumerator Test(SocialFixturePump pump)
        {
            Status="Running";int checks=0,launched=0;
            void Check(bool okay,string label){if(!okay)throw new Exception("Loadout: "+label);checks++;}
            var menu=UnityEngine.Object.FindFirstObjectByType<MainMenuScene>();menu.StartBattle();var screen=menu.GetComponent<PreBattleScreen>();var api=menu.GetComponent<MainMenuApiClient>();
            var previousRequest=api.EditorRequestOverride;var previousStart=screen.EditorStartRoutineOverride;var previousLaunch=screen.EditorLaunchOverride;
            var previousPlayer=api.LastPlayer;bool previousWallet=api.IsWalletAuthenticated,previousAuthenticated=api.IsAuthenticated,previousGuest=api.IsLocalGuest;
            void SetFixturePlayer(bool wallet)
            {
                typeof(MainMenuApiClient).GetProperty("LastPlayer").SetValue(api,new MainMenuApiClient.PlayerSnapshot{id="loadout-fixture",provider=wallet?"wallet":"guest",walletAddress=wallet?"loadout-fixture-wallet":null});
                typeof(MainMenuApiClient).GetProperty("IsWalletAuthenticated").SetValue(api,wallet);
                typeof(MainMenuApiClient).GetProperty("IsAuthenticated").SetValue(api,wallet);
                typeof(MainMenuApiClient).GetProperty("IsLocalGuest").SetValue(api,!wallet);
            }
            var input=UnityEngine.Object.FindFirstObjectByType<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();bool enabled=input&&input.enabled;if(input)input.enabled=false;
            var fixture=new Fixture();api.EditorRequestOverride=fixture.Request;screen.EditorStartRoutineOverride=pump.Start;screen.EditorLaunchOverride=()=>launched++;
            // The guide has its own checks; do not let a user's saved preference intercept this save-flow fixture.
            string[] guideKeys={BattleGuideScreen.PreferenceKey,BattleGuideScreen.Psg1PreferenceKey};
            var guidePreferences=guideKeys.Select(key=>(exists:PlayerPrefs.HasKey(key),value:PlayerPrefs.GetInt(key,0))).ToArray();
            foreach(string key in guideKeys)PlayerPrefs.SetInt(key,1);
            try
            {
                SetFixturePlayer(true);
                screen.EditorResetLoadoutFixture();screen.Open();yield return Wait(screen);var proceed=Proceed(screen);proceed.onClick.Invoke();
                IEnumerator StartCase(Fixture next)
                {
                    screen.Close(false);fixture=next;api.EditorRequestOverride=fixture.Request;SetFixturePlayer(true);
                    screen.EditorResetLoadoutFixture();screen.Open();yield return Wait(screen);proceed.onClick.Invoke();yield return Wait(screen);
                }
                Check(screen.IsLoadout&&launched==0,"Continue opens Loadout without launching");
                Check(screen.InventoryScroll.content.childCount==ShopCatalog.InventoryIds.Length,"all inventory powers represented");
                string[] inventoryOrder={"shield","base-defence","freeze","speed","upgrade","zoom-out","wipeout","extra-life"};for(int i=0;i<inventoryOrder.Length;i++)Check(screen.InventoryScroll.content.GetChild(i).name==inventoryOrder[i],"inventory row order "+i);
                Check(screen.Root.Find("Loadout/Workspace/Slot 1/Item name").GetComponent<TMP_Text>().text=="SLOT 1","empty slot displays its numbered slot caption");
                screen.ChooseLoadoutSlot(0);screen.EquipLoadoutPower("shield");Check(screen.EquippedPower(0)=="shield","owned Shield equips selected slot");
                screen.ChooseLoadoutSlot(1);screen.EquipLoadoutPower("shield");Check(screen.EquippedPower(1)==null,"duplicate power rejected");screen.EquipLoadoutPower("freeze");
                screen.ChooseLoadoutSlot(2);screen.EquipLoadoutPower("upgrade");Check(screen.EquippedPower(2)==null,"unowned power rejected");screen.EquipLoadoutPower("extra-life");Check(screen.EquippedPower(2)=="extra-life","owned Extra Life equips selected slot");
                screen.ChooseLoadoutSlot(3);screen.EquipLoadoutPower("extra-life");Check(screen.EquippedPower(3)==null,"duplicate Extra Life rejected");
                screen.ChooseLoadoutSlot(0);screen.Root.Find("Fuel summary/Clear slot").GetComponent<Button>().onClick.Invoke();Check(screen.EquippedPower(0)==null,"footer Clear Slot removes selected power");screen.EquipLoadoutPower("shield");
                screen.Back();Check(!screen.IsLoadout&&screen.SelectedTankTier==0,"Back returns to same selected tank");Check(!screen.Root.Find("Fuel summary/Clear slot").gameObject.activeSelf,"Clear Slot hidden on Select Tank");proceed.onClick.Invoke();Check(screen.IsLoadout&&screen.EquippedPower(0)=="shield"&&screen.EquippedPower(1)=="freeze"&&screen.EquippedPower(2)=="extra-life","Continue preserves draft including Extra Life after Back");
                foreach(var v in new[]{(MainMenuPlatform.Web,1583,924,"web"),(MainMenuPlatform.AndroidLandscape,844,390,"seeker"),(MainMenuPlatform.Psg1,1240,1080,"psg1")})
                {
                    menu.ApplyLayout(v.Item1,new Vector2(v.Item2,v.Item3));Canvas.ForceUpdateCanvases();screen.ChooseLoadoutSlot(3);
                    var inventoryPanel=(RectTransform)screen.Root.Find("Loadout/Inventory");var workspace=(RectTransform)screen.Root.Find("Loadout/Workspace");Check(inventoryPanel.anchoredPosition.x<workspace.anchoredPosition.x,v.Item4+" inventory on left, loadout on right");
                    var start=(RectTransform)proceed.transform;Check(start.parent.name=="Fuel summary"&&Mathf.Approximately(start.anchorMin.x,.765f)&&Mathf.Approximately(start.anchorMax.x,.985f),v.Item4+" Start in shared white footer action slot");
                    var preview=(RectTransform)workspace.Find("Tank preview");var tankBounds=(RectTransform)preview.Find("Selected tank bounds");var pedestal=(RectTransform)preview.Find("Deployment platform");Check(tankBounds.rect.width<=pedestal.rect.width*.73f,v.Item4+" tank smaller than platform");
                    foreach(var label in screen.Root.GetComponentsInChildren<TMP_Text>().Where(t=>t.transform.IsChildOf(screen.Root.Find("Loadout"))||t.transform.IsChildOf(screen.Root.Find("Fuel summary")))){label.ForceMeshUpdate();Check(!label.isTextOverflowing,v.Item4+" text fits "+label.name);}
                    foreach(var button in screen.Root.GetComponentsInChildren<Button>().Where(b=>b.IsInteractable()))Check(button.navigation.mode==Navigation.Mode.Explicit,v.Item4+" navigation "+button.name);
                    var last=screen.InventoryScroll.content.Find(ShopCatalog.InventoryIds.Last()) as RectTransform;if(EventSystem.current)EventSystem.current.SetSelectedGameObject(last.gameObject);screen.InventoryScroll.Reveal(last);Canvas.ForceUpdateCanvases();
                    var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(screen.InventoryScroll.viewport,last);Check(bounds.min.y>=screen.InventoryScroll.viewport.rect.yMin-1&&bounds.max.y<=screen.InventoryScroll.viewport.rect.yMax+1,v.Item4+" full inventory row reveal");
                    screen.InventoryScroll.verticalNormalizedPosition=1;MainMenuChecks.Capture(v.Item1,v.Item2,v.Item3,"loadout-"+v.Item4);
                }
                fixture.FailSave=true;proceed.onClick.Invoke();proceed.onClick.Invoke();yield return Wait(screen);Check(launched==0&&fixture.Saves==1&&screen.LoadoutStatus.Contains("NOT SAVED"),"failed save retains screen and prevents duplicate writes");
                Check(fixture.Fuel==7&&fixture.FuelRequests==0,"opening Loadout and failed save never consume Fuel");
                fixture.FailSave=false;proceed.onClick.Invoke();yield return Wait(screen);Check(launched==1&&fixture.Saves==2&&BattlePreparation.TankTier==0,"successful save launches selected tank once");proceed.onClick.Invoke();Check(launched==1,"repeat Start cannot launch twice");
                Check(fixture.OnlyLoadoutWritten&&fixture.SavedPower("active-three")=="extra-life"&&fixture.Fuel==6&&fixture.FuelDebits==1,"loadout save preserves Extra Life; confirmed Start separately consumes exactly one Fuel");
                var previousFixture=fixture;var restoredExtraLife=new Fixture();restoredExtraLife.SetSavedPower("active-two","extra-life");
                yield return StartCase(restoredExtraLife);
                Check(screen.EquippedPower(1)=="extra-life","server-saved Extra Life remains equipped after reopening loadout");
                var noExtraLife=new Fixture{ExtraLives=0};noExtraLife.SetSavedPower("active-one","extra-life");yield return StartCase(noExtraLife);
                Check(screen.EquippedPower(0)==null,"server-saved Extra Life is not restored when no stock remains");
                screen.ChooseLoadoutSlot(2);screen.EquipLoadoutPower("extra-life");
                Check(screen.EquippedPower(2)==null,"unowned Extra Life cannot be equipped");
                int launchesBeforeRoster=launched;
                string[] rosterSlots={"active-one","active-two","active-three","active-four"};
                for(int start=0;start<ShopCatalog.InventoryIds.Length;start+=4)
                {
                    var rosterFixture=new Fixture{AllOwned=true};yield return StartCase(rosterFixture);
                    int count=Math.Min(4,ShopCatalog.InventoryIds.Length-start);
                    for(int i=0;i<count;i++)
                    {
                        string item=ShopCatalog.InventoryIds[start+i];screen.ChooseLoadoutSlot(i);
                        screen.InventoryScroll.content.Find(item).GetComponent<Button>().onClick.Invoke();
                        Check(screen.EquippedPower(i)==item,"owned "+item+" equips through inventory button");
                    }
                    int before=launched;proceed.onClick.Invoke();yield return Wait(screen);
                    Check(launched==before+1&&rosterFixture.Saves==1,"roster batch saves and launches");
                    for(int i=0;i<count;i++)Check(rosterFixture.SavedPower(rosterSlots[i])==ShopCatalog.InventoryIds[start+i],"saved "+ShopCatalog.InventoryIds[start+i]);
                    yield return StartCase(rosterFixture);
                    for(int i=0;i<count;i++)Check(screen.EquippedPower(i)==ShopCatalog.InventoryIds[start+i],"restored "+ShopCatalog.InventoryIds[start+i]);
                }
                launched=launchesBeforeRoster;
                fixture=previousFixture;api.EditorRequestOverride=fixture.Request;
                SetFixturePlayer(false);screen.EditorResetLoadoutFixture();fixture.Anonymous=true;screen.Open();yield return Wait(screen);proceed.onClick.Invoke();proceed.onClick.Invoke();Check(launched==2&&fixture.FuelRequests==1,"anonymous empty loadout remains playable without a server Fuel request");
                SetFixturePlayer(true);screen.EditorResetLoadoutFixture();fixture.Anonymous=false;fixture.FailRead=true;screen.Open();yield return Wait(screen);proceed.onClick.Invoke();yield return Wait(screen);Check(screen.LoadoutStatus.Contains("UNAVAILABLE"),"failed inventory is distinct from valid empty");
                fixture.FailRead=false;screen.Back();proceed.onClick.Invoke();yield return Wait(screen);screen.ChooseLoadoutSlot(0);screen.EquipLoadoutPower("shield");Check(screen.EquippedPower(0)=="shield","reopening Loadout recovers failed inventory without Refresh control");
                screen.ClearLoadoutSlot();screen.ChooseLoadoutSlot(1);screen.ClearLoadoutSlot();proceed.onClick.Invoke();screen.Close(false);yield return Wait(screen);Check(launched==2,"closing cancels a pending launch response");

                yield return StartCase(new Fixture{LoseNextFuelReply=true});
                int launchBefore=launched;
                proceed.onClick.Invoke();proceed.onClick.Invoke();yield return Wait(screen);
                Check(launched==launchBefore&&fixture.Fuel==6&&fixture.FuelDebits==1&&fixture.FuelRequests==1&&screen.LoadoutStatus.Contains("NOT CONFIRMED"),"lost Fuel receipt retains the screen after exactly one server debit");
                string lostRequest=fixture.FuelRequestIds[0];
                proceed.onClick.Invoke();proceed.onClick.Invoke();yield return Wait(screen);proceed.onClick.Invoke();
                Check(launched==launchBefore+1&&fixture.Fuel==6&&fixture.FuelDebits==1&&fixture.FuelRequests==2&&fixture.FuelRequestIds[1]==lostRequest,"retry reuses receipt ID without double charge or duplicate launch");

                yield return StartCase(new Fixture{Fuel=0});launchBefore=launched;
                proceed.onClick.Invoke();yield return Wait(screen);
                Check(launched==launchBefore&&fixture.FuelDebits==0&&fixture.Fuel==0&&screen.LoadoutStatus.Contains("NOT ENOUGH FUEL"),"insufficient Fuel blocks launch without changing balance");
                string rejectedRequest=fixture.FuelRequestIds[0];fixture.Fuel=7;
                proceed.onClick.Invoke();yield return Wait(screen);
                Check(launched==launchBefore+1&&fixture.Fuel==6&&fixture.FuelDebits==1&&fixture.FuelRequestIds[1]!=rejectedRequest,"definitive insufficient result permits a new Start after refuelling");

                yield return StartCase(new Fixture{HoldFuelReply=true});launchBefore=launched;
                proceed.onClick.Invoke();
                for(int frame=0;frame<20&&fixture.FuelDebits==0;frame++)yield return null;
                Check(fixture.FuelDebits==1&&screen.IsBusy,"close fixture waits until server has debited Fuel before its response");
                string closedRequest=fixture.FuelRequestIds[0];screen.Close(false);fixture.HoldFuelReply=false;yield return Wait(screen);
                Check(launched==launchBefore,"late receipt after Close cannot launch a battle");
                screen.Open();yield return Wait(screen);proceed.onClick.Invoke();proceed.onClick.Invoke();yield return Wait(screen);
                Check(launched==launchBefore+1&&fixture.Fuel==6&&fixture.FuelDebits==1&&fixture.FuelRequests==2&&fixture.FuelRequestIds[1]==closedRequest,"reopening resolves the same pending charge and launches once");

                yield return StartCase(new Fixture{Anonymous=true});launchBefore=launched;
                typeof(MainMenuApiClient).GetProperty("IsLocalGuest").SetValue(api,true);
                proceed.onClick.Invoke();yield return Wait(screen);
                Check(launched==launchBefore&&fixture.FuelRequests==0&&screen.LoadoutStatus.Contains("ACCOUNT UNAVAILABLE"),"wallet with expired account session cannot fall back to unpaid guest play");
                yield return StartCase(new Fixture{FailRead=true});launchBefore=launched;
                proceed.onClick.Invoke();yield return Wait(screen);
                Check(launched==launchBefore&&fixture.FuelRequests==0&&screen.LoadoutStatus.Contains("UNAVAILABLE"),"unavailable wallet account with empty loadout cannot launch unpaid");
                screen.Close(false);fixture=new Fixture{FailRead=true};api.EditorRequestOverride=fixture.Request;SetFixturePlayer(false);
                screen.EditorResetLoadoutFixture();screen.Open();yield return Wait(screen);proceed.onClick.Invoke();
                screen.RefreshLoadoutAccount();yield return Wait(screen);
                Check(fixture.AccountReads==0&&!screen.IsInventoryLoading&&screen.LoadoutStatus.Contains("EMPTY LOADOUT IS READY"),"local guest skips unavailable server economy on open and refresh");
                screen.ChooseLoadoutSlot(0);screen.EquipLoadoutPower("shield");
                Check(screen.EquippedPower(0)==null,"offline guest cannot equip server inventory");
                launchBefore=launched;proceed.onClick.Invoke();proceed.onClick.Invoke();yield return Wait(screen);
                Check(launched==launchBefore+1&&fixture.AccountReads==0&&fixture.FuelRequests==0&&fixture.Saves==0,"offline local guest launches once without account, save or Fuel requests");
                Check(BattlePreparation.OwnerProvider=="guest"&&BattlePreparation.OwnerId=="loadout-fixture"&&string.IsNullOrEmpty(BattlePreparation.FuelRequestId),"guest launch has guest ownership and no wallet Fuel receipt");

                yield return StartCase(new Fixture());
                screen.ChooseLoadoutSlot(0);screen.EquipLoadoutPower("shield");int walletReads=fixture.AccountReads;
                SetFixturePlayer(false);screen.RefreshLoadoutAccount();yield return Wait(screen);
                Check(fixture.AccountReads==walletReads&&screen.EquippedPower(0)==null,"switching to guest clears wallet draft and ignores a stale authenticated economy response");
                screen.EquipLoadoutPower("shield");Check(screen.EquippedPower(0)==null,"guest cannot use stale wallet inventory");
                launchBefore=launched;proceed.onClick.Invoke();yield return Wait(screen);
                Check(launched==launchBefore+1&&fixture.FuelRequests==0&&fixture.Saves==0&&BattlePreparation.OwnerProvider=="guest"&&string.IsNullOrEmpty(BattlePreparation.FuelRequestId),"stale wallet data cannot charge or own a local guest battle");
                SetFixturePlayer(true);screen.RefreshLoadoutAccount();yield return Wait(screen);
                Check(fixture.AccountReads==walletReads+1,"switching back to wallet reloads the authoritative account");
                screen.ChooseLoadoutSlot(0);screen.EquipLoadoutPower("shield");launchBefore=launched;proceed.onClick.Invoke();yield return Wait(screen);
                Check(launched==launchBefore+1&&fixture.Saves==1&&fixture.FuelDebits==1&&fixture.Fuel==6&&BattlePreparation.OwnerProvider=="wallet"&&!string.IsNullOrEmpty(BattlePreparation.FuelRequestId),"wallet after guest still saves owned loadout and requires a confirmed Fuel debit");
                if (Application.isPlaying && !Multiplayer.BattleLaunchOptions.HasModeFlag)
                {
                    foreach (var action in new[] { menu.CompeteButton, menu.StartButton })
                    {
                        bool solo = action == menu.StartButton;
                        screen.Close(false);
                        fixture = new Fixture();
                        api.EditorRequestOverride = fixture.Request;
                        screen.EditorResetLoadoutFixture();
                        action.onClick.Invoke();
                        yield return Wait(screen);
                        var mode = solo ? Core.BattleMode.Offline : Core.BattleMode.TeamBattle;
                        Check(screen.IsOpen && !screen.IsLoadout && screen.SelectedMode == mode, action.name + " selects the intended mode");
                        screen.Back();
                        Check(EventSystem.current.currentSelectedGameObject == action.gameObject, action.name + " restores focus");
                        action.onClick.Invoke();
                        yield return Wait(screen);
                        proceed.onClick.Invoke();
                        yield return Wait(screen);
                        launchBefore = launched;
                        proceed.onClick.Invoke();
                        yield return Wait(screen);
                        Check(launched == launchBefore + 1 && screen.SelectedMode == mode && fixture.FuelDebits == (solo ? 1 : 0),
                            action.name + " launches once, charging only Solo before matchmaking");
                        if (!solo)
                        {
                            Check(fixture.FuelRequests == 0 && BattlePreparation.FuelRequestId == null, "no receipt created on queue entry");
                            screen.Close(false);
                            fixture.LoseNextFuelReply = true;
                            var lost = screen.ConfirmMatchFuel();
                            Check(screen.ConfirmMatchFuel() == lost, "only one in-flight room confirmation");
                            yield return Wait(screen);
                            Check(lost.IsCompleted && !lost.Result && fixture.FuelDebits == 1 &&
                                BattlePreparation.FuelRequestId == null, "no deployment after a lost reply");
                            var recovered = screen.ConfirmMatchFuel();
                            yield return Wait(screen);
                            Check(recovered.IsCompleted && recovered.Result && fixture.FuelDebits == 1 &&
                                fixture.FuelRequests == 2 && fixture.FuelRequestIds[0] == fixture.FuelRequestIds[1] &&
                                BattlePreparation.FuelRequestId == fixture.FuelRequestIds[0] &&
                                fixture.Fuel == 7 - (BattlePreparation.TankTier + 1), "full room confirms the same receipt once");
                        }
                        bool ranked = solo && !MainMenuApiClient.IsMagicBlock;
                        Check(fixture.RankedStage == ranked && fixture.RankedBuild == ranked &&
                            BattlePreparation.TakeRankedStart() == ranked, action.name + " only requests campaign ranking in Solo");
                    }

                    // Simulate a failed connection and a pending retry without joining Photon.
                    var session = Multiplayer.BattleSession.Instance;
                    Check(session && !session.Online && !session.Busy && session.EditorMatchConnector == null,
                        "matchmaking fixture starts from an idle session");
                    int attempts = 0;
                    var pending = new TaskCompletionSource<bool>();
                    session.EditorMatchConnector = () => ++attempts == 1 ? Task.CompletedTask : pending.Task;
                    var priorMode = session.SelectedMode;
                    try
                    {
                        screen.Close(false);
                        fixture = new Fixture();
                        api.EditorRequestOverride = fixture.Request;
                        screen.EditorResetLoadoutFixture();
                        menu.CompeteButton.onClick.Invoke();
                        yield return Wait(screen);
                        proceed.onClick.Invoke();
                        yield return Wait(screen);
                        Check(screen.SelectedMode == Core.BattleMode.TeamBattle && screen.IsLoadout, "team loadout before search");
                        screen.EditorLaunchOverride = null;
                        proceed.onClick.Invoke();
                        yield return Wait(screen);
                        Check(menu.IsMatchmaking && !session.Lobby.Visible && attempts == 1, "connection error stays in the menu");
                        var bar = menu.Content.Find("Main Display/Matchmaking/Status");
                        var retry = bar.Find("RETRY").GetComponent<Button>();
                        var cancel = bar.Find("CANCEL").GetComponent<Button>();
                        Check(retry.isActiveAndEnabled && EventSystem.current.currentSelectedGameObject == retry.gameObject,
                            "failed connection offers Retry first");
                        Check(BattlePreparation.FuelRequestId == null && fixture.FuelRequests == 0,
                            "a failed connection never charges Fuel");
                        retry.onClick.Invoke();
                        Check(attempts == 2 && session.MenuMatchmaking && !session.Lobby.Visible && menu.IsMatchmaking,
                            "retry keeps searching in the TV");
                        Check(BattlePreparation.FuelRequestId == null && fixture.FuelDebits == 0 && fixture.FuelRequests == 0,
                            "retry searches without a debit");
                        Check(!retry.gameObject.activeSelf && EventSystem.current.currentSelectedGameObject == cancel.gameObject,
                            "pending search focuses Cancel");
                        cancel.onClick.Invoke();
                        Check(session.CancellingSearch, "Cancel stops the pending connection");
                        pending.SetResult(true);
                        Check(!menu.IsMatchmaking && !session.MenuMatchmaking && !session.Lobby.Visible &&
                            EventSystem.current.currentSelectedGameObject == menu.CompeteButton.gameObject,
                            "cancel returns to Compete without opening the battle scene");
                        Check(fixture.Fuel == 7 && fixture.FuelRequests == 0 && BattlePreparation.FuelRequestId == null,
                            "waiting-room cancellation keeps the entire Fuel balance");
                    }
                    finally
                    {
                        if (session.MenuMatchmaking) session.CancelMenuMatch();
                        pending.TrySetResult(true);
                        if (menu.IsMatchmaking) menu.Back();
                        session.EditorMatchConnector = null;
                        session.SelectedMode = priorMode;
                        screen.EditorLaunchOverride = () => launched++;
                    }
                }
                CheckFuelReceiptPersistence(Check);
                Status="PASS: "+checks+" Loadout checks";Debug.Log(Status);
            }
            finally
            {
                for(int i=0;i<guideKeys.Length;i++){if(guidePreferences[i].exists)PlayerPrefs.SetInt(guideKeys[i],guidePreferences[i].value);else PlayerPrefs.DeleteKey(guideKeys[i]);}
                screen.Close(false);api.EditorRequestOverride=previousRequest;screen.EditorStartRoutineOverride=previousStart;screen.EditorLaunchOverride=previousLaunch;
                typeof(MainMenuApiClient).GetProperty("LastPlayer").SetValue(api,previousPlayer);typeof(MainMenuApiClient).GetProperty("IsWalletAuthenticated").SetValue(api,previousWallet);
                typeof(MainMenuApiClient).GetProperty("IsAuthenticated").SetValue(api,previousAuthenticated);typeof(MainMenuApiClient).GetProperty("IsLocalGuest").SetValue(api,previousGuest);
                screen.EditorResetLoadoutFixture();screen.Open();Proceed(screen).onClick.Invoke();menu.RefreshLayout();if(input)input.enabled=enabled;
                if(Status=="Running")Status="FAILED; see fixture error";
            }
        }
        sealed class Fixture
        {
            public bool FailSave,FailRead,Anonymous,LoseNextFuelReply,HoldFuelReply,AllOwned,OnlyLoadoutWritten=true;
            public bool RankedStage, RankedBuild;
            public int Saves,Fuel=7,FuelRequests,FuelDebits,AccountReads,ExtraLives=1;
            public readonly List<string> FuelRequestIds=new List<string>();
            readonly Dictionary<string,int> consumed=new Dictionary<string,int>();
            JObject loadout=new JObject();
            public string SavedPower(string slot)=>(string)loadout[slot];
            public void SetSavedPower(string slot,string item)=>loadout[slot]=item;
            JObject Account()
            {
                var inventory=new JObject{["shield"]=2,["base-defence"]=1,["freeze"]=3,["extra-life"]=ExtraLives,["upgrade"]=0,["zoom-out"]=1,["wipeout"]=1,["speed"]=1};
                if(AllOwned)foreach(string item in ShopCatalog.InventoryIds)inventory[item]=1;
                return new JObject{["playerId"]="loadout-fixture",["provider"]="wallet",["fuelBalance"]=Fuel,["inventory"]=inventory,["loadout"]=loadout.DeepClone()};
            }
            public IEnumerator Request(string method,string path,JObject payload,Action<long,JObject,string> reply)
            {
                yield return null;yield return null;
                if(path=="/api/economy/fuel/consume")
                {
                    FuelRequests++;
                    RankedStage = payload["rankedStage"] != null;
                    RankedBuild = payload["rankedBuild"] != null;
                    string requestId=(string)payload?["requestId"];
                    if(method!="POST"||!Guid.TryParseExact(requestId,"D",out _)||payload?["tankTier"]?.Type!=JTokenType.Integer||RankedStage!=RankedBuild||
                       payload.Properties().Count()!=(RankedStage?5:3)||
                       (RankedStage&&(payload["rankedStage"]?.Type!=JTokenType.Integer||(int)payload["rankedStage"]!=1||
                           (string)payload["rankedBuild"]!=Application.version))||
                       (string)payload["expectedPlayerId"]!="loadout-fixture")
                        throw new Exception("Fuel fixture received an invalid debit request.");
                    int tier=(int)payload["tankTier"];if(tier<0||tier>3)throw new Exception("Fuel fixture received invalid tank tier.");
                    FuelRequestIds.Add(requestId);
                    if(Anonymous){reply(401,new JObject{["authenticated"]=false},"Not signed in");yield break;}
                    bool idempotent=consumed.TryGetValue(requestId,out int originalTier);
                    if(idempotent&&originalTier!=tier)throw new Exception("A pending Fuel request changed tank tier.");
                    if(!idempotent&&Fuel<tier+1){reply(409,new JObject{["ok"]=false,["requestId"]=requestId,["fuelConsumed"]=0,["error"]="Insufficient fuel",["account"]=Account()},"Insufficient fuel");yield break;}
                    if(!idempotent){Fuel-=tier+1;FuelDebits++;consumed.Add(requestId,tier);}
                    while(HoldFuelReply)yield return null;
                    if(LoseNextFuelReply){LoseNextFuelReply=false;reply(0,null,"Fixture connection lost after debit");yield break;}
                    reply(200,new JObject{["ok"]=true,["requestId"]=requestId,["fuelConsumed"]=tier+1,["rankedOffer"]=true,["idempotent"]=idempotent,["account"]=Account()},null);yield break;
                }
                if(path!="/api/economy/account"){reply(404,new JObject(),"Unsupported fixture");yield break;}
                if(method=="GET")AccountReads++;
                if(Anonymous){reply(401,new JObject{["authenticated"]=false},null);yield break;}
                if(method=="GET"&&FailRead){reply(503,new JObject(),"Offline fixture");yield break;}
                if(method=="PUT")
                {Saves++;OnlyLoadoutWritten&=payload?["account"] is JObject data&&data.Properties().Count()==1&&data["loadout"] is JObject&&payload.Properties().Count()==2&&(string)payload["expectedPlayerId"]=="loadout-fixture";if(FailSave){reply(503,new JObject(),"Save rejected");yield break;}loadout=(JObject)payload["account"]["loadout"].DeepClone();}
                reply(200,new JObject{["authenticated"]=true,["account"]=Account()},null);
            }
        }
    }
}
