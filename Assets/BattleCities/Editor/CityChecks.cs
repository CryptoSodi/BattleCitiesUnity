using System;
using System.Linq;
using System.Collections.Generic;
using BattleCities.Core;
using UnityEditor;
using UnityEngine;

namespace BattleCities.Editor
{
    public static class CityChecks
    {
        static void Require(bool pass,string rule)
        {
            if(!pass)throw new InvalidOperationException("City: "+rule);
        }

        [MenuItem("Battle Cities/City/Validate arena")]
        public static void Run()
        {
            const int id=CopperFoundryAssets.CityMapId;
            const BattleMode team=BattleMode.TeamBattle;
            const string query="/?mode=2v2&arena=city";
            const string url="https://test.battlecities.com"+query;
            Require(CopperFoundryAssets.SelectArena(url,team)==id,"test selection");
            Require(CopperFoundryAssets.SelectArena("https://play.battlecities.com"+query,team)==0
                && CopperFoundryAssets.SelectArena(url+"&arena=ice-hill",team)==0,"site and duplicate filter");
            foreach(BattleMode mode in Enum.GetValues(typeof(BattleMode)))
                Require(CopperFoundryAssets.Compatible(id,mode,id)==(mode==team)
                    && CopperFoundryAssets.SelectArena(url,mode)==(mode==team?id:0),"mode "+mode);
            foreach(int other in new[]{0,CopperFoundryAssets.MapId,CopperFoundryAssets.WideMapId,CopperFoundryAssets.IceMapId})
                Require(!CopperFoundryAssets.Compatible(id,team,other) && !CopperFoundryAssets.Compatible(other,team,id)
                    && CopperFoundryAssets.RoomSuffix(id)!=CopperFoundryAssets.RoomSuffix(other),"pool "+other);

            var kit=AssetDatabase.LoadAssetAtPath<CopperFoundryAssets>(CopperFoundryAssets.AssetPath);
            Require(kit && kit.sheet && kit.enamel && kit.cityBlueprint && kit.piazza && kit.piazza.width==1254 && kit.piazza.height==1254
                && kit.canal && !ShaderUtil.ShaderHasError(kit.canal),"city art");
            var map=kit.ReadArena(id);
            Require(kit.ReplayArena(ReplayJson.Hash(map))==id,"replay art");
            var sim=Ready(map);
            var players=sim.Tanks.Where(t=>t.Player).OrderBy(t=>t.Slot).ToArray();
            Require(players.Length==4 && sim.Width==832 && sim.Height==832,"four spawns");
            var water=sim.Terrain.Where(w=>w.Type=="water").ToArray();
            Require(water.Length>0 && water.All(w=>w.Solid && !w.StopsBullet),"water collision");
            var cover=sim.Terrain.Where(w=>w.Type=="jungle").ToArray();
            Require(cover.Length==32 && cover.All(w=>!w.Solid && !w.StopsBullet),"hedges");
            int[] crossings={120,416,712};
            foreach(var t in players)
            {
                Require(t.X==(t.Slot<2?288:544) && t.Y==(t.Slot%2==0?800:32),"start "+t.Slot);
                var pending=new Queue<Vector2Int>();
                var seen=new HashSet<Vector2Int>();
                pending.Enqueue(new Vector2Int((int)t.X,(int)t.Y));
                while(pending.Count!=0)
                {
                    var a=pending.Dequeue();
                    if(!seen.Add(a))continue;
                    foreach(var v in Directions)
                    {
                        var b=a+8*v;
                        if(!seen.Contains(b) && sim.CanTankOccupy(t,b.x,b.y))pending.Enqueue(b);
                    }
                }
                foreach(int x in crossings)
                    Require(seen.Contains(new Vector2Int(x,416)),"blocked route "+t.Slot+" to "+x);
            }
            foreach(int x in new[]{32,256,576,800})
                Require(!sim.CanTankOccupy(players[0],x,416),"canal leak "+x);
            foreach(int x in crossings)
            foreach(bool down in new[]{true,false})
            {
                var run=Ready(map);
                var driver=run.Player;
                driver.X=x;driver.Y=down?304:528;
                Require(run.CanTankOccupy(driver,driver.X,driver.Y),"approach "+x);
                var input=new Dictionary<int,Command>{{0,new Command{Move=down?Facing.Down:Facing.Up}}};
                for(int i=0;i<180 && (down?driver.Y<528:driver.Y>304);i++)run.StepMultiplayer(input);
                Require(down?driver.Y>=528:driver.Y<=304,"crossing "+x+" to "+driver.Y);
            }
            CheckEagle(map,true);
            CheckEagle(map,false);
            CopperFoundryChecks.VerifyMatch(kit,map,24);
            Debug.Log("City passed. All twelve routes, six bridge drives, water, hedges, cover, HQs, recovery, replay and room isolation.");
        }
        static void CheckEagle(MapData map,bool north)
        {
            var sim=Ready(map);
            var cells=new Dictionary<Vector2Int,Wall>();
            foreach(var wall in sim.Terrain.Where(w=>w.Brick))
            {
                int x=(int)wall.Bounds.X;
                int y=(int)(north?wall.Bounds.Y:sim.Height-wall.Bounds.Bottom);
                if(y<96)cells.Add(new Vector2Int(x,y),wall);
            }
            Require(cells.Count==32,"double wall dimensions");
            for(int y=0;y<96;y+=16)
            for(int x=352;x<480;x+=16)
                Require(cells.ContainsKey(new Vector2Int(x,y))==(y>=64 || x<384 || x>=448),"HQ opening");
            // Each rendered course is a single 16-unit row. An ordinary hit
            // removes the front row without penetrating the one behind it.
            var wallAtFront=cells[new Vector2Int(416,80)];
            sim.DestroyWall(wallAtFront,new ShotState{X=416,Y=wallAtFront.Bounds.Y+8,
                Direction=north?Facing.Up:Facing.Down,WallDamage=1});
            Require(!wallAtFront.Alive && cells[new Vector2Int(416,64)].Alive
                && sim.BaseAlive && sim.RivalBaseAlive,"inner row must hold");
        }

        static readonly Vector2Int[] Directions={Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down};
        static BattleSimulation Ready(MapData map)
        {
            var sim=new BattleSimulation(map,1);
            sim.ConfigureMultiplayer(BattleMode.TeamBattle);
            for(int slot=0;slot<4;slot++)sim.SetParticipant(slot,true);
            sim.BeginMatch();
            return sim;
        }
    }
}
