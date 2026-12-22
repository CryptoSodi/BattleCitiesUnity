using System;
using System.Collections.Generic;
using System.Linq;
using BattleCities.Core;
using UnityEditor;
using UnityEngine;

namespace BattleCities.Editor
{
    public static class ChristmasVillageChecks
    {
        static void Require(bool condition,string rule)
        {
            if(!condition)throw new InvalidOperationException("Christmas Village: "+rule);
        }

        [MenuItem("Battle Cities/Christmas Village/Validate arena")]
        public static void Run()
        {
            const int id=CopperFoundryAssets.ChristmasMapId;
            const BattleMode team=BattleMode.TeamBattle;
            const string query="/?mode=2v2&arena=christmas-village";
            const string url="https://test.battlecities.com"+query;
            Require(CopperFoundryAssets.SelectArena(url,team)==id,"opt-in");
            Require(CopperFoundryAssets.SelectArena("https://play.battlecities.com"+query,team)==0
                && CopperFoundryAssets.SelectArena(url+"&arena=ice-hill",team)==0,"site and selection guard");
            foreach(BattleMode mode in Enum.GetValues(typeof(BattleMode)))
                Require(CopperFoundryAssets.Compatible(id,mode,id)==(mode==team)
                    && CopperFoundryAssets.SelectArena(url,mode)==(mode==team?id:0),"mode "+mode);
            foreach(int other in new[]{0,CopperFoundryAssets.MapId,CopperFoundryAssets.WideMapId,
                    CopperFoundryAssets.IceMapId,CopperFoundryAssets.CityMapId,
                    CopperFoundryAssets.NeonMapId,CopperFoundryAssets.MetroMapId})
                Require(!CopperFoundryAssets.Compatible(id,team,other) && !CopperFoundryAssets.Compatible(other,team,id)
                    && CopperFoundryAssets.RoomSuffix(id)!=CopperFoundryAssets.RoomSuffix(other),"pool "+other);
            var kit=AssetDatabase.LoadAssetAtPath<CopperFoundryAssets>(CopperFoundryAssets.AssetPath);
            Require(kit && kit.frostSheet && kit.frost && kit.yule && kit.yule.width==1254 && kit.yule.height==1254
                && kit.village && !ShaderUtil.ShaderHasError(kit.village),"holiday art");
            Require(kit.village.FindPropertyIndex("_West")>=0 && kit.village.FindPropertyIndex("_East")>=0,"pond bindings");
            var map=kit.ReadArena(id);
            Require(kit.ReplayArena(ReplayJson.Hash(map))==id,"replay presentation");
            // Globe = 6x6, four 2x2 braces, four gift stacks of 2x3 cells.
            CopperFoundryChecks.VerifyMatch(kit,map,76);
            var s=new BattleSimulation(map,1);
            s.ConfigureMultiplayer(team);
            for(int i=0;i<4;i++)s.SetParticipant(i,true);
            s.BeginMatch();
            var ice=s.Terrain.Where(w=>w.Type==BattleTerrain.Ice).ToArray();
            Require(ice.Length==42 && ice.All(w=>!w.Solid&&!w.StopsBullet),"traversable ice");
            var tank=s.Player;
            foreach(int x in new[]{36,205,627,796})
                for(int y=282;y<=550;y+=4)
                    Require(s.CanTankOccupy(tank,x,y),"passage "+x+","+y);
            Require(!s.CanTankOccupy(tank,416,416)&&!s.CanTankOccupy(tank,96,288),"cover");
            var players=s.Tanks.Where(t=>t.Player).ToArray();
            Require(players.Length==4,"four spawns");
            var commands=new Dictionary<int,Command>();
            foreach(var p in players)commands[p.Slot]=new Command{Move=p.Slot%2==0?Facing.Up:Facing.Down};
            for(int tick=0;tick<30;tick++)s.StepMultiplayer(commands);
            foreach(var p in players)Require(p.Y>80 && p.Y<752,"clear spawn "+p.Slot);
            tank.X=416;tank.Y=274;commands.Clear();
            commands[0]=new Command{Move=Facing.Right};
            s.StepMultiplayer(commands);commands.Clear();
            float stop=tank.X;
            for(int i=0;i<34;i++)s.StepMultiplayer(commands);
            Require(stop==tank.X && tank.Slide<=0,"grip on snow");
            IceHillChecks.TestSlide(map,104,416,Facing.Right);
            IceHillChecks.TestSlide(map,728,416,Facing.Left);
            CheckDeliveries(map);
            Debug.Log("Christmas Village passed. Santa timing, drop sites, contested pickup, collection, Cover, ponds, spawns, grip, skids, movement prediction, checkpoints, replay and test isolation.");
        }

