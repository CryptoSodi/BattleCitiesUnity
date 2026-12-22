#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using BattleCities.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace BattleCities
{
    sealed class MetroView
    {
        readonly BattleSimulation state;
        readonly Mesh rails,express;
        readonly Transform train;
        readonly Material trackPaint,trainPaint;
        readonly AudioSource speaker;
        readonly AudioClip horn,wheels;
        readonly BattleAudio audio;
        readonly BattleGame game;
        static readonly int Phase=Shader.PropertyToID("_Pass");
        int lastTick=-1;
        MetroPass previous;
        const float Center=(MetroPass.TrackY+MetroPass.TrackHeight*.5f)/64;

        public MetroView(Transform root,BattleSimulation sim,CopperFoundryAssets kit)
        {
            state=sim;
            game=root.GetComponentInParent<BattleGame>();
            var model=new MetroMesh();
            rails=model.Track();
            express=model.Express();
            trackPaint=new Material(kit.metro){name=rails.name};
            trainPaint=new Material(kit.metro){name=express.name};
            trainPaint.SetTexture("_Atlas",kit.nightMarket);
            var crossing=Place(root,rails,trackPaint);
            train=Place(root,express,trainPaint);
            train.gameObject.SetActive(false);
            audio=Object.FindFirstObjectByType<BattleAudio>();
            speaker=crossing.gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake=false;
            speaker.spatialBlend=0;
            horn=MakeSound(false);
            wheels=MakeSound(true);
            Tick();
        }

        static Transform Place(Transform root,Mesh shape,Material paint)
        {
            var go=new GameObject(shape.name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(root,false);
            go.transform.localPosition=new Vector3(6.5f,0,-Center);
            go.GetComponent<MeshFilter>().sharedMesh=shape;
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=paint;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            return go.transform;
        }

        public void Tick()
        {
            var pass=state.Train;
            bool stopped=state.Won || state.Lost || (game && game.Paused && !game.IsOnline);
            if(stopped && speaker.isPlaying)speaker.Stop();
            if(lastTick==state.Tick)return;
            int dir=pass.Direction;
            float time=(state.Tick%MetroPass.CycleTicks)/60f;
            float nose=pass.Head/64f;
            trackPaint.SetVector(Phase,new Vector4(time,pass.Warning?1:0,dir,pass.Crossing?nose-6.5f:-80));
            if(pass.Crossing!=previous.Crossing)train.gameObject.SetActive(pass.Crossing);
            if(pass.Crossing)
            {
                train.localPosition=new Vector3(nose-dir*MetroPass.Length/128f,0,-Center);
                train.localRotation=dir==1?Quaternion.identity:Quaternion.Euler(0,180,0);
                trainPaint.SetVector(Phase,new Vector4(time,0,dir,100));
            }
            // Compare phase changes, not exact boundary ticks. Clients can
            // receive more than one simulation tick between rendered frames.
            if(!stopped)
            {
                speaker.volume=(audio?audio.EffectsVolume:.58f)*(pass.Crossing?.64f:.82f);
                if(pass.Warning && pass.Seconds!=previous.Seconds)
                    speaker.PlayOneShot(horn);
                if(pass.Crossing && !previous.Crossing)speaker.PlayOneShot(wheels);
            }
            lastTick=state.Tick;
            previous=pass;
        }

        static AudioClip MakeSound(bool running)
        {
            const int rate=22050;
            float duration=running?(832+MetroPass.Length)/(60f*MetroPass.Speed):.47f;
            var samples=new float[Mathf.RoundToInt(duration*rate)];
            var noise=new System.Random(425);
            float low=0;
            for(int i=0;i<samples.Length;i++)
            {
                float t=i/(float)rate;
                float fade=Mathf.Clamp01(t*60)*Mathf.Clamp01((duration-t)*(running?5:8));
                float a=t*Mathf.PI*2;
                if(!running)
                {
                    // Minor third with a brass overtone and a slight pitch rise.
                    a+=.00025f*Mathf.Sin(27*t);
                    samples[i]=fade*(.31f*Mathf.Sin(a*277)+.24f*Mathf.Sin(a*330)+.13f*Mathf.Sin(a*554)
                        +.084f*Mathf.Sin(a*831)+.06f*Mathf.Sin(a*660));
                }
                else
                {
                    float hiss=(float)noise.NextDouble()*2-1;
                    low+=.145f*(hiss-low);
                    float clack=Mathf.Repeat(t,.232f);
                    float strike=Mathf.Exp(-52*clack)+.71f*Mathf.Exp(-60*Mathf.Abs(clack-.066f));
                    samples[i]=fade*Mathf.Clamp(.24f*Mathf.Sin(a*66)+.48f*low+
                        strike*(.44f*hiss+.22f*Mathf.Sin(a*175)),-.95f,.95f);
                }
            }
            var clip=AudioClip.Create(running?"Express wheels":"Crossing horn",samples.Length,1,rate,false);
            clip.SetData(samples,0);
            return clip;
        }

        public void Dispose()
        {
            if(speaker)speaker.Stop();
            BattleVisualLifetime.Release(rails);
            BattleVisualLifetime.Release(express);
            BattleVisualLifetime.Release(trackPaint);
            BattleVisualLifetime.Release(trainPaint);
            BattleVisualLifetime.Release(horn);
            BattleVisualLifetime.Release(wheels);
        }
    }
}
#endif
