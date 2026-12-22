#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using BattleCities.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace BattleCities
{
    // Five fixed-capacity particle pools, all in world space. No physics or gameplay RNG.
    sealed class FoundryFx : System.IDisposable
    {
        static Vector3[] CornerVents(float width,float height) => new[] {
            new Vector3(.98f,.55f,.013f), new Vector3(width-.98f,.55f,.013f),
            new Vector3(.98f,.55f,-height-.013f), new Vector3(width-.98f,.55f,-height-.013f)
        };
        readonly Vector3[] vents;
        readonly Vector3[] fires;
        public Vector4 Pressure { get; private set; }
        float pressureCooldown, impulse;
        int valve;
        readonly ParticleSystem steam, soot, sparks, chips, rings;
        readonly Material solid, vapour, incandescent;
        readonly Texture2D cloud, ember;
        readonly Mesh ringMesh;
        readonly System.Random rng = new System.Random(734);
        readonly BattleSimulation sim;
        readonly bool lite;
        readonly int[] lastTank = new int[4];
        readonly int[] health = new int[4];
        static readonly Color molten = new Color(1,.65f,.09f);
        static readonly Color glint = new Color(.60f,.95f,1);
        float ventDelay=.012f, emberDelay, smokeDelay, draft;
        int plume;
        bool ended;

        public FoundryFx(Transform root, BattleSimulation state, Material smoke, bool reduced, Vector3[] placedVents=null, Vector3[] placedFires=null)
        {
            sim=state; lite=reduced;
            vents=placedVents ?? CornerVents(state.Width/64f,state.Height/64f);
            fires=placedFires;
            solid = new Material(smoke) {name="Foundry flakes"};
            solid.SetTexture("_BaseMap",Texture2D.whiteTexture);
            ringMesh=RingMesh();
            cloud=SteamSprite();
            vapour=new Material(smoke){name="Condensing steam"};
            vapour.SetTexture("_BaseMap",cloud);
            steam=Pool(root,"Steam",vapour,94,ParticleSystemRenderMode.Billboard);
            soot=Pool(root,"Furnace smoke",vapour,96,ParticleSystemRenderMode.Billboard);
            var smokeSize=soot.sizeOverLifetime;
            smokeSize.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,.3f,1,1.15f));
            var smokeColor=soot.colorOverLifetime;
            var tint=new Gradient();
            tint.SetKeys(new[]{new GradientColorKey(new Color(.29f,.105f,.042f),0),
                new GradientColorKey(new Color(.077f,.068f,.078f),.28f),
                new GradientColorKey(new Color(.135f,.124f,.145f),1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.69f,.214f),
                      new GradientAlphaKey(.38f,.63f),new GradientAlphaKey(0,1)});
            smokeColor.color=tint;
            incandescent=new Material(smoke){name="Incandescent embers"};
            ember=SparkSprite();
            incandescent.SetTexture("_BaseMap",ember);
            incandescent.SetColor("_BaseColor",new Color(2.55f,2.2f,1.56f,1));
            sparks=Pool(root,"Sparks",incandescent,128,ParticleSystemRenderMode.Stretch);
            chips=Pool(root,"Spall",solid,72,ParticleSystemRenderMode.Billboard);
            rings=Pool(root,"Pulse",solid,24,ParticleSystemRenderMode.Mesh);
            sim.WallDestroyed+=WallBreak;
            sim.ShotImpact+=Impact;
            sim.TankDestroyed+=Explosion;
            sim.MineDetonated+=Mine;
            sim.DroneDetonated+=Drone;
            sim.TurretDestroyed+=Turret;
            sim.LandDroneExploded+=LandDrone;
            sim.BaseDestroyed+=South;
            sim.RivalBaseDestroyed+=North;
        }

        static Texture2D SparkSprite()
        {
            const int size=32;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,true,true)
                {name="Hot core",wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float u=(x+.5f)/size-.5f,v=(y+.5f)/size-.5f;
                float r=u*u+v*v;
                float alpha=Mathf.Exp(-66*r)+.31f*Mathf.Exp(-18*r);
                tex.SetPixel(x,y,new Color(1,1,1,Mathf.Min(1,alpha)));
            }
            tex.Apply(true,true);
            return tex;
        }

        static Texture2D SteamSprite()
        {
            const int size=64;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,true,true)
                {name="Valve steam",wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float u=(x+.5f)/size-.5f,v=(y+.5f)/size-.5f;
                float noise=Mathf.PerlinNoise(x*.11f,y*.11f)*.67f+Mathf.PerlinNoise(x*.29f,y*.29f)*.33f;
                float density=Mathf.Clamp01((.454f-Mathf.Sqrt(u*u+v*v)) * 2.65f+(noise-.5f)*.98f);
                tex.SetPixel(x,y,new Color(.97f,.93f,1,density*density));
            }
            tex.Apply(true,true);
            return tex;
        }
        static Mesh RingMesh()
        {
            const int n=28;
            var v=new Vector3[n*2]; var idx=new int[n*6];
            for(int i=0;i<n;i++)
            {
                var dir=Quaternion.Euler(0,360f*i/n,0)*Vector3.forward;
                int a=i*2,b=(a+2)%(n*2),o=i*6;
                v[a]=dir*.48f; v[a+1]=dir*.51f;
                idx[o]=a;idx[o+1]=a+1;idx[o+2]=b;idx[o+3]=b;idx[o+4]=a+1;idx[o+5]=b+1;
            }
            return new Mesh{name="Foundry ripple",vertices=v,triangles=idx};
        }

        ParticleSystem Pool(Transform root,string name,Material material,int capacity,ParticleSystemRenderMode mode)
        {
            var obj=new GameObject(name);obj.transform.SetParent(root,false);
            var ps=obj.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;
            main.playOnAwake=false; main.maxParticles=lite?capacity/2:capacity;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.gravityModifier=name=="Spall"?.94f:mode==ParticleSystemRenderMode.Stretch?.4f:0;
            var emission=ps.emission; emission.enabled=false;
            var shape=ps.shape; shape.enabled=false;
            var color=ps.colorOverLifetime; color.enabled=true;
            var g=new Gradient();
            g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.7f,.4f),new GradientAlphaKey(0,1)});
            color.color=g;
            var size=ps.sizeOverLifetime;size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1,mode==ParticleSystemRenderMode.Mesh || name=="Steam"
                ? AnimationCurve.EaseInOut(0,.24f,1,1) : AnimationCurve.Linear(0,1,1,.35f));
            var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.renderMode=mode;
            if(mode==ParticleSystemRenderMode.Stretch){renderer.lengthScale=2;renderer.velocityScale=.043f;}
            if(mode==ParticleSystemRenderMode.Mesh){renderer.mesh=ringMesh;renderer.alignment=ParticleSystemRenderSpace.World;}
            ps.randomSeed=12;ps.Play();return ps;
        }

        float R()=>(float)rng.NextDouble();
        void Emit(ParticleSystem pool,Vector3 p,Vector3 v,float scale,float seconds,Color color)
        {
            pool.Emit(new ParticleSystem.EmitParams{position=p,velocity=v,startSize=scale,
                startLifetime=seconds,startColor=color,rotation=pool==chips||pool==steam||pool==soot?R()*360:0},1);
        }
        void Pulse(Vector3 p,float diameter,Color color) => Emit(rings,p,Vector3.zero,diameter,.45f,color);
        void Scatter(Vector3 p,int count,bool brick)
        {
            if(lite)count=(count+1)/2;
            for(int i=0;i<count;i++)
            {
                var v=new Vector3(R()-.5f,.26f+R()*.5f,R()-.5f)*(brick?3.4f:5.3f);
                Emit(brick?chips:sparks,p,v,brick?.08f+R()*.073f:.063f+R()*.04f,
                    brick?.4f:.17f+R()*.17f,brick?Color.Lerp(new Color(.76f,.21f,.04f),molten,R()*.66f):Color.Lerp(glint,molten,R()));
            }
        }
        void WallBreak(Wall w) => Scatter(BattleGame.World(w.Bounds.X+w.Bounds.W/2,w.Bounds.Y+w.Bounds.H/2,.43f),w.Brick?4:10,w.Brick);
        void Impact(ShotState s)
        {
            var p=BattleGame.World(s.X,s.Y,.5f);
            Scatter(p,s.PowerShot?11:4,false);
            React(p,s.PowerShot?.84f:.55f);
        }
        // Use local visual events only. Hits light nearby surfaces and make the nearest
        // pressure valve vent. Throttle the extra steam during sustained fire.
        void React(Vector3 p,float strength)
        {
            impulse=strength;
            Pressure=new Vector4(p.x,-p.z,0,impulse);
            if(pressureCooldown>0)return;
            if (vents.Length==0) return;
            int nearest=0;
            for(int i=1;i<vents.Length;i++)
                if((p-vents[i]).sqrMagnitude < (p-vents[nearest]).sqrMagnitude) nearest=i;
            Vent(nearest,true);
            pressureCooldown=.63f;
        }
        void Vent(int index,bool burst)
        {
            var p=vents[index];
            float dir=p.z > -sim.Height/128f ? 1 : -1;
            int count=burst?14:6;
            if(lite) count/=2;
            for(int i=0;i<count;i++)
            {
                Vector3 drift=new Vector3((R()-.5f)*.48f,.25f+R()*.61f,dir*(.55f+R()*.51f));
                Emit(steam,p,drift*(burst?1.52f:1f),.74f+.43f*R(),.71f+R()*.43f,new Color(.92f,.90f,1,.85f));
            }
        }
        void Burst(float x,float y,float diameter)
        {
            var p=BattleGame.World(x,y,.43f);
            React(p,1);
            Pulse(p,diameter,molten);Scatter(p,18,false);
            Emit(steam,p,Vector3.up,1.15f,.55f,new Color(.25f,.23f,.26f,.88f));
        }
        void Explosion(TankState t)=>Burst(t.X,t.Y,2.1f);
        void Turret(TurretState t)=>Burst(t.X,t.Y,1.6f);
        void Mine(MineState m)=>Burst(m.X,m.Y,1.6f);
        void Drone(DroneState d)=>Burst(d.X,d.Y,1.8f);
        void LandDrone(LandDroneState d)=>Burst(d.X,d.Y,2);
        void North()=>Burst(sim.RivalBaseBounds.X+32,sim.RivalBaseBounds.Y+32,3.5f);
        void South()=>Burst(sim.BaseBounds.X+32,sim.BaseBounds.Y+32,3.5f);

        // Drift out of the back of the pits so the hazard strips and lane edges
        // remain readable. The central draft turns off with the legacy grate.
        void Smoke(int source)
        {
            bool core=fires==null ? source==2 : fires[source].y>.5f;
            float side=fires==null ? (source==0?-1:1) : (fires[source].x<sim.Width/128f?-1:1);
            float wave=Mathf.Sin(draft*1.73f+source*2.2f);
            float x=core?6.5f+.21f*wave:6.5f+side*(5.5f+.21f*wave);
            float z=core?-6.18f:-6.36f+.26f*Mathf.Sin(draft+source*3);
            if (fires!=null)
            {
                x=fires[source].x+.21f*wave*(core?1:side);
                z=fires[source].z+(core?.32f:.14f+.26f*Mathf.Sin(draft+source*3));
            }
            int count=lite?1:2;
            for(int i=0;i<count;i++)
            {
                Vector3 p=new Vector3(x+.31f*(R()-.5f),core?.76f:.22f,z+.23f*(R()-.5f));
                Vector3 drift=new Vector3(wave*.21f+(core?0:side*.19f),.68f+R()*.61f,.3f+R()*.34f);
                Emit(soot,p,drift,(core?.98f:1.17f)+R()*.54f,1.36f+R()*.61f,new Color(1,1,1,core?.78f:.98f));
            }
        }

        public void Tick(float dt,bool hot)
        {
            if(dt<=0)return;
            draft+=dt;
            if(fires?.Length!=0 && (smokeDelay-=dt)<=0)
            {
                if(plume!=2 || hot)Smoke(plume);
                plume=(plume+1)%(fires?.Length ?? 3);
                smokeDelay=lite?.064f:.046f;
            }
            pressureCooldown-=dt;
            var wave=Pressure;
            if(wave.w>0)wave.z+=dt*17;
            wave.w=impulse*Mathf.Clamp01(1-wave.z/14);
            Pressure=wave;
            foreach(var t in sim.Tanks)
            {
                if(!t.Alive||!t.Player||t.Slot<0||t.Slot>=4)continue;
                int slot=t.Slot;
                if(lastTank[slot]!=t.Id)
                    Pulse(BattleGame.World(t.X,t.Y,.06f),1.58f,BattleSimulation.TeamForSlot(slot)==0?molten:Color.green);
                else if(t.Health<health[slot]) Scatter(BattleGame.World(t.X,t.Y,.54f),8,false);
                lastTank[slot]=t.Id;health[slot]=t.Health;
                if(!ended && sim.Won && sim.IsWinningSlot(slot))Pulse(BattleGame.World(t.X,t.Y,.42f),2.8f,molten);
            }
            ended|=sim.Won;
            if(fires?.Length!=0 && (emberDelay-=dt)<0)
            {
                bool core=hot&&R()>.5f;
                var p=fires!=null ? fires[rng.Next(fires.Length)] : new Vector3(core?6.5f:R()<.5f?1:12,core?.77f:.17f,-6.5f);
                p+=new Vector3(R()-.5f,0,R()-.5f);
                Emit(sparks,p,new Vector3((R()-.5f)*.64f,1.45f+R(),.18f+R()*.49f),.065f,.68f,molten);
                emberDelay=lite?.16f:.046f;
            }
            if(vents.Length>0 && (ventDelay-=dt)<0)
            {
                Vent(valve,false);
                valve=(valve+vents.Length-1)%vents.Length;
                ventDelay=lite?.33f:.102f;
            }
        }

        public void Dispose()
        {
            sim.WallDestroyed-=WallBreak;sim.ShotImpact-=Impact;sim.TankDestroyed-=Explosion;
            sim.MineDetonated-=Mine;sim.DroneDetonated-=Drone;sim.TurretDestroyed-=Turret;
            sim.LandDroneExploded-=LandDrone;sim.BaseDestroyed-=South;sim.RivalBaseDestroyed-=North;
            BattleVisualLifetime.Release(ember);BattleVisualLifetime.Release(incandescent);
            BattleVisualLifetime.Release(cloud);BattleVisualLifetime.Release(vapour);
            BattleVisualLifetime.Release(ringMesh);BattleVisualLifetime.Release(solid);
        }
    }
}
#endif
