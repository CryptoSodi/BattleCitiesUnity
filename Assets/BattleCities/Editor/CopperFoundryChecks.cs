using System;
using System.Linq;
using System.Collections.Generic;
using BattleCities.Core;
using BattleCities.Multiplayer;
using UnityEngine;
using UnityEditor;

namespace BattleCities.Editor
{
    public static class CopperFoundryChecks
    {
        static void Require(bool ok,string message)
        {
            if(!ok)throw new InvalidOperationException("Copper Foundry: "+message);
        }

        static BattleSimulation Ready(MapData map)
        {
            var sim=new BattleSimulation(map,1);
            sim.ConfigureMultiplayer(BattleMode.TeamBattle);
            sim.RecordVisualEvents();
            for(int i=0;i<4;i++)sim.SetParticipant(i,true);
            sim.BeginMatch();
            return sim;
        }


        static void Split(BattleSimulation s)
        {
            var actions=new Dictionary<int,Command>();
            var gold=s.Tanks.Single(t=>t.Player && t.Slot==0);
            var partner=s.Tanks.Single(t=>t.Player && t.Slot==2);
            // Steer both south players through the two gaps and around the elbows.
            var pair=new[]{gold,partner};
            for(int tick=0;tick<240;tick++)
            {
                foreach(var t in pair)
                {
                    bool west=t.Slot==0;
                    Facing? move=null;
                    if(t.Y>544 && (west?t.X<312:t.X>520))move=west?Facing.Right:Facing.Left;
                    else if(t.Y<=544 && (west?t.X>224:t.X<608))move=west?Facing.Left:Facing.Right;
                    else if(t.Y>416)move=Facing.Up;
                    actions[t.Slot]=new Command{Move=move};
                }
                s.StepMultiplayer(actions);
                if(gold.Y<=416 && partner.Y<=416 && gold.X<=224 && partner.X>=608)return;
            }
            throw new InvalidOperationException($"Split route blocked at {gold.X},{gold.Y} and {partner.X},{partner.Y}");
        }

        static void CheckSteel(BattleSimulation s,int count)
        {
            var steel=s.Terrain.Where(w=>w.Type=="steel").ToArray();
            Require(steel.Length==count,"fixed steel count");
            foreach(var wall in steel)
            {
                Require(wall.Alive && wall.Damage?.invulnerable==true,"missing steel protection "+wall.Id);
                int health=wall.Health;
                foreach(var direction in new[]{Facing.Up,Facing.Right,Facing.Down,Facing.Left})
                foreach(bool power in new[]{false,true})
                    s.DestroyWall(wall,new ShotState{Direction=direction,PowerShot=power,WallDamage=2,Damage=3,
                        X=wall.Bounds.X+16,Y=wall.Bounds.Y+16});
                Require(wall.Alive && wall.Health==health && wall.Solid && wall.StopsBullet,"lost steel "+wall.Id);
            }
            Require(steel.All(w=>w.Alive),"adjacent steel damage");
        }

