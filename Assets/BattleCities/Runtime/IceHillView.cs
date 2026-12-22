#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using System.Collections.Generic;
using BattleCities.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace BattleCities
{
    sealed class IceHillView : ITestArenaView
    {
        const int Size=13, Grid=Size*4, Pixels=Size*16;
        readonly BattleSimulation state;
        readonly BattleWeather weather;
        readonly bool clouds,rain,cycle;
        readonly float time;
        readonly Mesh floor, scenery, caps, prints, halos;
        readonly Material frost, printMaterial;
        readonly Texture2D contact, printAtlas;
        readonly byte[] shadow=new byte[Pixels*Pixels];
        readonly HashSet<int> covered=new HashSet<int>();
        readonly bool[] cells=new bool[Grid*Grid];
        readonly IceHillMesh powder=new IceHillMesh();
        readonly FoundryWorks bricks;
        readonly ChristmasVillage village;
        readonly SantaView santa;
        static readonly int Clock=Shader.PropertyToID("_Clock");
        float clock;

        static Mesh Batch(Transform parent,string name,Material material,bool cast=true)
        {
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(parent,false);
            var mesh=new Mesh { name=name };
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            if(!cast)renderer.shadowCastingMode=ShadowCastingMode.Off;
            return mesh;
        }

        public IceHillView(Transform root,BattleSimulation sim,CopperFoundryAssets kit,
                           BattleWeather climate,Material particles,MapData map,bool christmas=false)
        {
            state=sim;
            weather=climate;
            clouds=weather.Clouds;rain=weather.Rain;cycle=weather.Cycle;time=weather.TimeOfDay;
            weather.Cycle=weather.Clouds=weather.Rain=false;
            weather.TimeOfDay=.445f;
            contact=new Texture2D(Pixels,Pixels,TextureFormat.R8,false,true)
                {name="Ice Hill contact",wrapMode=TextureWrapMode.Clamp};
            frost=new Material(kit.frost){name="Ice Hill powder and glass"};
            frost.SetTexture("_Frost",kit.frostSheet);
            frost.SetTexture("_Ridge",kit.crystalRidge);
            frost.SetTexture("_Contact",contact);
            var builder=new IceHillMesh();
            var regions=map.terrain.regions;
            if(christmas)
            {
                village=new ChristmasVillage(kit,map,contact,builder);
                halos=Batch(root,"Christmas Village - lantern glow",village.Glow,false);
                village.UploadGlow(halos);
                floor=Batch(root,"Christmas Village - globe, gifts and ponds",village.Paint,false);
                village.Upload(floor);
                santa=new SantaView(root,state,village);
                scenery=Batch(root,"Christmas Village - cabins and snowy timber",frost);
            }
            else
            {
                // One continuous world-space surface across the four pieces. Outer
                // and inner shoreline come from the actual movement rectangles.
                var north=regions[0];var south=regions[1];var west=regions[2];var east=regions[3];
                frost.SetVector("_Outer",new Vector4(north.x,north.y,north.x+north.width,south.y+south.height)/64f);
                frost.SetVector("_Inner",new Vector4(west.x+west.width,west.y,east.x,west.y+west.height)/64f);
                floor=Batch(root,"Snowfield and frozen circuit",frost,false);
                floor.vertices=new[]{new Vector3(-32,-.019f,16),new Vector3(45,-.019f,16),
                                      new Vector3(45,-.019f,-29),new Vector3(-32,-.019f,-29)};
                floor.triangles=new[]{0,1,2,0,2,3};
                floor.colors32=new Color32[4];
                floor.RecalculateNormals();
                floor.UploadMeshData(true);

                scenery=Batch(root,"Ice Hill mountains and snow cliffs",frost);
                builder.Border(Size);
                foreach(var r in regions)
                {
                    if(r.type!="steel")continue;
                    float y=(r.y+r.height*.5f)/64f;
                    if(r.width>64)builder.CrystalLedge(r.x/64f,y,r.width/64f);
                    else builder.Brace((r.x+r.width*.5f)/64f,y);
                }
            }
            builder.Upload(scenery);
            scenery.UploadMeshData(true);
            bricks=new FoundryWorks(root,frost,false,perimeter:false);
            caps=Batch(root,"Snow on breakable walls",frost);
            caps.MarkDynamic();
            printAtlas=PrintAtlas();
            printMaterial=new Material(particles){name="Ice Hill tracks"};
            printMaterial.SetTexture("_BaseMap",printAtlas);
            prints=Batch(root,"Tread marks on snow and ice",printMaterial,false);
            prints.MarkDynamic();
            BuildPrints();
            Snowfall(root,particles);
        }

        // One atlas and mesh for the soft contact patches and the two tread strips.
        // One shoe per 9 simulation pixels keeps the spacing independent of frame rate.
        const int MaxTanks=16, Capacity=512;
        const float Pitch=9f/64, Lifetime=6f;
        struct Trail
        {
            public TankState tank;
            public Vector3 last;
            public float remainder;
        }
        readonly Trail[] trails=new Trail[MaxTanks];
        readonly float[] born=new float[Capacity];
        readonly Vector3[] corners=new Vector3[(MaxTanks+Capacity*2)*4];
        readonly Color32[] tint=new Color32[(MaxTanks+Capacity*2)*4];
        int cursor, lastTick=-1;

        static Texture2D PrintAtlas()
        {
            var tex=new Texture2D(64,32,TextureFormat.RGBA32,true)
                { name="Powder and ice impressions",wrapMode=TextureWrapMode.Clamp };
            for(int y=0;y<32;y++)
            for(int x=0;x<32;x++)
            {
                float u=(x-15.5f)/15.5f,v=(y-15.5f)/15.5f;
                float shadow=Mathf.Clamp01(1-Mathf.Sqrt(u*u+v*v));
                tex.SetPixel(x,y,new Color(1,1,1,shadow*shadow));
                // Bent grouser with a shallow continuous groove and a raised frost lip.
                float side=Mathf.Abs(u);
                float across=v-.36f*side+.17f;
                float bar=Mathf.Clamp01((.52f-Mathf.Abs(across)) * 6);
                float lip=Mathf.Clamp01(1-Mathf.Abs(across-.58f)*5);
                float edge=Mathf.Clamp01((1-side)*6);
                var c=Color.Lerp(new Color(.025f,.18f,.38f),new Color(.88f,1,1),lip);
                c.a=edge*(.24f+.7f*Mathf.Max(bar,lip));
                tex.SetPixel(x+32,y,c);
            }
            tex.Apply(true,true);
            return tex;
        }

        void BuildPrints()
        {
            var uv=new Vector2[corners.Length];
            var indices=new int[corners.Length/4*6];
            for(int i=0;i<corners.Length;i+=4)
            {
                float u=i<MaxTanks*4?0:.5f;
                uv[i]=new Vector2(u,1);uv[i+1]=new Vector2(u+.5f,1);
                uv[i+2]=new Vector2(u+.5f,0);uv[i+3]=new Vector2(u,0);
                int j=i/4*6;
                indices[j]=i;indices[j+1]=i+1;indices[j+2]=i+2;
                indices[j+3]=i;indices[j+4]=i+2;indices[j+5]=i+3;
            }
            prints.vertices=corners;prints.uv=uv;prints.colors32=tint;
            prints.triangles=indices;
            prints.bounds=new Bounds(new Vector3(6.5f,0,-6.5f),new Vector3(18,2,18));
            for(int i=0;i<born.Length;i++)born[i]=-Lifetime;
        }

        void Patch(int k,Vector3 p,Vector3 right,Vector3 up)
        {
            int i=4*k;
            corners[i]=p-right+up;corners[i+1]=p+right+up;
            corners[i+2]=p+right-up;corners[i+3]=p-right-up;
        }

        void Trace(ref Trail trail,TankState tank,Vector3 p,float now)
        {
            Vector3 delta=p-trail.last;
            float distance=delta.magnitude;
            trail.last=p;
            // A new life or a position correction must not leave a line across the board.
            if(trail.tank!=tank || distance>1f)
            {
                trail.tank=tank;
                trail.remainder=0;
                return;
            }
            if(distance<.00001f)return;
            Vector3 forward=delta/distance;
            Vector3 right=Vector3.Cross(Vector3.up,forward);
            trail.remainder+=distance;
            while(trail.remainder>=Pitch)
            {
                trail.remainder-=Pitch;
                var center=p-forward*trail.remainder;
                int k=MaxTanks+cursor*2;
                Patch(k,center-right*.307f,right*.091f,forward*(Pitch*.52f));
                Patch(k+1,center+right*.307f,right*.091f,forward*(Pitch*.52f));
                born[cursor]=now;
                cursor=(cursor+1)%Capacity;
            }
        }

        void Tracks()
        {
            if(lastTick==state.Tick)return;
            lastTick=state.Tick;
            float now=state.Tick*BattleSimulation.StepSeconds;
            int count=Mathf.Min(state.Tanks.Count,MaxTanks);
            for(int i=0;i<MaxTanks;i++)
            {
                if(i>=count || !state.Tanks[i].Alive)
                {
                    trails[i]=default;
                    System.Array.Clear(tint,i*4,4);
                    continue;
                }
                var t=state.Tanks[i];
                var p=BattleGame.World(t.X,t.Y,.002f);
                Patch(i,p+new Vector3(-.07f,0,-.09f),Vector3.right*.86f,Vector3.forward*.88f);
                for(int j=i*4;j<i*4+4;j++)tint[j]=new Color32(18,37,87,216);
                Trace(ref trails[i],t,p,now);
            }
            for(int i=0;i<Capacity;i++)
            {
                float fade=Mathf.Clamp01((Lifetime-(now-born[i]))/(Lifetime*.8f));
                // Heavy traffic can fill the ring before six seconds. Taper the
                // oldest impressions as they approach reuse instead of popping.
                int remaining=(i+Capacity-cursor)%Capacity;
                fade=Mathf.Min(fade,remaining/(Capacity*.2f));
                int start=(MaxTanks+i*2)*4;
                if(fade<=0 && tint[start].a==0)continue;
                var color=new Color32(255,255,255,(byte)(184*fade));
                for(int j=start;j<start+8;j++)tint[j]=color;
            }
            prints.SetVertices(corners,0,corners.Length,MeshUpdateFlags.DontRecalculateBounds);
            prints.SetColors(tint);
        }

        static void Snowfall(Transform parent,Material particles)
        {
            if(!particles)return;
            var go=new GameObject("Flurries",typeof(ParticleSystem));
            go.transform.SetParent(parent,false);
            go.transform.localPosition=new Vector3(6.5f,3,-6.5f);
            var ps=go.GetComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;
            main.loop=true;main.prewarm=true;main.duration=5;
            main.startLifetime=4.3f;main.startSpeed=0;
            main.startSize=new ParticleSystem.MinMaxCurve(.042f,.124f);
            main.startColor=new Color(.91f,.984f,1,.86f);
            main.maxParticles=Application.isMobilePlatform||Screen.height<550?80:180;
            var emission=ps.emission;emission.rateOverTime=main.maxParticles/4.4f;
            var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Box;shape.scale=new Vector3(17,.05f,16);
            var wind=ps.velocityOverLifetime;wind.enabled=true;
            wind.x=new ParticleSystem.MinMaxCurve(.08f,.49f);
            wind.y=new ParticleSystem.MinMaxCurve(-.68f,-.53f);
            wind.z=new ParticleSystem.MinMaxCurve(-.66f,-.29f);
            var fade=ps.colorOverLifetime;fade.enabled=true;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.83f,.15f),new GradientAlphaKey(.83f,.77f),new GradientAlphaKey(0,1)});
            fade.color=gradient;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial=particles;
            ps.Play();
        }

        public static void SnowTrail(ParticleSystem ps)
        {
            var main=ps.main;
            main.startColor=new ParticleSystem.MinMaxGradient(new Color(.64f,.89f,1,.72f),Color.white);
            main.startLifetime=new ParticleSystem.MinMaxCurve(.22f,.55f);
            main.startSize=new ParticleSystem.MinMaxCurve(.09f,.26f);
            var fade=ps.colorOverLifetime;
            var gradient=fade.color.gradient;
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),
                new GradientColorKey(new Color(.73f,.88f,1),1)},gradient.alphaKeys);
            fade.color=gradient;
        }

        public void SyncTerrain()
        {
            covered.Clear();
            bricks.SyncBricks(state,covered);
            System.Array.Clear(cells,0,cells.Length);
            System.Array.Clear(shadow,0,shadow.Length);
            foreach(var w in state.Terrain)
            {
                if(!w.Alive)continue;
                var b=w.Bounds;
                if(w.Type=="steel" && w.Damage?.invulnerable==true)covered.Add(w.Id);
                if(w.Brick && covered.Contains(w.Id))cells[(int)b.Y/16*Grid+(int)b.X/16]=true;
                if(w.Solid)Stamp(b);
            }
            if(state.BaseAlive)Stamp(state.BaseBounds);
            if(state.RivalBaseAlive)Stamp(state.RivalBaseBounds);
            contact.SetPixelData(shadow,0);
            contact.Apply(false,false);
            for(int y=0;y<Grid;y++)
            for(int x=0;x<Grid;x++)
            {
                int i=y*Grid+x;
                if(!cells[i])continue;
                int w=x+1<Grid && cells[i+1]?2:1;
                int h=y+1<Grid && cells[i+Grid] && (w==1 || cells[i+Grid+1])?2:1;
                for(int j=0;j<h;j++)System.Array.Clear(cells,i+j*Grid,w);
                powder.Cap((x+w*.5f)/4,(y+h*.5f)/4-.044f,w*.25f-.046f,h*.25f-.122f,.4f,.088f);
            }
            powder.Upload(caps);
        }

        void Stamp(Box b)
        {
            float x0=b.X/4-.7f,y0=b.Y/4+1,x1=x0+b.W/4,y1=y0+b.H/4;
            for(int y=Mathf.Max(0,(int)y0-5);y<Mathf.Min(Pixels,y1+5);y++)
            for(int x=Mathf.Max(0,(int)x0-5);x<Mathf.Min(Pixels,x1+5);x++)
            {
                float dx=x+.5f-Mathf.Clamp(x+.5f,x0,x1),dy=y+.5f-Mathf.Clamp(y+.5f,y0,y1);
                byte a=(byte)(244*Mathf.Clamp01(1-(dx*dx+dy*dy)/24));
                int k=y*Pixels+x;
                if(shadow[k]<a)shadow[k]=a;
            }
        }

        public bool Replaces(Wall wall)=>covered.Contains(wall.Id);

        public void Tick(float dt,Light sun)
        {
            clock+=dt;
            Tracks();
            frost.SetFloat(Clock,clock);
            if(village!=null)
            {
                village.Paint.SetFloat(Clock,clock);
                village.Glow.SetFloat(Clock,clock);
                santa.Tick(clock);
            }
            sun.color=new Color(1,.965f,.943f);
            sun.intensity=1.55f;
            sun.shadowStrength=.68f;
            sun.transform.rotation=Quaternion.Euler(53,-32,0);
        }

        public void Dispose()
        {
            bricks.Dispose();
            if(village!=null)
            {
                santa.Dispose();
                BattleVisualLifetime.Release(village.Paint);
                BattleVisualLifetime.Release(village.Glow);
                BattleVisualLifetime.Release(halos);
            }
            if(weather)
            {
                weather.Clouds=clouds;weather.Rain=rain;weather.Cycle=cycle;
                weather.TimeOfDay=time;
            }
            BattleVisualLifetime.Release(frost);
            BattleVisualLifetime.Release(floor);
            BattleVisualLifetime.Release(scenery);
            BattleVisualLifetime.Release(caps);
            BattleVisualLifetime.Release(prints);
            BattleVisualLifetime.Release(printMaterial);
            BattleVisualLifetime.Release(printAtlas);
            BattleVisualLifetime.Release(contact);
        }
    }
}
#endif
