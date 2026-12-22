#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using BattleCities.Core;
using BattleCities.LevelEditor;
using UnityEngine;
using UnityEditor;
using static BattleCities.LevelEditor.FoundryBrushes;

namespace BattleCities
{
    // Only attached to generated preview and sandbox geometry. No registered
    // arena ID, online routing, simulation changes, HUD or player-build assets.
    [ExecuteAlways]
    internal sealed class FoundryDraftView : MonoBehaviour
    {
        public Material Floor { get; private set; }
        public bool HasDeck => Floor;
        readonly HashSet<Vector2Int> masonry = new HashSet<Vector2Int>();
        readonly HashSet<Vector2Int> panels = new HashSet<Vector2Int>();
        readonly HashSet<Vector2Int> bays = new HashSet<Vector2Int>();
        readonly HashSet<int> covered = new HashSet<int>();
        readonly List<Vector3> fires = new List<Vector3>();
        readonly List<Vector3> vents = new List<Vector3>();
        Texture2D mask;
        Color32[] pixels;
        Material enamel;
        FoundryWorks works;
        FoundryFx fx;
        BattleSimulation sim;
        float clock;

        static Material Metal(CopperFoundryAssets kit)
        {
            var material=new Material(kit.enamel) {name="Foundry draft enamel"};
            material.SetTexture("_Sheet",kit.sheet);
            material.SetTexture("_FoundryWear",kit.wear);
            return material;
        }

        public static FoundryDraftView Build(Transform root,BattleSimulation sim,FoundryLayout layout,Material smoke)
        {
            if (!layout.Active) return null;
            var kit=AssetDatabase.LoadAssetAtPath<CopperFoundryAssets>(CopperFoundryAssets.AssetPath);
            if (!kit) throw new System.InvalidOperationException("Copper Foundry artwork is unavailable.");
            var view=root.gameObject.AddComponent<FoundryDraftView>();
            view.Initialize(sim,layout,smoke,kit);
            return view;
        }

        void Initialize(BattleSimulation state, FoundryLayout layout,Material smoke,CopperFoundryAssets kit)
        {
            sim=state;
            int w=(int)sim.Width/64, h=(int)sim.Height/64;
            enamel=Metal(kit);
            mask=new Texture2D(w*12,h*12,TextureFormat.RGBA32,false,true) {wrapMode=TextureWrapMode.Clamp,name="Foundry draft heat and contact"};
            pixels=new Color32[mask.width*mask.height];
            enamel.SetTexture("_Contact",mask);
            enamel.SetVector("_Board",new Vector4(w,h,1,0));
            if (layout.Deck)
            {
                Floor=new Material(enamel) {name="Foundry draft deck"};
                Floor.SetFloat("_Floor",1);
                float x=FoundryWorks.Fit(.98f,w);
                foreach (float z in new[]{.013f,-h-.013f})
                {
                    vents.Add(new Vector3(x,.55f,z));
                    vents.Add(new Vector3(w-x,.55f,z));
                }
            }
            works=new FoundryWorks(transform,enamel,false,w,h,layout.Deck);
            foreach (var (key,box,_) in layout.Pieces)
            {
                Vector3 center=BattleGame.World(box.X+box.W*.5f,box.Y+box.H*.5f);
                if (key==Vent) vents.Add(center+Vector3.up*.12f);
                else
                {
                    var cells=key==Brick ? masonry : key==Bay ? bays : panels;
                    for (int y=Mathf.Max(0,(int)box.Y/16);y<Mathf.Min(h*4,box.Bottom/16);y++)
                    for (int x=Mathf.Max(0,(int)box.X/16);x<Mathf.Min(w*4,box.Right/16);x++)
                        cells.Add(new Vector2Int(x,y));
                    if (key==Bay || key==Furnace) fires.Add(center+Vector3.up*(key==Bay?.17f:.77f));
                }
                if (key!=Brick) Place(kit,transform,enamel,key,center);
            }
            if (smoke) fx=new FoundryFx(transform,sim,smoke,false,vents.ToArray(),fires.ToArray());
        }