        public static void Inspect(BattleSimulation s)
        {
            Require(s.Mode==BattleMode.TeamBattle && s.Width==832 && s.Height==832,"wrong map or mode");
            var cells=new HashSet<string>();
            void Region(string type,int x,int y,int w,int h)
            {
                int size=type=="brick"?16:32;
                for(int dx=0;dx<w;dx+=size)
                    for(int dy=0;dy<h;dy+=size)cells.Add($"{type}:{x+dx}:{y+dy}:{size}");
            }
            Region("steel",320,320,192,192);
            Region("steel",352,160,128,64);Region("steel",352,608,128,64);
            foreach(int x in new[]{0,704})Region("lava",x,320,128,192);
            foreach(int x in new[]{96,560})foreach(int y in new[]{160,640})Region("brick",x,y,176,32);
            foreach(int x in new[]{240,560})foreach(int y in new[]{192,576})Region("brick",x,y,32,64);
            foreach(int y in new[]{64,736})Region("brick",352,y,128,32);
            foreach(int x in new[]{352,448})foreach(int y in new[]{0,768})Region("brick",x,y,32,64);
            foreach(var wall in s.Terrain)
            {
                var b=wall.Bounds;
                Require(wall.Alive && b.W==b.H && cells.Remove($"{wall.Type}:{b.X}:{b.Y}:{b.W}"),"terrain mismatch "+wall.Id);
                Require(wall.Solid && wall.StopsBullet==(wall.Type!="lava"),"collision "+wall.Id);
            }
            Require(cells.Count==0 && s.Terrain.Count==284,"missing cells");
            Require(s.BaseBounds.X==384 && s.BaseBounds.Y==768 && s.RivalBaseBounds.X==384 &&
                s.RivalBaseBounds.Y==0 && s.BaseAlive && s.RivalBaseAlive,"HQ anchors");
            for(int slot=0;slot<4;slot++)
            {
                var t=s.Tanks.Single(p=>p.Player && p.Slot==slot);
                Require(t.X==(slot<2?288:544) && t.Y==(slot%2==0?800:32),"start "+slot);
                Require(t.MovementBounds.W==64 && t.MovementBounds.H==64,"tank footprint");
                CheckRoutes(s,t,new[]{slot<2?224:608},new[]{480});
            }
        }

        // Search the live collision grid with the other three tanks present.
        static void CheckRoutes(BattleSimulation s,TankState t,int[] xs,int[] lengths)
        {
            var q=new Queue<Vector2Int>();
            var start=new Vector2Int((int)t.X,(int)t.Y);
            var distance=new Dictionary<Vector2Int,int>{{start,0}};
            var dirs=new[]{Vector2Int.up,Vector2Int.down,Vector2Int.left,Vector2Int.right};
            Require(s.CanTankOccupy(t,start.x,start.y),"blocked spawn "+t.Slot);
            q.Enqueue(start);
            while(q.Count>0)
            {
                var a=q.Dequeue();
                foreach(var d in dirs)
                {
                    var b=a+16*d;
                    if(distance.ContainsKey(b)||!s.CanTankOccupy(t,b.x,b.y))continue;
                    distance[b]=distance[a]+16;
                    q.Enqueue(b);
                }
            }
            for(int i=0;i<xs.Length;i++)
            {
                var goal=new Vector2Int(xs[i],s.Height/2);
                Require(distance.TryGetValue(goal,out int units)&&units==lengths[i],
                    $"slot {t.Slot} route to {goal} expected {lengths[i]}, got {units}");
            }
        }

        static void InspectWide(BattleSimulation s)
        {
            Require(s.Mode==BattleMode.TeamBattle && s.Width==2048 && s.Height==1152,"wide dimensions or mode");
            Require(s.BaseBounds.X==992 && s.BaseBounds.Y==1088 && s.RivalBaseBounds.X==992 &&
                s.RivalBaseBounds.Y==0 && s.BaseAlive && s.RivalBaseAlive,"wide HQs");
            Require(s.Terrain.Count==1004 && s.Terrain.Count(w=>w.Brick)==660 &&
                s.Terrain.Count(w=>w.Type=="lava")==144,"wide terrain count "+s.Terrain.Count);
            var cells=new HashSet<(string,float,float)>();
            foreach(var wall in s.Terrain)
            {
                var b=wall.Bounds;
                int size=wall.Brick?16:32;
                Require(b.W==size && b.H==size && cells.Add((wall.Type,b.X,b.Y)) &&
                    wall.Alive && wall.Solid && wall.StopsBullet==(wall.Type!="lava"),"wide collision "+wall.Id);
            }
            foreach(var wall in s.Terrain)
            {
                var b=wall.Bounds;
                Require(cells.Contains((wall.Type,s.Width-b.Right,b.Y)) &&
                    cells.Contains((wall.Type,b.X,s.Height-b.Bottom)),"asymmetric wall "+wall.Id);
            }
            for(int slot=0;slot<4;slot++)
            {
                var t=s.Tanks.Single(p=>p.Player && p.Slot==slot);
                bool west=slot<2;
                Require(t.X==(west?896:1152) && t.Y==(slot%2==0?1120:32),"wide start "+slot);
                CheckRoutes(s,t,west?new[]{320,704,1344,1728}:new[]{1728,1344,704,320},
                    new[]{1120,1056,1312,1376});
            }
        }

