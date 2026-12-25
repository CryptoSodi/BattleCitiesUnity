using System;
using System.Collections;
using System.Threading.Tasks;
using BattleCities.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BattleCities.UI
{
    public sealed partial class PreBattleScreen
    {
        string fuelReceiptKey;
        bool matchRequiresFuel;
        TaskCompletionSource<bool> matchFuelCheck;
        internal string MatchFuelError { get; private set; }
        int launchStage=1;
        public void OpenRestart(int tier,int stage)
        {
            SelectedMode = BattleMode.Offline;
            Open();selected=Mathf.Clamp(tier,0,3);launchStage=Mathf.Clamp(stage,1,35);
            if(pendingFuel!=null)selected=(int)pendingFuel["tankTier"];
            ShowPage(true);Focus(proceed);
        }
        bool WalletNeedsAccount => api && (api.IsWalletAuthenticated ||
            (!string.IsNullOrEmpty(api.LastPlayer?.provider) && api.LastPlayer.provider != "guest"));

        void RestoreFuelReceipt()
        {
            var owner=(string)account?["playerId"];
            if(string.IsNullOrEmpty(owner))return;
            string key=BattleFuelReceipt.Key(api.BaseUrl,owner);
            if(key==fuelReceiptKey)return;
            fuelReceiptKey=key;pendingFuel=null;paidTier=-1;
            if(EditorFixtureActive||!PlayerPrefs.HasKey(key))return;
            try
            {
                var receipt=JObject.Parse(PlayerPrefs.GetString(key));
                if(Guid.TryParseExact((string)receipt["requestId"],"D",out _) &&
                    receipt["tankTier"]?.Type==JTokenType.Integer && (int)receipt["tankTier"]>=0 && (int)receipt["tankTier"]<=3)
                {pendingFuel=receipt;selected=(int)receipt["tankTier"];}
            }
            catch(Exception){ /* An invalid local receipt cannot authorize a launch. */ }
        }

        void ClearFuelReceipt()
        {
            pendingFuel=null;paidTier=-1;
            if(!EditorFixtureActive&&!string.IsNullOrEmpty(fuelReceiptKey))
            {PlayerPrefs.DeleteKey(fuelReceiptKey);PlayerPrefs.Save();}
        }

        void LaunchLoadoutBattle()
        {
            if(launchRequested||busy)return;
            if(UsesLocalGuestLoadout){PrepareLocalGuestLoadout();LaunchConfirmedBattle();return;}
            if(inventoryUnavailable || (account==null&&WalletNeedsAccount))
            {status.text="ACCOUNT UNAVAILABLE • REOPEN LOADOUT TO RETRY";UpdateView();return;}
            // Offline guests have no server balance. Connected accounts always use the server receipt.
            if(account==null){LaunchConfirmedBattle();return;}
            RestoreFuelReceipt();
            if(string.IsNullOrEmpty(fuelReceiptKey))
            {status.text="ACCOUNT UNAVAILABLE • REOPEN LOADOUT TO RETRY";UpdateView();return;}
            if(SelectedMode!=BattleMode.Offline)
            {
                // Searching is free. A previously interrupted deployment can still have a paid receipt.
                if(pendingFuel==null && account["fuelBalance"]?.Type==JTokenType.Integer &&
                    (long)account["fuelBalance"]<selected+1)
                {status.text="NOT ENOUGH FUEL • VISIT SHOP TO REFUEL";UpdateView();return;}
                LaunchConfirmedBattle();
                return;
            }
            PrepareFuelRequest();
            StartLoadoutRoutine(ConsumeFuelAndLaunch());
        }

        void PrepareFuelRequest()
        {
            if(pendingFuel==null)
            {
                pendingFuel=new JObject{["requestId"]=Guid.NewGuid().ToString("D"),["tankTier"]=selected,["expectedPlayerId"]=(string)account["playerId"]};
                // Persist before dispatch: a timeout/restart must retry the same debit, not create another.
                if(!EditorFixtureActive){PlayerPrefs.SetString(fuelReceiptKey,pendingFuel.ToString(Newtonsoft.Json.Formatting.None));PlayerPrefs.Save();}
            }
            pendingFuel["expectedPlayerId"]=(string)account["playerId"];
        }

        // Called by matchmaking only after it closes cancellation on a full room.
        public Task<bool> ConfirmMatchFuel()
        {
            if(matchFuelCheck!=null)return matchFuelCheck.Task;
            MatchFuelError=null;
            if(!matchRequiresFuel && !WalletNeedsAccount && account==null)return Task.FromResult(true);
            if(!matchRequiresFuel || account==null || !AccountMatchesPlayer(account) ||
                (string)account["playerId"]!=BattlePreparation.OwnerId || api.BaseUrl!=BattlePreparation.ApiUrl ||
                selected!=BattlePreparation.TankTier || string.IsNullOrEmpty(fuelReceiptKey))
            {
                MatchFuelError="Your account changed. Open Compete again.";
                return Task.FromResult(false);
            }
            PrepareFuelRequest();
            var check=matchFuelCheck=new TaskCompletionSource<bool>();
            StartLoadoutRoutine(ConsumeFuelAndLaunch(check));
            return check.Task;
        }

        void CancelMatchFuelCheck()
        {
            var check=matchFuelCheck;
            matchFuelCheck=null;
            check?.TrySetResult(false);
        }

        IEnumerator ConsumeFuelAndLaunch(TaskCompletionSource<bool> match=null)
        {
            int generation=loadoutGeneration,tier=(int)pendingFuel["tankTier"];
            string owner=(string)account["playerId"],requestId=(string)pendingFuel["requestId"];
            bool Current()=>generation==loadoutGeneration && (match==null?IsLoadout:match==matchFuelCheck);
            if(match==null){busy=true;status.text="CONFIRMING FUEL...";UpdateView();}
            bool confirmed=false,insufficient=false;
            var debit=(JObject)pendingFuel.DeepClone();
            // An interrupted deployment can reuse its receipt. Only send request fields.
            debit.Remove("rankedOffer");
            if(match==null&&SelectedMode==BattleMode.Offline&&!MainMenuApiClient.IsMagicBlock&&((string)account["provider"]??api.LastPlayer?.provider)=="wallet")
            {
                debit["rankedStage"]=launchStage;
                debit["rankedBuild"]=Application.version;
            }
            yield return api.Request("POST","/api/economy/fuel/consume",debit,(code,body,error)=>
            {
                if(!Current())return;
                bool sameReceipt=(string)body?["requestId"]==requestId;
                var returned=body?["account"] as JObject;
                bool validAccount=returned!=null&&ValidLoadoutAccount(returned)&&(string)returned["playerId"]==owner&&
                    returned["fuelBalance"]?.Type==JTokenType.Integer&&(long)returned["fuelBalance"]>=0;
                confirmed=code>=200&&code<300&&sameReceipt&&YesLoadout(body?["ok"])&&
                    body?["fuelConsumed"]?.Type==JTokenType.Integer&&(int)body["fuelConsumed"]==tier+1&&validAccount;
                insufficient=code==409&&sameReceipt&&(string)body?["error"]=="Insufficient fuel"&&validAccount;
                if(confirmed)pendingFuel["rankedOffer"]=debit["rankedBuild"]!=null&&YesLoadout(body?["rankedOffer"]);
                if(confirmed||insufficient)account=returned;
            });
            if(match!=null)
            {
                if(match!=matchFuelCheck)yield break;
                bool valid=Current()&&confirmed;
                matchFuelCheck=null;
                if(valid)PrepareBattle(requestId,false);
                else
                {
                    if(insufficient&&generation==loadoutGeneration)ClearFuelReceipt();
                    MatchFuelError=insufficient?"Not enough Fuel. Visit the Shop to refuel.":
                        "Fuel could not be confirmed. Open Compete again to retry.";
                }
                match.TrySetResult(valid);
                yield break;
            }
            if(!Current())yield break;
            busy=false;
            if(confirmed){selected=tier;LaunchConfirmedBattle();}
            else
            {
                if(insufficient)ClearFuelReceipt();
                status.text=insufficient?"NOT ENOUGH FUEL • VISIT SHOP TO REFUEL":"FUEL NOT CONFIRMED • RETRY START BATTLE";
                UpdateView();
            }
        }

        void PrepareBattle(string requestId,bool ranked)
        {
            BattlePreparation.Set(selected,api.BaseUrl,(string)account?["playerId"]??api.LastPlayer?.id,
                (string)account?["provider"]??api.LastPlayer?.provider,requestId,stage:launchStage,rankedStart:ranked);
        }

        void LaunchConfirmedBattle()
        {
            if(launchRequested)return;
            launchRequested=true;
            bool solo=SelectedMode==BattleMode.Offline;
            bool ranked=solo&&YesLoadout(pendingFuel?["rankedOffer"]);
            matchRequiresFuel=!solo&&account!=null;
            MatchFuelError=null;
            PrepareBattle(solo?(string)pendingFuel?["requestId"]:null,ranked);
            status.text=ranked?"RANKED CAMPAIGN":"DEPLOYING...";UpdateView();
#if UNITY_EDITOR
            if(EditorLaunchOverride!=null){EditorLaunchOverride();return;}
#endif
            launch?.Invoke();
        }
    }
}
