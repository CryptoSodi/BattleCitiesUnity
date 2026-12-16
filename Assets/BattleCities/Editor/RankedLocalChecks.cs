#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BattleCities.Core;
using BattleCities.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace BattleCities.Tests
{
    // Batch Editor only. No scenes, player profiles, saved login or wallet provider are used.
    public static class RankedLocalChecks
    {
        static readonly Stack<IEnumerator> stack=new Stack<IEnumerator>();
        static AsyncOperation operation;
        static double deadline;
        static string directory;
        static void Check(bool ok,string message) { if(!ok)throw new InvalidOperationException(message); }

        public static void Run()
        {
            Check(Application.isBatchMode&&!Application.isPlaying,"Requires a fresh batch Editor.");
            string url=Environment.GetEnvironmentVariable("BC_EDITOR_API");
            var uri=new Uri(url);
            Check(uri.Host=="127.0.0.1"&&uri.Scheme=="http"&&uri.Port>1024&&uri.AbsolutePath=="/"&&
                uri.UserInfo==""&&uri.Query==""&&uri.Fragment=="","Local test server required.");
            string cookie=Environment.GetEnvironmentVariable("BC_EDITOR_COOKIE");
            Check(cookie!=null&&cookie.StartsWith("battlecity_session=sess-",StringComparison.Ordinal),"Fixture session required.");
            directory=Path.Combine(Path.GetTempPath(),"BattleCities-Ranked-"+Guid.NewGuid().ToString("N"));
            BattleReplayStore.EditorDirectoryOverride=directory;
            deadline=EditorApplication.timeSinceStartup+300;
            stack.Push(Exercise(url,cookie));
            EditorApplication.update+=Pump;
            Debug.Log("RANKED-LOCAL Editor started");
        }

        static void Pump()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException("Local campaign timed out.");
                if(operation!=null&&!operation.isDone)return;
                operation=null;
                while(stack.Count>0)
                {
                    var current=stack.Peek();
                    if(!current.MoveNext()){stack.Pop();continue;}
                    if(current.Current is IEnumerator nested){stack.Push(nested);continue;}
                    operation=current.Current as AsyncOperation;
                    return;
                }
                Finish(0);
            }
            catch(Exception ex){Debug.LogError("RANKED-LOCAL "+ex);Finish(1);}
        }

        static void Finish(int code)
        {
            EditorApplication.update-=Pump;
            BattleReplayStore.EditorDirectoryOverride=null;
            if(Directory.Exists(directory))Directory.Delete(directory,true);
            if(code==0)Debug.Log("RANKED-LOCAL PASS");
            EditorApplication.Exit(code);
        }

        static IEnumerator Exercise(string url,string cookie)
        {
            var host=new GameObject("Ranked test only");
            host.SetActive(false);
            var api=host.AddComponent<MainMenuApiClient>();
            api.ConfigureAutomaticRefresh(false);api.ConfigureGuestFallback(false);api.Configure(url);
            typeof(MainMenuApiClient).GetMethod("CaptureSessionCookie",BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(api,new object[]{cookie});
            var inventory=host.AddComponent<EconomyClient>();
            var service=host.AddComponent<BattleReplayService>();
            IEnumerator upload=null;
            service.EditorStartRoutineOverride=routine=>upload=routine;
            JObject player=null;
            yield return api.Request("GET","/api/player",null,(code,json,error)=>{Check(code==200,"Player HTTP "+code);player=json;});
            string owner=(string)player["player"]["id"];
            Check((string)player["player"]["provider"]=="wallet","Expected synthetic wallet");
            var loading=inventory.Configure(url,cookie);
            while(!loading.IsCompleted)yield return null;
            loading.GetAwaiter().GetResult();
            Check(inventory.Authenticated&&inventory.SlotCount(0)>0,"Missing local inventory");
            string receipt=Guid.NewGuid().ToString("D");
            var debit=new JObject {["expectedPlayerId"]=owner,["tankTier"]=0,["requestId"]=receipt,
                ["rankedBuild"]=Application.version,["rankedStage"]=1};
            yield return api.Request("POST","/api/economy/fuel/consume",debit,(code,json,error)=>
                Check(code==200&&(bool?)json?["rankedOffer"]==true&&(int?)json?["fuelConsumed"]==1,"Fuel or ranked offer failed "+code));
            BattleSimulation previous=null;
            ReplayArchive parent=null;
            for(int stage=1;stage<=2;stage++)
            {
                var asset=Resources.Load<TextAsset>("Maps/"+stage.ToString("00"));
                var map=JsonConvert.DeserializeObject<MapData>(asset.text);
                var sim=new BattleSimulation(map,stage,playerTier:0);
                if(previous!=null)sim.ContinueCampaignFrom(previous);
                RankedRules.Configure(sim);
                var recorder=new ReplayRecorder(sim,map,Application.version);
                var archive=new ReplayArchive {replay=recorder.Data,rankedStart=true,ownerId=owner,ownerProvider="wallet",apiUrl=url,
                    fuelRequestId=stage==1?receipt:null,previousSessionId=parent?.sessionId};
                bool ready=false;
                yield return service.Prepare(recorder,archive,()=>true,()=>ready=true,
                    issue=>{throw new InvalidOperationException("Preparation failed "+issue);});
                Check(ready&&archive.sessionId!=null&&sim.Tick==0,"Missing ranked seed");
                if(previous!=null)
                {
                    Check(sim.Lives==previous.Lives&&sim.Player.UpgradeLevel==previous.Player.UpgradeLevel&&
                        sim.Player.RapidFire==previous.Player.RapidFire&&sim.Player.RapidFire>0,"Campaign carry mismatch");
                }
                Debug.Log("RANKED-LOCAL prepared stage "+stage+" lives "+sim.Lives+" upgrades "+sim.Player.UpgradeLevel);
                var start=EditorApplication.timeSinceStartup;
                // Run the actual game input and queue code on an inactive host.
                // Avoid rendering, PlayerPrefs score writes and a second uploader.
                var game=host.AddComponent<BattleGame>();
                const BindingFlags fields=BindingFlags.Instance|BindingFlags.NonPublic;
                typeof(BattleGame).GetProperty("Simulation").SetValue(game,sim);
                typeof(BattleGame).GetField("economy",fields).SetValue(game,inventory);
                typeof(BattleGame).GetField("replayRecorder",fields).SetValue(game,recorder);
                typeof(BattleGame).GetField("replayArchive",fields).SetValue(game,archive);
                typeof(BattleGame).GetField("replaySaved",fields).SetValue(game,true);
                var pending=typeof(BattleGame).GetField("consumePending",fields);
                var step=typeof(BattleGame).GetMethod("StepRecorded",fields);
                var drop=typeof(BattleGame).GetMethod("RollDrop",fields);
                sim.DropRequested+=()=>drop.Invoke(game,new object[]{sim});
                Check(game.IsRankedMatch&&game.ReplayReady,"Game did not accept ranked preparation");
                int uses=0;
                while(!recorder.Finished)
                {
                    int tick=sim.Tick+1;
                    while((EditorApplication.timeSinceStartup-start)*60<tick)yield return null;
                    int slot=stage==1&&tick==2?1:stage==1&&tick==3?2:stage==1&&tick==3360?3:
                        sim.Tanks.Any(t=>!t.Player&&t.Alive)?0:-1;
                    if(slot>=0)
                    {
                        int before=inventory.SlotCount(slot);
                        game.UsePowerupSlot(slot);
                        while((bool)pending.GetValue(game))yield return null;
                        Check(inventory.SlotCount(slot)==before-1,"Inventory failed at tick "+tick+" "+inventory.Status);
                        uses++;
                    }
                    var cmd=new Command();
                    if(sim.PickupType!=null&&sim.Player!=null)
                    {
                        float x=sim.PickupX-sim.Player.X,y=sim.PickupY-sim.Player.Y;
                        cmd.Move=Math.Abs(x)>Math.Abs(y)?x<0?Facing.Left:Facing.Right:y<0?Facing.Up:Facing.Down;
                        cmd.Aim=cmd.Move;
                        cmd.Fire=sim.CanAcceptPlayerFire&&sim.CanFire(sim.Player);
                    }
                    step.Invoke(game,new object[]{cmd,null});
                    Check(sim.Tick==tick,"Game did not advance");
                    if(tick%1200==0)Debug.Log("RANKED-LOCAL tick "+tick+" uses "+uses);
                }
                Check(sim.Won&&uses>0&&recorder.Data.completion=="completed","Stage was not completed");
                BattleReplayStore.Save(archive);
                for(int i=0;i<30&&!archive.rankedComplete;i++)
                {
                    archive.retryAfterUtcTicks=0;upload=null;service.Upload(archive);
                    Check(upload!=null,"Upload missing");yield return upload;
                    archive=BattleReplayStore.Load(recorder.Data.id);
                    Debug.Log("RANKED-LOCAL stage "+stage+" "+archive.uploadStatus);
                    Check(!archive.uploadStopped&&archive.rankedLabel!="RANKED • ON HOLD"&&archive.rankedLabel!="RANKED • REJECTED","Ranked submission failed");
                    if(!archive.rankedComplete)
                    {
                        var until=EditorApplication.timeSinceStartup+1;
                        while(EditorApplication.timeSinceStartup<until)yield return null;
                    }
                }
                Check(archive.rankedComplete&&archive.verificationStatus=="verified"&&archive.matchId!=null,"Missing approval");
                previous=sim;parent=archive;
            }
        }
    }
}
#endif
