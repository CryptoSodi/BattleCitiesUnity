#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using System.Collections.Generic;
using BattleCities.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace BattleCities
{
    // A presentation layer only. Cover, breakage, spawns, input and scoring all
    // remain owned by the same 2v2 simulation that supplies the minimap.
    sealed class NeonCityView : ITestArenaView
    {
        const int Density=20, Size=13*Density;
        readonly BattleSimulation state;
        readonly BattleWeather weather;
        readonly bool clouds,rain,cycle;
        readonly float time;
        readonly Material market,brick;
        readonly Mesh street,buildings;
        readonly Texture2D spill;
        readonly Color32[] lighting=new Color32[Size*Size];
        readonly FoundryWorks masonry;
        readonly MetroView railway;
        readonly HashSet<int> covered=new HashSet<int>();
        static readonly int Clock=Shader.PropertyToID("_Clock");
        float clock;

        public NeonCityView(Transform root,BattleSimulation sim,CopperFoundryAssets kit,
                            BattleWeather climate,Material particles,MapData map)
        {
            state=sim;
            weather=climate;
            clouds=weather.Clouds;rain=weather.Rain;cycle=weather.Cycle;time=weather.TimeOfDay;
            weather.Cycle=weather.Clouds=weather.Rain=false;
            weather.TimeOfDay=.415f;
            market=new Material(kit.neon){name="Cyberphunk • storefronts and rain"};
            market.SetTexture("_Signs",kit.nightMarket);
            spill=new Texture2D(Size,Size,TextureFormat.RGBA32,false,true)
                {name="Cyberphunk • reflected lights and contact",wrapMode=TextureWrapMode.Clamp};
            market.SetTexture("_Spill",spill);
            brick=new Material(kit.enamel){name="Cyberphunk • breakable masonry"};
            brick.SetTexture("_Sheet",kit.sheet);
            masonry=new FoundryWorks(root,brick,false,perimeter:false);
            street=Batch(root,"Cyberphunk • asphalt",false);
            buildings=Batch(root,"Cyberphunk • night market",true);
            var mesh=new NeonCityMesh(Reflect);
            mesh.Street(street);
            mesh.Market(buildings,map,sim.HasMetro);
            if(sim.HasMetro)
            {
                market.SetFloat("_Railway",1);
                railway=new MetroView(root,sim,kit);
            }
            foreach(var stack in mesh.Vents)Steam(root,particles,stack);
        }

        Mesh Batch(Transform root,string label,bool cast)
        {
            var go=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(root,false);
            var mesh=new Mesh{name=label};
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=market;
            if(!cast)renderer.shadowCastingMode=ShadowCastingMode.Off;
            return mesh;
        }

        // Bake elongated light footprints once instead of a separate light
        // or reflection pass for every shop. The shader distorts this on wet asphalt.
        void Reflect(float cx,float cy,float width,float depth,Color color)
        {
            int left=Mathf.Max(0,Mathf.FloorToInt((cx-width)*Density));
            int top=Mathf.Max(0,Mathf.FloorToInt((cy-depth)*Density));
            int right=Mathf.Min(Size,Mathf.CeilToInt((cx+width)*Density));
            int bottom=Mathf.Min(Size,Mathf.CeilToInt((cy+depth)*Density));
            for(int y=top;y<bottom;y++)
            for(int x=left;x<right;x++)
            {
                float u=((x+.5f)/Density-cx)/width,v=((y+.5f)/Density-cy)/depth;
                float f=Mathf.Max(0,1-u*u-v*v);
                float gain=f*f*(.34f+.66f*f*f*f);
                int i=y*Size+x;
                lighting[i]=(Color)lighting[i]+color*gain;
            }
        }

        public bool Replaces(Wall w)=>covered.Contains(w.Id);

        public void SyncTerrain()
        {
            covered.Clear();
            masonry.SyncBricks(state,covered);
            for(int i=0;i<lighting.Length;i++)lighting[i].a=0;
            foreach(var w in state.Terrain)
            {
                if(!w.Alive)continue;
                if(w.Type=="steel" && w.Damage?.invulnerable==true)covered.Add(w.Id);
                if(w.Solid)Contact(w.Bounds);
            }
            if(state.BaseAlive)Contact(state.BaseBounds);
            if(state.RivalBaseAlive)Contact(state.RivalBaseBounds);
            spill.SetPixelData(lighting,0);
            spill.Apply(false,false);
        }

        void Contact(Box box)
        {
            const float scale=Density/64f;
            float x0=box.X*scale,y0=box.Y*scale+1.36f;
            float x1=x0+box.W*scale,y1=y0+box.H*scale;
            for(int y=Mathf.Max(0,(int)y0-6);y<Mathf.Min(Size,y1+6);y++)
            for(int x=Mathf.Max(0,(int)x0-6);x<Mathf.Min(Size,x1+6);x++)
            {
                float u=x+.5f-Mathf.Clamp(x+.5f,x0,x1),v=y+.5f-Mathf.Clamp(y+.5f,y0,y1);
                float f=Mathf.Clamp01(1-(u*u+v*v)/32);
                int k=y*Size+x;
                lighting[k].a=(byte)Mathf.Max(lighting[k].a,245*f*f);
            }
        }

        static void Steam(Transform root,Material particles,Vector3 vent)
        {
            if(!particles)return;
            var go=new GameObject("Market steam",typeof(ParticleSystem));
            go.transform.SetParent(root,false);
            go.transform.localPosition=vent;
            var ps=go.GetComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var m=ps.main;
            m.loop=true;m.prewarm=true;m.duration=3;m.startSpeed=0;
            m.startLifetime=new ParticleSystem.MinMaxCurve(.65f,1.03f);
            m.startSize=new ParticleSystem.MinMaxCurve(.22f,.48f);
            m.startColor=new Color(.82f,.72f,1,.55f);m.maxParticles=24;
            var emission=ps.emission;emission.rateOverTime=19;
            var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.038f;
            var wind=ps.velocityOverLifetime;wind.enabled=true;
            wind.x=new ParticleSystem.MinMaxCurve(-.14f,.22f);
            wind.y=new ParticleSystem.MinMaxCurve(.86f,1.37f);
            wind.z=new ParticleSystem.MinMaxCurve(.18f,.37f);
            var size=ps.sizeOverLifetime;size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.44f,1,1.57f));
            var fade=ps.colorOverLifetime;fade.enabled=true;
            var g=new Gradient();
            g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(new Color(.41f,.67f,.98f),1)},
                      new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.88f,.23f),new GradientAlphaKey(0,1)});
            fade.color=g;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial=particles;
            ps.Play();
        }

        public void Tick(float dt,Light sun)
        {
            railway?.Tick();
            clock+=dt;
            market.SetFloat(Clock,clock);
            sun.color=new Color(.91f,.88f,1);
            sun.intensity=1.56f;
            sun.shadowStrength=.72f;
            sun.transform.rotation=Quaternion.Euler(61,-159,0);
        }

        public void Dispose()
        {
            railway?.Dispose();
            masonry.Dispose();
            if(weather)
            {
                weather.Clouds=clouds;weather.Rain=rain;weather.Cycle=cycle;weather.TimeOfDay=time;
            }
            BattleVisualLifetime.Release(street);
            BattleVisualLifetime.Release(buildings);
            BattleVisualLifetime.Release(spill);
            BattleVisualLifetime.Release(market);
            BattleVisualLifetime.Release(brick);
        }
    }
}
#endif
