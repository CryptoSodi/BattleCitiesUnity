using System;
using System.Linq;
using System.Collections.Generic;
using BattleCities.Core;
using BattleCities.Multiplayer;
using UnityEditor;
using UnityEngine;

namespace BattleCities.Editor
{
    public static class NeonCityChecks
    {
        static void Require(bool pass,string rule)
        {
            if(!pass)throw new InvalidOperationException("Cyberphunk City 1: "+rule);
        }
        [MenuItem("Battle Cities/Cyberphunk City 1/Validate arena")]
        public static void Run()
        {
            const int id=CopperFoundryAssets.NeonMapId;
            const BattleMode mode=BattleMode.TeamBattle;
            const string query="/?mode=2v2&arena=cyberphunk-city-1";
            string url="https://test.battlecities.com"+query;
            Require(CopperFoundryAssets.SelectArena(url,mode)==id
                && CopperFoundryAssets.SelectArena(url+"&arena=city",mode)==0
                && CopperFoundryAssets.SelectArena("https://play.battlecities.com"+query,mode)==0,"selection");
            foreach(BattleMode m in Enum.GetValues(typeof(BattleMode)))
                Require(CopperFoundryAssets.Compatible(id,m,id)==(m==mode)
                    && CopperFoundryAssets.SelectArena(url,m)==(m==mode?id:0),"mode "+m);
            foreach(int other in new[]{0,CopperFoundryAssets.MapId,CopperFoundryAssets.WideMapId,
                                       CopperFoundryAssets.IceMapId,CopperFoundryAssets.CityMapId})
                Require(!CopperFoundryAssets.Compatible(id,mode,other)
                    && !CopperFoundryAssets.Compatible(other,mode,id)
                    && CopperFoundryAssets.RoomSuffix(id)!=CopperFoundryAssets.RoomSuffix(other),"pool "+other);
            var kit=AssetDatabase.LoadAssetAtPath<CopperFoundryAssets>(CopperFoundryAssets.AssetPath);
            Require(kit && kit.sheet && kit.neonBlueprint && kit.neon && kit.nightMarket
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
                foreach(int x in new[]{40,216,616,792})
                    Require(seen.Contains(new Vector2Int(x,416)),"lane "+x+" from "+t.Slot);
                Require(seen.Contains(new Vector2Int(416,128)) && seen.Contains(new Vector2Int(416,704)),"HQ routes");
                Require(!sim.CanTankOccupy(t,416,416),"fox club solid");
            }
            CopperFoundryChecks.VerifyMatch(kit,map,157);
            Debug.Log("Cyberphunk City 1 passed. All spawns, center lanes, both HQs, cover, checkpoint, replay and isolation.");
        }
        static readonly Vector2Int[] Directions={Vector2Int.up,Vector2Int.right,Vector2Int.down,Vector2Int.left};
    }
}
