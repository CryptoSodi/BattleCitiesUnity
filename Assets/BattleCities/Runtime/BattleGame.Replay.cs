using System;
using System.Collections.Generic;
using BattleCities.Core;
using UnityEngine;

namespace BattleCities
{
    public sealed partial class BattleGame
    {
        private ReplayRecorder replayRecorder;
        private ReplayPlayer replayPlayer;
        private ReplayArchive replayArchive;
        private MapData replayMap;
        private readonly Queue<ReplayEvent> replayPending=new Queue<ReplayEvent>();
        private bool replayPreparing,loadingReplay,replaySaved;
        private float replaySpeed=1;
        private string battleFuelRequestId;
        private int lastRankedShot,queuedInventoryTick;
        public bool IsRankedMatch=>!IsReplaying&&!IsOnline&&replayArchive?.rankedStart==true;
        private string replayPreparationIssue;
        public bool IsReplaying=>replayPlayer!=null||loadingReplay;
        private MagicBlockDrops magicDrops;
        public string PreparationIssue=>magicDrops&&!magicDrops.Ready&&!string.IsNullOrEmpty(magicDrops.PreparationIssue)?magicDrops.PreparationIssue:replayPreparing?replayPreparationIssue:null;
        public bool ReplayReady=>!replayPreparing&&(!magicDrops||magicDrops.Ready||IsReplaying);
        public void PrepareMagicBeforeStart()
        {
            if(magicDrops&&!IsReplaying&&Simulation!=null&&!Simulation.MatchStarted&&Simulation.Tick==0)
                magicDrops.RefreshBeforeStart();
        }
        private string replayStatus="";
        public string ReplayStatus {get=>magicDrops&&!magicDrops.Ready&&!IsReplaying?magicDrops.Status:(replayPreparing||replaySaved&&replayArchive!=null&&!string.IsNullOrEmpty(replayArchive.sessionId))?(replayArchive?.uploadStatus??replayStatus):replayStatus;private set=>replayStatus=value;}
        public ReplayPlayer ReplayPlayback=>replayPlayer;
        public float ReplaySpeed {get=>replaySpeed;set=>replaySpeed=Mathf.Clamp(value,.25f,4);}
        private void BeginRecording(MapData map,ReplayArchive previous=null)
        {
            replayArchive=null;
            replayMap=ReplayJson.Copy(map);replayPending.Clear();replaySaved=false;
#if UNITY_EDITOR
            if(loadingFoundry && !IsOnline) return;
#endif
            if(tvReplay||loadingReplay||IsOnline||LevelEditor.LevelEditorPlaytest.IsActive)return;
            StartReplayRecorder(previous);
        }
        private void StartReplayRecorder(ReplayArchive previous=null)
        {
            replayPreparationIssue=null;
            if(BattleCities.UI.MainMenuApiClient.IsMagicBlock)
            {
                if(!magicDrops)magicDrops=GetComponent<MagicBlockDrops>();
                if(!magicDrops)magicDrops=gameObject.AddComponent<MagicBlockDrops>();
                magicDrops.Prepare(Simulation);
                var loadingNotice=GetComponent<BattleConnectionNotice>();
                if(!loadingNotice)loadingNotice=gameObject.AddComponent<BattleConnectionNotice>();
                loadingNotice.Initialize(this);
            }
            replaySaved=false;
            battleFuelRequestId=previous==null&&BattlePreparation.Ready?BattlePreparation.FuelRequestId:null;
            bool ranked=previous!=null||BattlePreparation.Ready&&!IsOnline&&!BattleCities.UI.MainMenuApiClient.IsMagicBlock&&BattlePreparation.TakeRankedStart();
            if(ranked)
            {
                RankedRules.Configure(Simulation);
                lastRankedShot=queuedInventoryTick=0;
                EnemyFire=true;
                showDebug=false;
            }
            replayRecorder=new ReplayRecorder(Simulation,replayMap,Application.version+(BattleCities.UI.MainMenuApiClient.IsMagicBlock?"+magic":""),backgroundCheckpoints:true);
            // Guests keep battle recordings locally. Do not probe the browser's API cookie here:
            // it may still belong to a previously connected wallet in this browser profile.
            bool walletRecording=BattlePreparation.Ready&&BattlePreparation.OwnerProvider=="wallet";
            replayArchive=new ReplayArchive {replay=replayRecorder.Data,rankedStart=ranked,previousSessionId=previous?.sessionId,fuelRequestId=battleFuelRequestId,apiUrl=walletRecording&&!Simulation.IsTeamBattle?BattlePreparation.ApiUrl:null,
                ownerId=BattlePreparation.Ready?BattlePreparation.OwnerId:null,ownerProvider=BattlePreparation.Ready?BattlePreparation.OwnerProvider:null};
            ReplayStatus="Recording";
            if(ranked||!string.IsNullOrEmpty(replayArchive.apiUrl))
            {
                replayPreparing=true;
                var notice=GetComponent<BattleConnectionNotice>();if(!notice)notice=gameObject.AddComponent<BattleConnectionNotice>();notice.Initialize(this);
                var recorder=replayRecorder;
                BattleReplayService.Instance.StartCoroutine(BattleReplayService.Instance.Prepare(recorder,replayArchive,
                    ()=>this&&replayRecorder==recorder&&!recorder.Finished,
                    ()=>{if(this&&replayRecorder==recorder){replayPreparing=false;replayPreparationIssue=null;ReplayStatus=replayArchive.uploadStatus;}},
                    issue=>{if(this&&replayRecorder==recorder)replayPreparationIssue=issue;}));
            }
        }
        public void StopRecordingForRecovery()
        {
            FinishRecording();ReplayStatus="Recovered match: recording unavailable for this round.";
            if(BattleCities.UI.MainMenuApiClient.IsMagicBlock)
            {
                var drops=GetComponent<MagicBlockDrops>();if(!drops)drops=gameObject.AddComponent<MagicBlockDrops>();
                drops.StopForRecovery(Simulation);
            }
        }
        public void StartOnlineRecording()
        { if(NetworkMatch&&NetworkMatch.Object.HasStateAuthority)StartReplayRecorder(); }
        private void QueueReplayEvent(ReplayEvent e)
        {if(!IsReplaying&&Simulation!=null&&!Simulation.Won&&!Simulation.Lost)replayPending.Enqueue(e);}
        public void EnqueueOnlinePowerup(int slot,string type)
        {if(IsOnline&&NetworkMatch.Object.HasStateAuthority)QueueReplayEvent(new ReplayEvent{kind="powerup",slot=slot,value=type});}
        private void ApplyPendingReplayEvents()
        {
            // Inventory effects can request another pickup. Ranked spawns
            // always belong to the following tick, including those effects.
            int count=IsRankedMatch?replayPending.Count:int.MaxValue;
            while(replayPending.Count>0&&count-- > 0)
            {
                var e=replayPending.Dequeue();replayRecorder?.RecordEvent(e);
                // The claim token is intentionally outside the replay file; playback cannot redeem it.
                if(e.kind=="pickup"&&pendingReplayClaims.TryGetValue(e,out var claim)){Simulation.SpawnPickup(e.value,claim);pendingReplayClaims.Remove(e);}
                else ReplayPlayer.ApplyEvent(Simulation,e);
            }
        }
        private readonly Dictionary<ReplayEvent,string> pendingReplayClaims=new Dictionary<ReplayEvent,string>();
        private void StepRecorded(Command command,IReadOnlyDictionary<int,Command> online=null)
        {
            if(Simulation.Won||Simulation.Lost||!ReplayReady)return;
            if(Simulation.IsMultiplayer&&!Simulation.MatchStarted)return;
            if(!string.IsNullOrEmpty(battleFuelRequestId))
            {BattleFuelReceipt.MarkStarted(replayArchive?.apiUrl,replayArchive?.ownerId,battleFuelRequestId);battleFuelRequestId=null;}
            ApplyPendingReplayEvents();
            // Tick-zero checkpoints retain the historical default, including when
            // the server reseeds a prepared match. The first input run records the
            // chassis ability before any simulation tick, preserving old replays.
            if(online==null&&Simulation.Tick==0)Simulation.EquippedSecondary=InitialSpecial;
            if(IsRankedMatch)
            {
                Simulation.DisableEnemyFire=false;
                Simulation.EquippedSecondary=(SecondaryAttack)(Simulation.SelectedTankTier+1);
                if(command.PowerShot&&!RankedRules.ChargePossible(Simulation.Tick+1,lastRankedShot))
                    command.PowerShot=false;
                if(command.Fire)lastRankedShot=Simulation.Tick+1;
            }
            replayRecorder?.BeforeStep(command,online);
            if(online!=null)Simulation.StepMultiplayer(online);else Simulation.Step(command);
            replayRecorder?.AfterStep();
            if(online!=null && replayRecorder!=null && !replaySaved)CaptureCompeteFrame();
            if(replayRecorder!=null&&replayRecorder.Finished)SaveRecording();
        }
        public void StepOnlineRecorded(IReadOnlyDictionary<int,Command> commands)=>StepRecorded(default,commands);
        private void FinishRecording()
        {
            replayPreparing=false;replayPending.Clear();pendingReplayClaims.Clear();
            if(replayRecorder==null)return;
            replayRecorder.Finish("aborted");SaveRecording();replayRecorder=null;
        }
        private void SaveRecording()
        {
            if(replaySaved||replayRecorder==null||replayRecorder.Data.durationTicks==0)return;
            replaySaved=true;
            try
            {
                if(replayRecorder.Error!=null)throw new InvalidOperationException(replayRecorder.Error);
                BattleScoreCache.Record(replayArchive);
                BattleReplayStore.Save(replayArchive);ReplayStatus=replayRecorder.Data.completion=="truncated"?"Recording limit reached; partial replay saved":"Replay saved";
                if(replayArchive.compete!=null||!string.IsNullOrEmpty(replayArchive.sessionId))BattleReplayService.Instance.Upload(replayArchive);
            }
            catch(Exception e){ReplayStatus="Replay could not be saved: "+e.Message;Debug.LogWarning(ReplayStatus);}
        }
        public void PlayReplay(BattleReplay data)
        {
            if(IsOnline)throw new InvalidOperationException("Leave the online match before watching a replay.");
            ReplayJson.Validate(data);FinishRecording();replayPlayer=null;loadingReplay=true;
            try
            {
                replayLoadingData=data;LoadStageMap(data.levelNumber,ReplayJson.Copy(data.map));
                replayPlayer=new ReplayPlayer(data,Simulation);ReplayStatus=replayPlayer.Error??"Replay";
                paused=false;showDebug=false;replaySpeed=1;accumulator=0;ResetPrimaryFire();
                if(touchControls)touchControls.enabled=false;
            }
            finally {loadingReplay=false;replayLoadingData=null;}
        }
        private BattleReplay replayLoadingData;
        public void RestartReplay(){if(replayPlayer!=null)PlayReplay(replayPlayer.Data);}
        private void TickReplay(float dt)
        {
            if(paused||replayPlayer==null||replayPlayer.Complete||replayPlayer.Error!=null)return;
            accumulator+=dt*replaySpeed;
            int budget=32;
            while(accumulator>=BattleSimulation.StepSeconds&&budget-->0&&!replayPlayer.Complete&&replayPlayer.Error==null)
            {replayPlayer.Step();accumulator-=BattleSimulation.StepSeconds;}
            ReplayStatus=replayPlayer.Error??(replayPlayer.Complete?"Replay complete — state matched":"Replay");
        }
    }
}
