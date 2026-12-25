#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using System.Collections.Generic;
using BattleCities.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace BattleCities
{
    // City is a presentation of the same test-room simulation as Foundry.
    // The water, cover, HQs and bridge cuts all come from the loaded map.
    sealed class CityView : ITestArenaView
    {
        readonly BattleSimulation state;
        readonly BattleWeather weather;
        readonly bool clouds,rain,cycle;
        readonly float time;
        readonly Material material,brickMaterial;
        readonly Mesh town,land;
        readonly FoundryWorks masonry;
        readonly HashSet<int> covered=new HashSet<int>();
        const int Samples=16, Margin=2, Extent=(13+2*Margin)*Samples;
        readonly byte[] streetShade;
        readonly Texture2D shade;
        readonly byte[] mask=new byte[Extent*Extent];
        static readonly int Clock=Shader.PropertyToID("_Clock");
        float clock;

        Mesh Batch(Transform root,string label,bool cast)
        {
            var go=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(root,false);
            var mesh=new Mesh{name=label};
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            if(!cast)renderer.shadowCastingMode=ShadowCastingMode.Off;
            return mesh;
        }

        public CityView(Transform root,BattleSimulation sim,CopperFoundryAssets kit,BattleWeather climate,MapData map)
        {
            state=sim;
            weather=climate;
            clouds=weather.Clouds;rain=weather.Rain;cycle=weather.Cycle;time=weather.TimeOfDay;
            weather.Cycle=weather.Clouds=weather.Rain=false;
            weather.TimeOfDay=.48f;
            material=new Material(kit.canal){name="Sunlit canal and piazza"};
            material.SetTexture("_Piazza",kit.piazza);
            shade=new Texture2D(Extent,Extent,TextureFormat.R8,false,true)
                {name="City • contact shadow",wrapMode=TextureWrapMode.Clamp};
            material.SetTexture("_Occlusion",shade);
            material.SetVector("_ShadowMapUV",new Vector4((float)Samples/Extent,(float)(Margin*Samples)/Extent,0,0));
            land=Batch(root,"City • waterfront and limestone",false);
            town=Batch(root,"City • terracotta quarter",true);
            // All walls share the square Foundry guard's staggered courses.
            brickMaterial=new Material(kit.enamel){name="City • kiln brick"};
            brickMaterial.SetTexture("_Sheet",kit.sheet);
            masonry=new FoundryWorks(root,brickMaterial,false,perimeter:false);
            var build=new CityMesh(StreetContact);
            build.Ground(map,material);
            build.Upload(land);
            land.UploadMeshData(true);
            build.Town(map);
            streetShade=(byte[])mask.Clone();
            build.Upload(town);
            town.UploadMeshData(true);
        }

        public bool Replaces(Wall wall)=>covered.Contains(wall.Id);

        public void SyncTerrain()
        {
            covered.Clear();
            masonry.SyncBricks(state,covered);
            System.Array.Copy(streetShade,mask,mask.Length);
            foreach(var w in state.Terrain)
            {
                if(!w.Alive)continue;
                var b=w.Bounds;
                if(!covered.Contains(w.Id) && w.Type!="jungle" && !(w.Type=="steel" && w.Damage?.invulnerable==true))continue;
                covered.Add(w.Id);
                Stamp(b,w.Type=="jungle");
            }
            if(state.BaseAlive)Stamp(state.BaseBounds,false);
            if(state.RivalBaseAlive)Stamp(state.RivalBaseBounds,false);
            shade.SetPixelData(mask,0);
            shade.Apply(false,false);
        }

        // Bake the round footprints into the same shadow map as the board.
        // No per-frame work or separate transparent decals for the promenade.
        void StreetContact(Vector2 at,float radius)
        {
            float u=(at.x+Margin)*Samples-.52f, v=(at.y+Margin)*Samples+.65f;
            float reach=(radius+.165f)*Samples;
            for(int y=Mathf.Max(0,(int)(v-reach));y<Mathf.Min(Extent,v+reach);y++)
            for(int x=Mathf.Max(0,(int)(u-reach));x<Mathf.Min(Extent,u+reach);x++)
            {
                float dx=x+.5f-u,dy=y+.5f-v;
                float f=Mathf.Clamp01(1-(dx*dx+dy*dy)/(reach*reach));
                int k=y*Extent+x;
                mask[k]=(byte)Mathf.Max(mask[k],235*f*f);
            }
        }

        // Soft contact is rebuilt only on terrain changes. It stays beneath
        // the newly exposed edge when a projectile removes part of a wall.
        void Stamp(Box b,bool leaves)
        {
            float x0=Margin*Samples+b.X*.25f-.74f,y0=Margin*Samples+b.Y*.25f+(leaves ? .12f : .78f);
            float x1=x0+b.W*.25f, y1=y0+b.H*.25f;
            for(int y=Mathf.Max(0,(int)y0-5);y<Mathf.Min(Extent,y1+5);y++)
            for(int x=Mathf.Max(0,(int)x0-5);x<Mathf.Min(Extent,x1+5);x++)
            {
                float dx=x+.5f-Mathf.Clamp(x+.5f,x0,x1);
                float dy=y+.5f-Mathf.Clamp(y+.5f,y0,y1);
                float factor=Mathf.Clamp01(1-(dx*dx+dy*dy)/16);
                byte opacity=(byte)(245*factor*factor);
                if(mask[y*Extent+x]<opacity)mask[y*Extent+x]=opacity;
            }
        }

        public void Tick(float dt,Light sun)
        {
            clock+=dt;
            material.SetFloat(Clock,clock);
            sun.color=new Color(1,.951f,.864f);
            sun.intensity=1.73f;
            sun.shadowStrength=.91f;
            sun.transform.rotation=Quaternion.Euler(53,-141,0);
        }

        public void Dispose()
        {
            if(weather)
            {
                weather.Clouds=clouds;weather.Rain=rain;weather.Cycle=cycle;
                weather.TimeOfDay=time;
            }
            BattleVisualLifetime.Release(shade);
            BattleVisualLifetime.Release(land);
            BattleVisualLifetime.Release(town);
            masonry.Dispose();
            BattleVisualLifetime.Release(brickMaterial);
            BattleVisualLifetime.Release(material);
        }
    }
}
#endif
