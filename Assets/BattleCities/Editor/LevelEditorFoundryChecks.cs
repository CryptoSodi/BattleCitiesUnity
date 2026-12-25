using System;
using System.Linq;
using BattleCities.Core;
using BattleCities.LevelEditor;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using static BattleCities.LevelEditor.FoundryBrushes;

namespace BattleCities.EditorTools
{
    public static class LevelEditorFoundryChecks
    {
        [MenuItem("Battle Cities/Level Editor/Validate Foundry brushes")]
        public static void Run()
        {
            int count=0;
            void Check(bool ok,string message)
            {
                count++;
                if (!ok) throw new InvalidOperationException("Foundry editor: "+message);
            }
            var go=new GameObject("Foundry test draft") { hideFlags=HideFlags.HideAndDontSave };
            try
            {
                var d=go.AddComponent<LevelEditorDocument>();
                d.BuildPreviews=d.TrackUndo=false;
                d.MapRoot=new GameObject("Elements").transform;
                d.MapRoot.SetParent(go.transform,false);
                d.Import("{}");
                Check(JObject.Parse(d.ToJson())["editor"]["foundry"]==null,"normal drafts remain unthemed");
                d.ToggleFoundryDeck();
                d.Snap=32;
                void Paint(string key,int x,int y)
                {
                    d.ChooseBrush("Foundry:"+key);
                    d.ApplyBrush(x,y);
                    Check(d.Selected && d.Selected.Tile==key && d.Selected.Size==Size(key,32),key+" footprint");
                }
                Paint(Furnace,64,128);
                Paint(Tie,320,128);
                Paint(Plate,384,128);
                Paint(Vent,448,128);
                Paint(Bay,576,256);
                Paint(Brick,256,352);
                d.SetDamageOverride(true); d.SetHealth("3");
                d.Selected.DesignNotes="Custom wall";
                d.ChooseBrush("Terrain:steel"); d.ApplyBrush(32,480);
                d.ChooseBrush("Terrain:lava"); d.ApplyBrush(256,576);
                d.ChooseBrush("Terrain:brick"); d.ApplyBrush(128,160);
                Check(d.At(128,160).Tile==Furnace,"paint cannot split furnace");
                d.ChooseBrush("Foundry:"+Furnace); d.ApplyBrush(800,800);
                Check(d.FoundryPlan().Pieces.Count==6,"out-of-bounds placement rejected");
                d.SetTool("Select");
                Check(d.BeginMove(new Vector2(80,144)) && d.DragMove(new Vector2(80,208)),"drag furnace");
                d.EndMove();
                Check(d.Selected.Y==192,"snapped move");
                string json=d.ToJson();
                d.Import(json);
                Check(d.ToJson()==json && d.FoundryDeck && d.Validate().Count==0,"mixed draft roundtrip");
                var brick=d.Elements.Single(e=>e.Tile==Brick);
                Check(brick.Damage.hitPoints==3 && brick.DesignNotes=="Custom wall","health and notes");
                var sim=new BattleSimulation(d.Export());
                var steel=sim.Terrain.Where(w=>w.Type=="steel" && w.Damage?.invulnerable==true).ToArray();
                Check(steel.Length==44 && sim.Terrain.Count(w=>w.Type=="steel" && w.Damage==null)==1,"steel groups and original steel");
                var shot=new ShotState { X=80,Y=208,PowerShot=true,Damage=3,WallDamage=2 };
                sim.DestroyWall(steel[0],shot);
                Check(steel.All(w=>w.Alive),"power immunity");
                Check(sim.Terrain.Count(w=>w.Type=="lava")==25,"bay plus standard lava");
                Check(!sim.Terrain.Any(w=>w.Bounds.Overlaps(d.Elements.Single(e=>e.Tile==Vent).Bounds)),"vent is cosmetic");
                d.ApplyBrush(144,240,true);
                Check(d.Elements.All(e=>e.Tile!=Furnace) && d.Export().terrain.regions.All(r=>r.width!=192),"erase whole furnace");
                d.Snap=16;d.ApplyBrush(257,353,true);
                Check(d.Elements.Where(e=>e.Tile==Brick).Sum(e=>e.Size.x*e.Size.y)==768,"partial kiln brick erase");
                d.ToggleFoundryDeck();d.Import(d.ToJson());
                Check(!d.FoundryDeck && d.FoundryPlan().Active,"parts with standard ground");
                var sample=AssetDatabase.LoadAssetAtPath<TextAsset>(LevelEditorMapLibrary.Folder+"/foundry-crossing.json");
                d.Import(sample.text);
                Check(d.Validate().Count==0 && d.WidthTiles==15 && d.HeightTiles==13 && d.FoundryDeck,"sample map");
                Check(Keys.All(k=>d.Elements.Any(e=>e.Tile==k)),"sample coverage");
                d.Import("{}");
                Check(!d.FoundryPlan().Active,"standard map clears draft theme");
                Debug.Log("Foundry brushes passed "+count+" checks.");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