        // Every submesh of one module uses the same coordinate system for
        // the fire, hazard stripes, bevels and shadows baked into the shader.
        static void Place(CopperFoundryAssets kit,Transform parent,Material metal,string key,Vector3 center)
        {
            var block=new MaterialPropertyBlock();
            Vector2 reference=key==Bay ? new Vector2(1,6.5f) : key==Tie ? new Vector2(6,3) : new Vector2(6.5f,6.5f);
            block.SetVector("_Module",new Vector4(reference.x-center.x,reference.y+center.z,1,0));
            block.SetFloat("_Heat",key==Furnace?1:0);
            void Part(GameObject source,int x=0,int y=0)
            {
                var go=Instantiate(source,center+new Vector3(x,0,-y),Quaternion.identity,parent);
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    r.sharedMaterial=metal;
                    r.SetPropertyBlock(block);
                }
            }
            if (key==Furnace)
            {
                for(int y=-1;y<=1;y++)
                for(int x=-1;x<=1;x++) Part(x*y==0?kit.plate:kit.crossTie,x,y);
                Part(kit.smelter);
            }
            else Part(key==Bay?kit.pourBay:key==Tie?kit.crossTie:key==Plate?kit.plate:kit.exhaust);
        }

        public static GameObject Thumbnail(string key)
        {
            var go=new GameObject(Label(key));
            var view=go.AddComponent<FoundryDraftView>();
            var kit=AssetDatabase.LoadAssetAtPath<CopperFoundryAssets>(CopperFoundryAssets.AssetPath);
            view.enamel=Metal(kit);
            if (key!=Brick) Place(kit,go.transform,view.enamel,key,Vector3.zero);
            else
            {
                view.works=new FoundryWorks(go.transform,view.enamel,false,13,13,false);
                var region=new Region {type="brick",x=128,y=128,width=96,height=64};
                var data=new MapData {terrain=new Core.TerrainData {regions=new[]{region}}};
                view.works.SyncBricks(new BattleSimulation(data,1),view.covered,
                    new HashSet<Vector2Int>(from x in Enumerable.Range(8,6) from y in Enumerable.Range(8,4) select new Vector2Int(x,y)));
            }
            return go;
        }

        static Vector2Int Cell(Box b) => new Vector2Int((int)b.X/16,(int)b.Y/16);
        public bool HidesSurface(Wall w) => w.Type=="lava" && bays.Contains(Cell(w.Bounds));
        public bool Replaces(Wall w) => covered.Contains(w.Id) || (w.Type=="steel" && panels.Contains(Cell(w.Bounds)));
        public void SyncTerrain()
        {
            covered.Clear();
            works.SyncBricks(sim,covered,masonry);
            System.Array.Clear(pixels,0,pixels.Length);
            foreach(var w in sim.Terrain)
                if (w.Alive && (w.Brick || w.Type=="steel" || HidesSurface(w))) Stamp(w.Bounds,false);
            Stamp(sim.BaseBounds,false);
            foreach (var p in fires)
            {
                float x=p.y>.5f?0:.94f,y=p.y>.5f?0:1.42f;
                Stamp(new Box((p.x-x)*64,(-p.z-y)*64,x*128,y*128),true);
            }
            mask.SetPixels32(pixels);
            mask.Apply(false,false);
        }

        void Stamp(Box box,bool fire)
        {
            const float scale=12f/64;
            int reach=fire?25:5;
            float u=(box.X+box.W*.5f)*scale, v=(box.Y+box.H*.5f)*scale+(fire?0:.93f);
            float w=box.W*.5f*scale, h=box.H*.5f*scale;
            for(int y=Mathf.Max(0,(int)(v-h)-reach);y<Mathf.Min(mask.height,v+h+reach);y++)
            for(int x=Mathf.Max(0,(int)(u-w)-reach);x<Mathf.Min(mask.width,u+w+reach);x++)
            {
                float dx=Mathf.Max(0,Mathf.Abs(x-u)-w), dy=Mathf.Max(0,Mathf.Abs(y-v)-h);
                int index=y*mask.width+x;
                byte value=(byte)((fire?255:217)/(1+(fire?.019f:.44f)*(dx*dx+dy*dy)));
                if (fire) { if (value>pixels[index].g) pixels[index].g=value; }
                else if (value>pixels[index].r) pixels[index].r=value;
            }
        }

        public void Tick(float dt)
        {
            clock+=dt;
            fx?.Tick(dt,true);
            enamel.SetFloat("_Clock",clock);
            if (fx!=null) enamel.SetVector("_Pulse",fx.Pressure);
            if (Floor)
            {
                Floor.SetFloat("_Clock",clock);
                if (fx!=null) Floor.SetVector("_Pulse",fx.Pressure);
            }
        }

        void OnDestroy()
        {
            fx?.Dispose();
            works?.Dispose();
            BattleVisualLifetime.Release(enamel);
            BattleVisualLifetime.Release(Floor);
            BattleVisualLifetime.Release(mask);
        }
    }
}
#endif
