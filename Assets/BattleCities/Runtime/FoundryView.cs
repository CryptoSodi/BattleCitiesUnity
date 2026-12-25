#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using System;
using System.Collections.Generic;
using BattleCities.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace BattleCities
{
    /// Stage-owned rendering only. Collision and damage stay in BattleSimulation.
    interface ITestArenaView : IDisposable
    {
        void SyncTerrain();
        bool Replaces(Wall wall);
        void Tick(float dt, Light sun);
    }

    sealed class FoundryView : ITestArenaView
    {
        readonly Transform root;
        readonly BattleSimulation state;
        readonly BattleWeather weather;
        readonly bool clouds, rain, cycle, lite;
        readonly float timeOfDay;
        readonly Material metal, floor;
        readonly Mesh deck;
        public readonly bool Wide;
        readonly int maskWidth, maskHeight;
        readonly Box innerGrate;
        readonly int grateCells;
        readonly Texture2D contact;
        readonly Color32[] mask;
        readonly GameObject grate;
        readonly FoundryFx fx;
        readonly FoundryWorks works;
        static readonly int Pulse=Shader.PropertyToID("_Pulse");
        readonly Light heat;
        readonly List<Panel> panels = new List<Panel>(13);
        readonly HashSet<int> covered = new HashSet<int>();
        float clock;
        static readonly int Clock = Shader.PropertyToID("_Clock");
        static readonly int Heat = Shader.PropertyToID("_Heat");

        sealed class Panel
        {
            public GameObject Model;
            public int Required;
            // Checkpoint recovery replaces Wall instances in the same terrain order.
            public readonly List<int> Cells = new List<int>(4);
        }

        public FoundryView(Transform parent, BattleSimulation simulation, CopperFoundryAssets kit,
            BattleWeather climate, Material smoke, MapData map)
        {
            root = parent;
            state = simulation;
            int width=map.field.widthTiles, height=map.field.heightTiles;
            Wide=width==32 && height==18;
            float cx=width*.5f, cy=height*.5f;
            float scale=Wide?2:1;
            innerGrate=new Box((cx-scale)*64,(cy-scale)*64,scale*128,scale*128);
            grateCells=(int)(16*scale*scale);
            maskWidth=width*12; maskHeight=height*12;
            mask=new Color32[maskWidth*maskHeight];
            weather = climate;
            clouds = weather.Clouds; rain = weather.Rain; cycle = weather.Cycle; timeOfDay = weather.TimeOfDay;
            weather.Cycle = weather.Clouds = weather.Rain = false;
            weather.TimeOfDay = .435f;
            lite = Application.isMobilePlatform || RuntimePlatformInfo.UsesTouchGameplay ||
                   SystemInfo.graphicsMemorySize < 2000 || Screen.height < 550;
            metal = new Material(kit.enamel) {name="Foundry enamel", enableInstancing=SystemInfo.supportsInstancing};
            metal.SetTexture("_Sheet", kit.sheet);
            metal.SetTexture("_FoundryWear",kit.wear);
            if(Wide)metal.SetVector("_Board",new Vector4(width,height,0,1));
            floor = new Material(metal) {name="Foundry deck"};
            floor.SetFloat("_Floor", 1);
            contact = new Texture2D(maskWidth,maskHeight,TextureFormat.RGBA32,false,true)
                {wrapMode=TextureWrapMode.Clamp,name="Foundry contact"};
            floor.SetTexture("_Contact",contact);
            deck = new Mesh {name="Foundry floor"};
            deck.vertices = new[]{new Vector3(-32,-.023f,16), new Vector3(width+32,-.023f,16),
                                  new Vector3(width+32,-.023f,-height-16), new Vector3(-32,-.023f,-height-16)};
            deck.triangles = new[]{0,1,2,0,2,3};
            deck.RecalculateNormals();
            var deckObject = new GameObject("Steel plate deck",typeof(MeshFilter),typeof(MeshRenderer));
            deckObject.transform.SetParent(root,false);
            deckObject.GetComponent<MeshFilter>().sharedMesh = deck;
            var renderer = deckObject.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = floor;
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            var center=new Vector3(cx,0,-cy);
            var fires=Wide ? new List<Vector3>() : null;
            foreach (var region in map.terrain.regions)
            {
                var midpoint=BattleGame.World(region.x+region.width/2,region.y+region.height/2);
                if (region.type == "lava")
                {
                    Place(kit.pourBay,midpoint,midpoint,new Vector2(1,6.5f),region.width/128,region.height/192);
                    fires?.Add(midpoint+Vector3.up*.17f);
                }
                if (region.type != "steel") continue;
                // The hearth always has nine face plates. Its footprint is
                // six tiles across in the horizontal blueprint, three in the square.
                bool hearth=midpoint==center;
                float step=hearth?64*scale:64;
                for (float x=region.x; x<region.x+region.width; x+=step)
                for (float y=region.y; y<region.y+region.height; y+=step)
                {
                    Vector3 p=BattleGame.World(x+step*.5f,y+step*.5f);
                    bool plain=hearth && (p.x==cx || p.z==-cy);
                    var group = new Panel
                    {
                        Model=Place(plain?kit.plate:kit.crossTie,p,hearth?center:p,
                            hearth?new Vector2(6.5f,6.5f):new Vector2(6,3),step/64,step/64),
                        Required=(int)(step*step/1024)
                    };
                    var tile = new Box(x,y,step,step);
                    for(int index=0; index<state.Terrain.Count; index++)
                    {
                        var cell=state.Terrain[index];
                        if(cell.Type=="steel" && tile.Overlaps(cell.Bounds)) group.Cells.Add(index);
                    }
                    panels.Add(group);
                }
            }
            grate=Place(kit.smelter,center,center,new Vector2(6.5f,6.5f),scale,scale);
            fires?.Add(center+Vector3.up*.77f);
            works=new FoundryWorks(root,metal,lite,width,height,wide:Wide);
            if (!lite)
            {
                heat = new GameObject("Molten bounce",typeof(Light)).GetComponent<Light>();
                heat.transform.SetParent(root,false);
                heat.transform.position = center+Vector3.up*1.04f;
                heat.type = LightType.Point; heat.color = new Color(1,.32f,.06f);
                heat.range = 3.6f*scale; heat.shadows = LightShadows.None;
            }
            fx = new FoundryFx(root,state,smoke,lite,placedFires:fires?.ToArray());
        }

        GameObject Place(GameObject model, Vector3 position, Vector3 center, Vector2 reference,float w,float h)
        {
            var obj = UnityEngine.Object.Instantiate(model, position, Quaternion.identity,root);
            MaterialPropertyBlock block=null;
            if (Wide)
            {
                obj.transform.localScale=Vector3.Scale(obj.transform.localScale,new Vector3(w,1,h));
                block=new MaterialPropertyBlock();
                block.SetVector("_Module",new Vector4(reference.x-center.x/w,reference.y+center.z/h,1/w,1/h));
            }
            foreach (var renderer in obj.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.sharedMaterial = metal;
                if(block!=null)renderer.SetPropertyBlock(block);
            }
            return obj;
        }

        // A panel replaces only complete steel cells. Legacy damage instantly
        // restores the approved individual steel mesh for every surviving cell.
        public void SyncTerrain()
        {
            Array.Clear(mask,0,mask.Length);
            foreach(var wall in state.Terrain)
                if (wall.Alive && (wall.Brick || wall.Type=="steel" || wall.Type=="lava")) Contact(wall.Bounds);
            Contact(state.BaseBounds);Contact(state.RivalBaseBounds);
            contact.SetPixels32(mask);contact.Apply(false,false);
            covered.Clear();
            works.SyncBricks(state,covered);
            int core = 0;
            foreach (var panel in panels)
            {
                bool intact = panel.Cells.Count == panel.Required;
                foreach (var index in panel.Cells) intact &= state.Terrain[index].Alive;
                panel.Model.SetActive(intact);
                if (!intact) continue;
                foreach (var index in panel.Cells)
                {
                    var cell=state.Terrain[index];
                    covered.Add(cell.Id);
                    if (innerGrate.Overlaps(cell.Bounds)) core++;
                }
            }
            // The octagon sits inside the central two thirds. Perimeter
            // damage alone leaves the grate in place.
            bool hot = core == grateCells;
            grate.SetActive(hot);
            if (heat) heat.enabled = hot;
            floor.SetFloat(Heat,hot?1:0);
            metal.SetFloat(Heat,hot?1:0);
        }

        // Stamp the current living geometry only on rebuild, never every frame.
        void Contact(Box b)
        {
            float u=(b.X+b.W*.5f)/64*12, v=(b.Y+b.H*.5f)/64*12;
            float w=b.W/64*6, h=b.H/64*6;
            for (int y=Mathf.Max(0,(int)(v-h)-4); y<Mathf.Min(maskHeight,v+h+6);y++)
            for (int x=Mathf.Max(0,(int)(u-w)-4); x<Mathf.Min(maskWidth,u+w+5);x++)
            {
                float dx=Mathf.Max(0,Mathf.Abs(x-u)-w);
                float dy=Mathf.Max(0,Mathf.Abs(y-v-.93f)-h);
                byte value=(byte)(217/(1+.44f*(dx*dx+dy*dy)));
                int pixel=y*maskWidth+x;
                if(value>mask[pixel].r)mask[pixel].r=value;
            }
        }

        public bool Replaces(Wall wall) => covered.Contains(wall.Id);
        public void Tick(float dt,Light sun)
        {
            clock += dt;
            metal.SetFloat(Clock,clock);
            floor.SetFloat(Clock,clock);
            LightDeck(sun);
            if (heat) heat.intensity=3.2f+.32f*Mathf.Sin(clock*6.8f)+.16f*Mathf.Sin(clock*14);
            fx.Tick(dt,grate.activeSelf);
            metal.SetVector(Pulse,fx.Pressure);
            floor.SetVector(Pulse,fx.Pressure);
        }

        internal static void LightDeck(Light sun)
        {
            sun.color = new Color(.94f,.97f,1f);
            sun.intensity = 1.4f;
            sun.shadowStrength = .76f;
            sun.transform.rotation = Quaternion.Euler(62,-28,0);
        }

        public void Dispose()
        {
            fx.Dispose();
            works.Dispose();
            if (weather)
            {
                weather.Clouds=clouds; weather.Rain=rain; weather.Cycle=cycle; weather.TimeOfDay=timeOfDay;
            }
            BattleVisualLifetime.Release(floor);
            BattleVisualLifetime.Release(metal);
            BattleVisualLifetime.Release(deck);
            BattleVisualLifetime.Release(contact);
        }
    }
}
#endif