        // Check what was actually assigned to the spawned models. A palette-only
        // test cannot detect a stage passing the wrong slot to Apply.
        static void InspectTankPaint(BattleGame game)
        {
            foreach (var t in game.Simulation.Tanks.Where(t=>t.Alive))
            {
                string id=(t.Player?"Player ":"Enemy ")+t.Id;
                var actor=game.transform.Find("Actors/"+id);
                Require(actor,"missing model "+id);
                var paint=actor.GetComponentsInChildren<MeshRenderer>(true)
                    .SelectMany(r=>r.sharedMaterials).Where(m=>m && m.name=="PrimaryPaint").ToArray();
                var expected=(Color32)BattleTankAppearance.Primary(t,game.Simulation);
                Require(paint.Length>0 && paint.All(m=>((Color32)m.color).Equals(expected)),
                    "inconsistent hull or turret paint on "+id);
            }
        }

        static void InspectPerimeter(BattleGame game)
        {
            var rim=game.GetComponentsInChildren<MeshFilter>().SingleOrDefault(m=>m.name=="Copper perimeter");
            Require(rim && rim.sharedMesh && rim.sharedMesh.subMeshCount==1,"missing or split copper perimeter");
            var bounds=rim.sharedMesh.bounds;
            float width=game.Simulation.Width/64f, height=game.Simulation.Height/64f;
            Require(Mathf.Abs(bounds.center.x-width*.5f)<.01f && Mathf.Abs(bounds.center.z+height*.5f)<.01f &&
                Mathf.Abs(bounds.size.x-width-3.75f)<.02f && Mathf.Abs(bounds.size.z-height-1.8f)<.02f,
                "perimeter does not fit arena");
            Require(!rim.GetComponentInChildren<Collider>(true),"decorative rim collider");
        }

        static void InspectScoreboard(BattleGame game)
        {
            var hud=GameObject.Find("Battle HUD");
            if(!hud || !game.FoundryPractice || game.ResultsVisible)return;
            var canvas=hud.GetComponent<Canvas>();
            var icons=canvas.GetComponentsInChildren<UnityEngine.UI.RawImage>()
                .Where(image=>image.material && image.material.name.StartsWith("Foundry HUD P"))
                .OrderBy(image=>image.rectTransform.anchoredPosition.x).ToArray();
            Require(icons.Length==4,"four scoreboard icons");
            int[] order={0,2,1,3};
            for(int i=0;i<order.Length;i++)
            {
                var colour=(Color)icons[i].material.GetVector("_Paint");
                Require(colour==BattleTankAppearance.PlayerPrimary(order[i]),"scoreboard paint "+order[i]);
            }
            var clock=canvas.GetComponentsInChildren<UnityEngine.UI.Text>()
                .Single(t=>t.text.Contains(":") && -t.rectTransform.anchoredPosition.y<48);
            var rect=clock.rectTransform;
            Require(Mathf.Abs(rect.anchoredPosition.x+rect.rect.width*.5f-canvas.pixelRect.width/canvas.scaleFactor*.5f)<.5f,
                "scoreboard clock centred");
        }

