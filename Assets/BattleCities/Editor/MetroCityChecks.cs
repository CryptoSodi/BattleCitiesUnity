using System;
using System.Linq;
using System.Collections.Generic;
using BattleCities.Core;
using BattleCities.Multiplayer;
using UnityEditor;
using UnityEngine;

namespace BattleCities.Editor
{
    public static class MetroCityChecks
    {
        static void Require(bool pass,string rule)
        {
            if(!pass)throw new InvalidOperationException("Cyberphunk City 2: "+rule);
        }
        [MenuItem("Battle Cities/Cyberphunk City 2/Validate arena")]
        public static void Run()
        {
            const int id=CopperFoundryAssets.MetroMapId;
            const BattleMode mode=BattleMode.TeamBattle;
            const string query="/?mode=2v2&arena=cyberphunk-city-2";
            string url="https://test.battlecities.com"+query;
            Require(CopperFoundryAssets.SelectArena(url,mode)==id
                && CopperFoundryAssets.SelectArena(url+"&arena=city",mode)==0
                && CopperFoundryAssets.SelectArena("https://play.battlecities.com"+query,mode)==0,"selection");
            foreach(BattleMode m in Enum.GetValues(typeof(BattleMode)))
                Require(CopperFoundryAssets.Compatible(id,m,id)==(m==mode)
                    && CopperFoundryAssets.SelectArena(url,m)==(m==mode?id:0),"mode "+m);
            foreach(int other in new[]{0,CopperFoundryAssets.MapId,CopperFoundryAssets.WideMapId,
                                       CopperFoundryAssets.IceMapId,CopperFoundryAssets.CityMapId,CopperFoundryAssets.NeonMapId})
                Require(!CopperFoundryAssets.Compatible(id,mode,other)
                    && !CopperFoundryAssets.Compatible(other,mode,id)
                    && CopperFoundryAssets.RoomSuffix(id)!=CopperFoundryAssets.RoomSuffix(other),"pool "+other);
            var kit=AssetDatabase.LoadAssetAtPath<CopperFoundryAssets>(CopperFoundryAssets.AssetPath);
            Require(kit && kit.metroBlueprint && kit.metro && !ShaderUtil.ShaderHasError(kit.metro) && kit.sheet && kit.neonBlueprint && kit.neon && kit.nightMarket
                && kit.nightMarket.width==1254 && kit.nightMarket.height==1254
                && !ShaderUtil.ShaderHasError(kit.neon),"art or shader");
            var map=kit.ReadArena(id);
            Require(kit.ReplayArena(ReplayJson.Hash(map))==id,"replay skin");
            var sim=new BattleSimulation(map,1);
            sim.ConfigureMultiplayer(mode);
            for(int i=0;i<4;i++)sim.SetParticipant(i,true);
            sim.BeginMatch();
            Require(sim.Width==832 && sim.Height==832 && sim.Tanks.Count(t=>t.Player)==4,"board");
            Require(sim.Terrain.Count(t=>t.Brick)==136,"four walls and two double guards");
            foreach(var t in sim.Tanks.Where(t=>t.Player))
            {
                Require(sim.CanTankOccupy(t,t.X,t.Y),"blocked start "+t.Slot);
                var pending=new Queue<Vector2Int>();
                var seen=new HashSet<Vector2Int>();
                pending.Enqueue(new Vector2Int((int)t.X,(int)t.Y));
                while(pending.Count!=0)
                {
                    var a=pending.Dequeue();
                    if(!seen.Add(a))continue;
                    foreach(var v in Directions)
                    {
                        var b=a+v*8;
                        if(!seen.Contains(b) && sim.CanTankOccupy(t,b.x,b.y))pending.Enqueue(b);
                    }
                }
                foreach(int x in new[]{40,224,416,608,792})
                    Require(seen.Contains(new Vector2Int(x,416)),"lane "+x+" from "+t.Slot);
                Require(seen.Contains(new Vector2Int(416,128)) && seen.Contains(new Vector2Int(416,704)),"HQ routes");
                Require(!sim.CanTankOccupy(t,416,320) && !sim.CanTankOccupy(t,416,512),"fox club solid");
            }
            CopperFoundryChecks.VerifyMatch(kit,map,108);
            Require(sim.HasMetro && !new BattleSimulation(kit.ReadArena(CopperFoundryAssets.NeonMapId)).HasMetro,"train isolation");
            VerifyTrains(map);
            Debug.Log("Cyberphunk City 2 passed. All spawns, center lanes, both HQs, cover, checkpoint, replay and isolation.");
        }
        static readonly Dictionary<int,Command> Idle=new Dictionary<int,Command>();
        static BattleSimulation Ready(MapData map,uint seed)
        {
            var s=new BattleSimulation(map);
            s.ConfigureMultiplayer(BattleMode.TeamBattle);
            s.SetReplaySeed(seed);
            for(int i=0;i<4;i++)s.SetParticipant(i,true);
            s.DisableEnemyFire=true;
            s.BeginMatch();
            return s;
        }

