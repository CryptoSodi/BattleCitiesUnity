#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using BattleCities.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace BattleCities
{
    sealed class SantaView
    {
        readonly BattleSimulation state;
        readonly BattleGame game;
        readonly BattleAudio audio;
        readonly AudioSource chimes;
        readonly AudioClip tune;
        readonly Transform sleigh,wave,lead,trail,box,leftBell,rightBell,stars;
        readonly Mesh[] owned;
        readonly Material paint;
        static readonly Quaternion Upright=Quaternion.Euler(70,0,0);
        static readonly Vector3 FacingViewer=new Vector3(1,1,-1);
        static readonly int Flight=Shader.PropertyToID("_Flight");
        bool flying;

        public SantaView(Transform root,BattleSimulation sim,ChristmasVillage village)
        {
            state=sim;
            game=root.GetComponentInParent<BattleGame>();
            paint=village.Paint;
            var model=new SleighModel();
            Mesh bell=model.Bell();
            leftBell=Place(root,bell);
            rightBell=Place(root,bell);
            if(!state.HasSleigh)
            {
                owned=new[]{bell};
                return;
            }
            var body=model.Santa();
            var arm=model.Mitten();
            var deer=model.Reindeer();
            var gift=village.Parcel();
            var dust=model.Comet();
            owned=new[]{bell,body,arm,deer,gift,dust};
            sleigh=Place(root,body);
            wave=Place(sleigh,arm);
            wave.localPosition=new Vector3(.403f,.211f,.22f);
            lead=Place(sleigh,deer);
            trail=Place(sleigh,deer);
            stars=Place(sleigh,dust);
            box=Place(root,gift);
            sleigh.gameObject.SetActive(false);
            box.gameObject.SetActive(false);
            audio=Object.FindFirstObjectByType<BattleAudio>();
            chimes=leftBell.gameObject.AddComponent<AudioSource>();
            chimes.playOnAwake=false;
            chimes.spatialBlend=0;
            tune=Chime();
        }

        Transform Place(Transform parent,Mesh mesh)
        {
            var go=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(parent,false);
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=paint;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            return go.transform;
        }

        static void Swing(Transform bell,float side,float t,float strength)
        {
            bell.localPosition=new Vector3(6.5f+side*.098f,1.041f,-8.036f);
            float arc=side*(24+strength*Mathf.Sin(t*9.6f)) + 5*Mathf.Sin(3.2f*t);
            bell.localRotation=Upright*Quaternion.Euler(-12,0,arc);
            bell.localScale=FacingViewer;
        }

        public void Tick(float clock)
        {
            var pass=state.Sleigh;
            float strength=pass.Active?14:5;
            Swing(leftBell,-1,clock,strength);
            Swing(rightBell,1,clock,strength);
            if(!sleigh)return;
            bool stopped=state.Won||state.Lost||(game && game.Paused && !game.IsOnline);
            if(stopped && chimes.isPlaying)chimes.Stop();
            bool visible=pass.Active && pass.Elapsed>=24;
            if(visible!=flying)
            {
                flying=visible;
                sleigh.gameObject.SetActive(visible);
                if(visible && !stopped && pass.Elapsed<90)
                    chimes.PlayOneShot(tune,(audio?audio.EffectsVolume:.58f)*.64f);
            }
            bool falling=visible && pass.Elapsed>=pass.Release && pass.Elapsed<pass.Land && state.PickupType==null;
            if(box.gameObject.activeSelf!=falling)box.gameObject.SetActive(falling);
            if(!visible)
            {
                paint.SetVector(Flight,Vector4.zero);
                return;
            }

            float phase=pass.Elapsed/60f;
            float speed=phase*11;
            float x=pass.X/64f;
            // Extend the run-in beyond the decorative border on widescreen.
            float beyond=x-Mathf.Clamp(x,0,13);
            x+=beyond*Mathf.Abs(beyond)*1.6f;
            float y=-pass.DropY/64f;
            paint.SetVector(Flight,new Vector4(x,-y,pass.Direction,1));
            sleigh.localPosition=new Vector3(x,Altitude(phase),y);
            sleigh.localScale=new Vector3(pass.Direction,1,-1);
            sleigh.localRotation=Upright*Quaternion.Euler(0,0,3.8f*Mathf.Cos(4*phase));
            wave.localRotation=Quaternion.Euler(0,0,27*Mathf.Sin(speed));
            stars.localPosition=new Vector3(0,.083f*Mathf.Sin(speed),0);
            Trot(trail,1.368f,.147f,speed);
            Trot(lead,2.389f,.309f,speed+1.53f);
            if(!falling)return;
            // Recompute the launch point, even if we missed the release frame.
            float t=(pass.Elapsed-pass.Release)/(float)SleighPass.FallTicks;
            float start=(pass.X-(pass.Elapsed-pass.Release)*SleighPass.Speed*pass.Direction)/64f;
            float h=Altitude(pass.Release/60f)-.24f;
            box.localPosition=new Vector3(Mathf.Lerp(start,pass.DropX/64f,t),
                Mathf.Lerp(h,.32f,t*t),y-.28f*(1-t));
            box.localRotation=Quaternion.Euler(-5+11*Mathf.Sin(5*t),pass.Direction*24*Mathf.Sin(t*8),0);
            box.localScale=Vector3.one*(1+.21f*Mathf.Sin(t*Mathf.PI));
        }

        static float Altitude(float t)=>5.25f+.49f*Mathf.Sin(4*t);

        static void Trot(Transform deer,float x,float y,float phase)
        {
            deer.localPosition=new Vector3(x,y+.087f*Mathf.Sin(phase),0);
            deer.localRotation=Quaternion.Euler(0,0,7*Mathf.Cos(phase));
        }

        // One soft, rising sleigh-bell flourish at entry. No streaming audio
        // or independent looping sources for the decorations.
        static AudioClip Chime()
        {
            const int hz=22050;
            var pcm=new float[hz*2];
            float[] notes={784,1174.66f,987.77f,1567.98f};
            for(int i=0;i<notes.Length;i++)
            for(int j=0;j<hz;j++)
            {
                float t=j/(float)hz,angle=2*Mathf.PI*notes[i]*t;
                float soft=Mathf.Min(1,170*t)*Mathf.Exp(-6.6f*t);
                pcm[i*hz/5+j]+=soft*(.21f*Mathf.Sin(angle)+.067f*Mathf.Sin(angle*2.013f)
                    +.039f*Mathf.Sin(angle*3.72f)+.023f*Mathf.Sin(angle*4.13f));
            }
            var clip=AudioClip.Create("Santa - silver bells",pcm.Length,1,hz,false);
            clip.SetData(pcm,0);
            return clip;
        }

        public void Dispose()
        {
            if(chimes)chimes.Stop();
            foreach(var mesh in owned)BattleVisualLifetime.Release(mesh);
            if(tune)BattleVisualLifetime.Release(tune);
        }
    }
}
#endif