        [MenuItem("Battle Cities/Copper Foundry/Validate arena")]
        public static void Run()
        {
            if (Application.isPlaying)
                foreach (var game in UnityEngine.Object.FindObjectsByType<BattleGame>())
                    if (game.IsFoundry && !game.IsIceHill && !game.IsCity && !game.IsNeonCity) { InspectTankPaint(game); InspectScoreboard(game); InspectPerimeter(game); }
            const BattleMode team=BattleMode.TeamBattle;
            const string query="/?mode=2v2&arena=copper-foundry";
            foreach(string host in new[]{"https://play.battlecities.com","https://magic.battlecities.com",
                "https://test.battlecities.com.invalid","http://test.battlecities.com","https://localhost",
                "https://test.battlecities.com:444","https://other@test.battlecities.com"})
                Require(CopperFoundryAssets.SelectArena(host+query,team)==0 && CopperFoundryAssets.SelectArena(host+query+"-wide",team)==0,host);
            const string test="https://test.battlecities.com";
            Require(CopperFoundryAssets.SelectArena(test+query,team)==CopperFoundryAssets.MapId,"opt in");
            Require(CopperFoundryAssets.SelectArena(test+"/?mode=2v2",team)==0,"default");
            Require(CopperFoundryAssets.SelectArena(test+query+"&arena=other",team)==0,"ambiguous");
            foreach(BattleMode mode in Enum.GetValues(typeof(BattleMode)))
            {
                Require(CopperFoundryAssets.SelectArena(test+query,mode)==(mode==team?CopperFoundryAssets.MapId:0),"mode filter "+mode);
                Require(CopperFoundryAssets.Compatible(CopperFoundryAssets.MapId,mode,CopperFoundryAssets.MapId)==(mode==team),"mode agreement");
                Require(!CopperFoundryAssets.Compatible(0,mode,CopperFoundryAssets.MapId),"standard peer");
                Require(!CopperFoundryAssets.Compatible(CopperFoundryAssets.MapId,mode,1),"ordinary map");
                int wide=CopperFoundryAssets.WideMapId;
                Require(CopperFoundryAssets.SelectArena(test+query+"-wide",mode)==(mode==team?wide:0),"wide mode");
                Require(CopperFoundryAssets.SelectArena(test+query+"-wide&arena=copper-foundry",mode)==0,"conflicting selection");
                Require(CopperFoundryAssets.Compatible(wide,mode,wide)==(mode==team),"horizontal agreement");
                Require(!CopperFoundryAssets.Compatible(0,mode,wide) &&
                    !CopperFoundryAssets.Compatible(CopperFoundryAssets.MapId,mode,wide) &&
                    !CopperFoundryAssets.Compatible(wide,mode,CopperFoundryAssets.MapId),"mixed maps");
            }
            var kit=AssetDatabase.LoadAssetAtPath<CopperFoundryAssets>(CopperFoundryAssets.AssetPath);
            Require(kit && kit.wear && kit.wear.width==512 && kit.hud && kit.hud.width==512 && kit.hud.height==256 && kit.eagle && kit.enamel && !ShaderUtil.ShaderHasError(kit.enamel) &&
                kit.playerIcon && !ShaderUtil.ShaderHasError(kit.playerIcon),"kit or shader");
            foreach(var part in new[]{kit.plate,kit.crossTie,kit.pourBay,kit.smelter,kit.exhaust})
                Require(part && !part.GetComponentInChildren<Collider>(true),"missing module or decorative collider");
            var map=kit.Read();
            var s=Ready(map);
            Inspect(s);
            var input=new Dictionary<int,Command>();
            Split(Ready(map));
            var a=s.Tanks[0];var b=s.Tanks[2];
            a.X=176;a.Y=512;b.X=264;b.Y=512;
            input.Clear();input[0]=input[2]=new Command{Move=Facing.Up};
            for(int i=0;i<15;i++)s.StepMultiplayer(input);
            Require(a.Y<512 && b.Y<512 && !a.MovementBounds.Overlaps(b.MovementBounds),"side by side lane");
            s.Kill(b);input.Clear();
            for(int i=0;i<105;i++)s.StepMultiplayer(input);
            Require(s.Participants[2].Lives==2 && s.Tanks.Any(t=>t.Player&&t.Alive&&t.Slot==2),"respawn");
            VerifyMatch(kit,map,52);
            var wideMap=kit.Read(true);
            InspectWide(Ready(wideMap));
            VerifyMatch(kit,wideMap,200);
            var legacy=kit.Read();
            foreach(var region in legacy.terrain.regions)if(region.type=="steel")region.damage=null;
            Require(kit.MatchesReplay(ReplayJson.Hash(legacy)),"previous replay map");
            Debug.Log("Copper Foundry checks passed. Square (284 cells) and horizontal (1004 cells), routes, HQs, steel, bricks, checkpoint, replay and selection.");
        }

