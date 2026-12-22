using System;
using System.Linq;
using System.Collections.Generic;
using BattleCities.Core;
using BattleCities.Multiplayer;
using UnityEditor;
using UnityEngine;

namespace BattleCities.Editor
{
    public static class IceHillChecks
    {
        static void Require(bool condition,string rule)
        {
            if(!condition)throw new InvalidOperationException("Ice Hill: "+rule);
        }

        static BattleSimulation Ready(MapData map)
        {
            var s=new BattleSimulation(map,1);
            s.ConfigureMultiplayer(BattleMode.TeamBattle);
            for(int i=0;i<4;i++)s.SetParticipant(i,true);
            s.BeginMatch();
            return s;
        }

        [MenuItem("Battle Cities/Ice Hill/Validate arena")]
        public static void Run()
        {
            const int id=CopperFoundryAssets.IceMapId;
            const BattleMode team=BattleMode.TeamBattle;
            const string query="/?mode=2v2&arena=ice-hill";
            const string url="https://test.battlecities.com"+query;
            Require(CopperFoundryAssets.SelectArena(url,team)==id,"opt-in");
            Require(CopperFoundryAssets.SelectArena("https://play.battlecities.com"+query,team)==0
                && CopperFoundryAssets.SelectArena(url+"&arena=copper-foundry",team)==0,"site/selection filter");
            foreach(BattleMode mode in Enum.GetValues(typeof(BattleMode)))
                Require(CopperFoundryAssets.Compatible(id,mode,id)==(mode==team)
                    && CopperFoundryAssets.SelectArena(url,mode)==(mode==team?id:0),"mode "+mode);
            foreach(int other in new[]{0,CopperFoundryAssets.MapId,CopperFoundryAssets.WideMapId})
                Require(!CopperFoundryAssets.Compatible(id,team,other) && !CopperFoundryAssets.Compatible(other,team,id)
                    && CopperFoundryAssets.RoomSuffix(id)!=CopperFoundryAssets.RoomSuffix(other),"pool "+other);

            var kit=AssetDatabase.LoadAssetAtPath<CopperFoundryAssets>(CopperFoundryAssets.AssetPath);
            Require(kit && kit.frostSheet && kit.crystalRidge && kit.crystalRidge.width==472
                && kit.crystalRidge.height==170 && kit.frost && !ShaderUtil.ShaderHasError(kit.frost),"frost art");
            var map=kit.ReadArena(id);
            var s=Ready(map);
            Require(kit.ReplayArena(ReplayJson.Hash(map))==id,"replay presentation");
            Require(s.Width==832 && s.Height==832,"field dimensions");
            var ice=s.Terrain.Where(w=>w.Type==BattleTerrain.Ice).ToArray();
            Require(ice.All(w=>!w.Solid&&!w.StopsBullet),"traversable ice");
            for(int y=8;y<832;y+=16)
            for(int x=8;x<832;x+=16)
            {
                bool band=x>80&&x<752&&y>192&&y<640 && (x<160||x>672||y<272||y>560);
                var sample=new Box(x,y,1,1);
                Require(ice.Count(w=>w.Bounds.Overlaps(sample))==(band?1:0),"shoreline "+x+","+y);
                if(band)Require(!s.Terrain.Any(w=>w.Solid&&w.Bounds.Overlaps(sample)),"ice obstruction");
            }
            CopperFoundryChecks.VerifyMatch(kit,map,36);
            DriveFromSpawns(map);
            TestSlide(map,240,232,Facing.Right);
            TestSlide(map,496,600,Facing.Left);
            TestSlide(map,120,336,Facing.Down);
            TestSlide(map,712,496,Facing.Up);
            var commands=new Dictionary<int,Command>();
            var p=s.Player;
            p.X=416;p.Y=320;
            commands[0]=new Command{Move=Facing.Right};
            s.StepMultiplayer(commands);commands.Clear();
            float stopped=p.X;
            for(int i=0;i<35;i++)s.StepMultiplayer(commands);
            Require(p.X==stopped&&p.Slide<=0,"dry ground coast");
            p.X=120;p.Y=416;
            commands[0]=new Command{Move=Facing.Left};
            s.StepMultiplayer(commands);commands.Clear();
            for(int i=0;i<24;i++)s.StepMultiplayer(commands);
            Require(p.X>=80 && p.X<=81,"skid through side wall");
            Debug.Log("Ice Hill passed. Four spawns and lanes, grip, sliding, collision, prediction, checkpoint, replay, pools, cover and HQs.");
        }

        static void DriveFromSpawns(MapData map)
        {
            var s=Ready(map);
            var commands=new Dictionary<int,Command>();
            var players=s.Tanks.Where(t=>t.Player).OrderBy(t=>t.Slot).ToArray();
            Require(players.Length==4,"spawn count");
            // All four tanks take the inside passage between the low wall and the brace.
            for(int tick=0;tick<160;tick++)
            {
                foreach(var p in players)
                {
                    bool left=p.Slot<2;
                    var towardSide=left?Facing.Left:Facing.Right;
                    var inward=(p.Slot%2)==0?Facing.Up:Facing.Down;
                    commands[p.Slot]=new Command{Move=(left?p.X>216:p.X<616)?towardSide:inward};
                }
                s.StepMultiplayer(commands);
                if(players.All(p=>p.Slide>0))return;
            }
            throw new InvalidOperationException("Ice Hill: spawn route blocked.");
        }

        internal static void TestSlide(MapData map,float x,float y,Facing direction)
        {
            var s=Ready(map);
            var p=s.Player;
            p.X=x;p.Y=y;
            var commands=new Dictionary<int,Command>{{0,new Command{Move=direction}}};
            s.StepMultiplayer(commands);
            Require(p.Slide==.5f,"skid missing on "+direction);
            commands.Clear();
            var predicted=NetTankState.From(p).ToState();
            var copy=Ready(map);
            copy.RestoreNetworkCheckpoint(s.SaveNetworkCheckpoint());
            float startX=p.X,startY=p.Y;
            for(int i=0;i<36;i++)
            {
                s.PredictMovement(predicted,default);
                s.StepMultiplayer(commands);
                copy.StepMultiplayer(commands);
                Require(predicted.X==p.X&&predicted.Y==p.Y&&predicted.Slide==p.Slide,"prediction "+direction);
                Require(copy.Player.X==p.X&&copy.Player.Y==p.Y&&copy.Player.Slide==p.Slide,"checkpoint "+direction);
            }
            float distance=Math.Abs(p.X-startX)+Math.Abs(p.Y-startY);
            Require(Math.Abs(distance-p.Speed*.5f)<.1f && p.Slide<=0,"stopping distance "+distance);
        }
    }
}
