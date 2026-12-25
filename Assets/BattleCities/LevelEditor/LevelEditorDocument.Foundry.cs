using System;
using System.Collections.Generic;
using System.Linq;
using BattleCities.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BattleCities.LevelEditor
{
    // The game reads standard steel, brick and lava. Only the editor needs to
    // know which regions to present as complete meshes, or where vents go.
    public static class FoundryBrushes
    {
        public const string Furnace="smelter", Bay="pourBay", Tie="crossTie", Plate="steelPlate", Brick="kilnBrick", Vent="exhaust";
        public static readonly string[] Keys = { Furnace, Bay, Tie, Plate, Brick, Vent };
        public static string Label(string key) => key switch
        {
            Furnace => "FURNACE", Bay => "LAVA BAY", Tie => "X STEEL",
            Plate => "PLATE", Brick => "KILN BRICK", Vent => "STEAM VENT", _ => null
        };
        public static string Description(string key) => key switch
        {
            Bay => "Lava terrain", Vent => "Walkable steam vent", Brick => "Breakable masonry",
            Furnace or Tie or Plate => "Indestructible steel", _ => ""
        };
        public static Vector2 Size(string key, int snap) => key switch
        {
            Furnace => new Vector2(192,192), Bay => new Vector2(128,192),
            Brick => new Vector2(snap,snap), _ => new Vector2(64,64)
        };
        public static string Terrain(string key) => key switch
        {
            Bay => "lava", Brick => "brick", Furnace or Tie or Plate => "steel", _ => null
        };
        public static bool FixedPiece(LevelElement e) => e.Kind == LevelElementKind.Foundry && e.Tile != Brick;
        public static bool TerrainLayer(LevelElement e) => e.Kind == LevelElementKind.Terrain || e.Kind == LevelElementKind.Foundry;
        public static Region RegionFor(LevelElement e)
        {
            string type = e.Kind == LevelElementKind.Foundry ? Terrain(e.Tile) : e.Tile;
            var damage = e.Kind == LevelElementKind.Foundry && type == "steel" ?
                new MapDamage { invulnerable = true, normalShots = false, powerShots = false } : e.ExportDamage();
            return new Region { type=type, x=e.X, y=e.Y, width=e.Size.x, height=e.Size.y, damage=damage };
        }
    }

    public sealed class FoundryLayout
    {
        public bool Deck;
        public readonly List<(string key, Box box, MapDamage damage)> Pieces = new List<(string, Box, MapDamage)>();
        public bool Active => Deck || Pieces.Count != 0;

        // Indices refer to the ordinary exported terrain list. Vents are
        // decoration, so their positions live entirely in the editor metadata.
        public static FoundryLayout Read(JToken data, MapData map, HashSet<int> claimed = null)
        {
            var layout = new FoundryLayout { Deck = (bool?)data?["deck"] == true };
            if (!(data?["pieces"] is JArray pieces)) return layout;
            var regions = map.terrain?.regions ?? Array.Empty<Region>();
            claimed ??= new HashSet<int>();
            if (pieces.Count > 10000) throw new ArgumentException("Too many Foundry pieces.");
            foreach (var record in pieces)
            {
                string key = (string)record["key"];
                if (key == FoundryBrushes.Vent)
                {
                    layout.Pieces.Add((key,new Box((float)record["x"],(float)record["y"],64,64),null));
                    continue;
                }
                int index = (int?)record["region"] ?? -1;
                if (FoundryBrushes.Label(key) == null || index < 0 || index >= regions.Length ||
                    regions[index].type != FoundryBrushes.Terrain(key) || !claimed.Add(index))
                    throw new ArgumentException("Invalid Foundry terrain reference.");
                var r = regions[index];
                if (r.type == "steel" && r.damage?.invulnerable != true)
                    throw new ArgumentException("Foundry steel must be indestructible.");
                layout.Pieces.Add((key,new Box(r.x,r.y,r.width,r.height),r.damage));
            }
            return layout;
        }
    }

    public sealed partial class LevelEditorDocument
    {
        [HideInInspector] public bool FoundryDeck;
        public void ToggleFoundryDeck()
        {
#if UNITY_EDITOR
            if (TrackUndo) UnityEditor.Undo.RecordObject(this,"Toggle Foundry deck");
#endif
            FoundryDeck = !FoundryDeck;
            FrameMap(); Dirty();
            Status(FoundryDeck ? "Foundry deck and perimeter enabled." : "Original ground restored. Foundry pieces retained.");
        }
        public FoundryLayout FoundryPlan()
        {
            var plan = new FoundryLayout { Deck=FoundryDeck };
            foreach (var e in Elements)
                if (e.gameObject.activeSelf && e.Kind == LevelElementKind.Foundry)
                    plan.Pieces.Add((e.Tile,e.Bounds,null));
            return plan;
        }

        void WriteFoundry(JObject meta)
        {
            var items = new JArray();
            int region = Elements.Count(e => e.gameObject.activeSelf && e.Kind == LevelElementKind.Terrain);
            foreach (var e in Elements.Where(e => e.gameObject.activeSelf && e.Kind == LevelElementKind.Foundry))
            {
                if (e.Tile == FoundryBrushes.Vent)
                {
                    items.Add(new JObject {["key"]=e.Tile, ["x"]=e.X, ["y"]=e.Y});
                    continue;
                }
                items.Add(new JObject {["key"]=e.Tile, ["region"]=region});
                region++;
            }
            if (FoundryDeck || items.Count != 0)
                meta["foundry"] = new JObject {["deck"]=FoundryDeck, ["pieces"]=items};
            else meta.Remove("foundry");
        }
        void RestoreFoundry(FoundryLayout plan)
        {
            FoundryDeck = plan.Deck;
            // Preserve the relative order of both element groups, including
            // per-element design notes and custom damage on kiln bricks.
            foreach (var item in plan.Pieces)
            {
                var b = item.box;
                var e = Create(LevelElementKind.Foundry,item.key,b.X,b.Y,b.W,b.H);
                var damage = item.damage;
                if (item.key == FoundryBrushes.Brick && damage != null)
                { e.OverrideDamage=true; e.Damage=damage.Copy(); }
            }
        }
        static void ValidateFoundry(LevelElement[] all,List<string> errors)
        {
            foreach (var e in all.Where(e => e.Kind == LevelElementKind.Foundry))
            {
                if (FoundryBrushes.Label(e.Tile) == null) errors.Add("Unknown Foundry brush: " + e.Tile);
                if (e.Tile != FoundryBrushes.Brick && e.Size != FoundryBrushes.Size(e.Tile,64))
                    errors.Add(FoundryBrushes.Label(e.Tile) + " needs its original footprint.");
                if (e.X%16 != 0 || e.Y%16 != 0 || e.Size.x%16 != 0 || e.Size.y%16 != 0 || e.Rotation != 0)
                    errors.Add("Keep Foundry pieces aligned to the 16-unit grid without rotation.");
                if (all.Any(other => other != e && (FoundryBrushes.TerrainLayer(other) || other.Kind == LevelElementKind.Base) && e.Bounds.Overlaps(other.Bounds)))
                    errors.Add(FoundryBrushes.Label(e.Tile) + " overlaps terrain or the base. Move or erase the overlap.");
            }
        }
    }
}