        static void VerifyTrains(MapData map)
        {
            var directions=new HashSet<int>();
            var starts=new HashSet<int>();
            for(uint seed=1;seed<=24;seed++)
            {
                int first=0,warnings=0,moving=0;
                for(int tick=1;tick<MetroPass.CycleTicks;tick++)
                {
                    var p=MetroPass.At(seed,tick,832);
                    if(p.Warning)
                    {
                        if(first==0)first=tick;
                        Require(p.Seconds==3-warnings/60,"countdown");
                        warnings++;
                    }
                    if(!p.Crossing)continue;
                    Require(warnings==180 && p.Elapsed==moving++,"warning before entry");
                    if(directions.Add(p.Direction))CheckImpact(map,seed,first,p.Direction);
                }
                Require(moving==144 && warnings==180,"crossing duration");
                starts.Add(first);
            }
            Require(starts.Count>1 && directions.Count==2,"varied times and directions");

            var source=new BattleSimulation(map);
            source.ConfigureMultiplayer(BattleMode.TeamBattle);
            source.SetReplaySeed(381);
            var record=new ReplayRecorder(source,map,"metro-check");
            for(int i=0;i<4;i++)source.SetParticipant(i,true);
            source.BeginMatch();
            bool passed=false;
            for(int i=0;i<1030 && !source.Won;i++)
            {
                record.BeforeStep(default,Idle);source.StepMultiplayer(Idle);record.AfterStep();
                passed|=source.Train.Crossing;
            }
            record.Finish("aborted");
            var replay=new ReplayPlayer(record.Data);
            while(!replay.Complete && replay.Step()){}
            Require(passed && replay.Complete && replay.Error==null,replay.Error??"train replay");
        }

        static void CheckImpact(MapData map,uint seed,int first,int dir)
        {
            var s=Ready(map,seed);
            while(s.Tick<first)s.StepMultiplayer(Idle);
            var victim=s.Tanks.First(t=>t.Player && t.Slot==0);
            victim.X=416;victim.Y=416;victim.Shield=12;
            var safe=s.Tanks.First(t=>t.Player && t.Slot==1);
            safe.X=224;safe.Y=360;
            Require(s.Train.Warning && s.Train.Direction==dir,"match schedule");
            while(s.Tick<first+MetroPass.WarningTicks+48)s.StepMultiplayer(Idle);
            Require(victim.Alive && s.Participants[0].Lives==3,"safe until nose reaches hull");
            var restored=Ready(map,589);
            restored.RestoreNetworkCheckpoint(s.SaveNetworkCheckpoint());
            Require(restored.Train.Head==s.Train.Head && restored.Train.Direction==dir,"mid-pass restoration");
            for(int i=0;i<113;i++)
            {
                s.StepMultiplayer(Idle);restored.StepMultiplayer(Idle);
                if(i==0)Require(!victim.Alive && s.Participants[0].Lives==2,"crush on contact");
            }
            Require(safe.Alive && s.Participants[0].Lives==2 && s.Tanks.Any(t=>t.Player&&t.Slot==0&&t.Alive),"safe edge and single respawn");
            Require(!s.Train.Crossing && s.ReplayStateHash()==restored.ReplayStateHash(),"post-train recovery");
        }

        static readonly Vector2Int[] Directions={Vector2Int.up,Vector2Int.right,Vector2Int.down,Vector2Int.left};
    }
}