        static BattleSimulation Round(MapData map,uint seed)
        {
            var s=new BattleSimulation(map);
            s.ConfigureMultiplayer(BattleMode.TeamBattle);
            s.SetReplaySeed(seed);
            for(int i=0;i<4;i++)s.SetParticipant(i,true);
            s.BeginMatch();
            return s;
        }

        static void CheckDeliveries(MapData map)
        {
            var idle=new Dictionary<int,Command>();
            var s=Round(map,381);
            var tank=s.Tanks.First(p=>p.Player);
            var gifts=new HashSet<string>();
            var sites=new HashSet<Vector2Int>();
            int first=-1,dir=0;
            for(int tick=0;tick<48*SleighPass.CycleTicks;tick++)
            {
                var pass=SleighPass.At(381,tick);
                if(!pass.Active || pass.Elapsed!=0)continue;
                if(first>=0)Require(tick-first>=960 && tick-first<=1440 && dir!=pass.Direction,"flight spacing");
                first=tick;dir=pass.Direction;
                Require(s.CanTankOccupy(tank,pass.DropX,pass.DropY),"unreachable gift");
                gifts.Add(pass.Power);
                sites.Add(new Vector2Int(pass.DropX,pass.DropY));
            }
            Require(sites.Count==6 && gifts.Count==4,"flight variety");

            var source=new BattleSimulation(map);
            source.ConfigureMultiplayer(BattleMode.TeamBattle);
            source.SetReplaySeed(381);
            var record=new ReplayRecorder(source,map,"sleigh-check");
            for(int i=0;i<4;i++)source.SetParticipant(i,true);
            source.BeginMatch();
            bool delivered=false;
            for(int i=0;i<700;i++)
            {
                record.BeforeStep(default,idle);source.StepMultiplayer(idle);record.AfterStep();
                delivered|=source.PickupType!=null;
                s.StepMultiplayer(idle);
                if(s.Sleigh.Active && s.Sleigh.Elapsed==s.Sleigh.Land-1)break;
            }
            Require(s.Sleigh.Active && s.PickupType==null && !delivered,"parcel in flight");
            var restored=Round(map,22);
            var occupied=Round(map,33);
            var data=s.SaveNetworkCheckpoint();
            restored.RestoreNetworkCheckpoint(data);
            occupied.RestoreNetworkCheckpoint(data);
            occupied.PickupType="life";occupied.PickupTime=20;
            occupied.PickupX=192;occupied.PickupY=416;
            occupied.StepMultiplayer(idle);
            Require(occupied.PickupType=="life" && occupied.PickupTime>19,"existing pickup retained");
            s.StepMultiplayer(idle);restored.StepMultiplayer(idle);
            Require(s.PickupType==s.Sleigh.Power && s.PickupTime==11 && s.PickupX==s.Sleigh.DropX
                && s.PickupY==s.Sleigh.DropY && s.PickupClaim==null,"landing");
            Require(s.ReplayStateHash()==restored.ReplayStateHash(),"midair host restoration");
            tank.X=s.PickupX;tank.Y=s.PickupY;
            s.StepMultiplayer(idle);
            Require(s.PickupType==null && (tank.SpeedBoost>9 || tank.RapidFire>9 || tank.Shield>9
                || tank.UpgradeLevel>0 || tank.Tier>0),"gift applies to collector");
            for(int i=0;i<70;i++)
            {
                record.BeforeStep(default,idle);source.StepMultiplayer(idle);record.AfterStep();
                delivered|=source.PickupType!=null;
            }
            record.Finish("aborted");
            var replay=new ReplayPlayer(record.Data);
            while(!replay.Complete && replay.Step()){}
            Require(delivered && replay.Complete && replay.Error==null,replay.Error??"gift replay");
        }
    }
}