        internal static void VerifyMatch(CopperFoundryAssets kit,MapData map,int steelCount)
        {
            var input=new Dictionary<int,Command>();
            BattleSimulation s;
            foreach(int slot in new[]{0,1})
            {
                s=Ready(map);
                var attacker=s.Tanks.Single(t=>t.Player && t.Slot==slot);
                attacker.X=s.Width/2;attacker.Y=slot==0?128:s.Height-128;
                Require(s.CanTankOccupy(attacker,attacker.X,attacker.Y),"approach HQ "+slot);
                input[slot]=new Command {Fire=true,Aim=slot==0?Facing.Up:Facing.Down};
                for(int i=0;i<180&&!s.Won;i++)s.StepMultiplayer(input);
                input.Clear();
                Require(s.Won && s.IsWinningSlot(slot) && s.BaseAlive==(slot==0) && s.RivalBaseAlive==(slot==1),"HQ "+slot);
            }
            s=Ready(map);
            Require(s.InitialTerrainCount<=BattleNetworkMatch.TerrainWords*32,"Fusion budget");
            CheckSteel(s,steelCount);
            var hit=s.Terrain.First(w=>w.Brick && w.Bounds.X<s.Width/3);
            s.DestroyWall(hit,new ShotState{X=hit.Bounds.X+8,Y=hit.Bounds.Y,Direction=Facing.Down,WallDamage=1});
            Require(!hit.Alive,"brick should break");
            var checkpoint=s.SaveNetworkCheckpoint();
            var restored=Ready(map);
            restored.RestoreNetworkCheckpoint(checkpoint);
            CheckSteel(restored,steelCount);
            Require(restored.Terrain.Any(w=>w.Id==hit.Id&&!w.Alive),"brick repair during recovery");
            for(int i=0;i<90;i++){s.StepMultiplayer(input);restored.StepMultiplayer(input);}
            Require(ReplayJson.Hash(s.ReplayStateData())==ReplayJson.Hash(restored.ReplayStateData()),"checkpoint continuation");
            Require(kit.MatchesReplay(ReplayJson.Hash(map)),"current replay map");
            var playback=new ReplayPlayer(Recording(map));
            while(!playback.Complete&&playback.Step()){}
            Require(playback.Complete,playback.Error??"replay");
        }

        public static BattleReplay Recording(MapData map)
        {
            var sim=new BattleSimulation(map,1);
            sim.ConfigureMultiplayer(BattleMode.TeamBattle);
            var recorder=new ReplayRecorder(sim,map,"foundry-qa");
            for(int i=0;i<4;i++)sim.SetParticipant(i,true);
            sim.BeginMatch();
            var commands=new Dictionary<int,Command>();
            for(int i=0;i<160;i++)
            {
                commands[0]=new Command{Move=i<8?Facing.Right:Facing.Up,Fire=i%40==0};
                recorder.BeforeStep(default,commands);sim.StepMultiplayer(commands);recorder.AfterStep();
            }
            recorder.Finish("aborted");return recorder.Data;
        }
    }
}
