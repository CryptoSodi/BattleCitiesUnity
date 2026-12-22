#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using System.Collections.Generic;
using UnityEngine;

namespace BattleCities
{
    // Two batched meshes: one fixed track and a single moving three-car unit.
    // One tile = 64 simulation units. The express faces +X in model space.
    sealed class MetroMesh
    {
        enum Finish { Metal, Light, Hazard, Warning, Signal, Glass, Grill }
        const int Ink=0x131228, Navy=0x243052, Titanium=0x8392ae, Silver=0xe1e8f8,
                  Bronze=0x98562c, Gold=0xffad13, Blue=0x194dd7, Ice=0x29efff, Red=0xff241c;
        readonly List<Vector3> points=new List<Vector3>();
        readonly List<Color32> colors=new List<Color32>();
        readonly List<Vector2> tags=new List<Vector2>();
        readonly List<int> tris=new List<int>();

        void Vertex(Vector3 p,int color,Finish finish)
        {
            points.Add(p);
            colors.Add(new Color32((byte)(color>>16),(byte)(color>>8),(byte)color,255));
            tags.Add(new Vector2((int)finish,0));
        }
        // Layered chamfers catch neon along the rim. Each ring is wound clockwise
        // in game space. The lower edge is darkened to separate it from the road.
        void Part(float x,float y,float w,float d,float low,float high,int color,
                  float cut=.025f,Finish finish=Finish.Metal)
        {
            float bevel=Mathf.Min((high-low)*.32f,Mathf.Min(.024f,.2f*Mathf.Min(w,d)));
            cut=Mathf.Min(cut,Mathf.Min(w,d)*.42f);
            int k=points.Count;
            for(int row=0;row<3;row++)
            {
                float inset=row==2?bevel:0;
                float a=w*.5f-inset,b=d*.5f-inset,r=Mathf.Max(.001f,cut-inset*.5f);
                float z=row==0?low:row==1?high-bevel:high;
                for(int i=0;i<8;i++)
                {
                    float u=i==0||i==5?-a+r:i==1||i==4?a-r:i==2||i==3?a:-a;
                    float v=i<2?-b:i==2||i==7?-b+r:i==3||i==6?b-r:b;
                    Vertex(new Vector3(x+u,z,-y-v),row==0 && finish==Finish.Metal?Ink:color,finish);
                    if(row==2 && i>=2)
                    {
                        tris.Add(k+16);tris.Add(k+15+i);tris.Add(k+16+i);
                    }
                    if(row==0)continue;
                    int s=k+row*8+i,e=k+row*8+(i+1)%8;
                    tris.Add(e);tris.Add(s);tris.Add(s-8);
                    tris.Add(e);tris.Add(s-8);tris.Add(e-8);
                }
            }
        }
        void Lamp(float x,float y,float w,float d,float z,int color,Finish finish=Finish.Light) =>
            Part(x,y,w,d,z,z+.022f,color,.016f,finish);

        Mesh FinishMesh(string name)
        {
            var m=new Mesh{name=name};
            m.SetVertices(points);m.SetColors(colors);m.SetUVs(0,tags);m.SetTriangles(tris,0);
            m.RecalculateNormals();m.UploadMeshData(true);
            points.Clear();colors.Clear();tags.Clear();tris.Clear();
            return m;
        }

        public Mesh Track()
        {
            Part(0,0,13.26f,.82f,-.02f,.008f,0x090a15);
            for(int i=-18;i<=18;i++)
            {
                float x=i*.354f;
                Part(x,0,.133f,.681f,.01f,.042f,i%3==0?0x724b50:0x563e48,.014f);
                foreach(int side in Signs)
                {
                    Part(x,side*.219f,.174f,.171f,.044f,.063f,Navy);
                    Part(x,side*.15f,.05f,.042f,.065f,.082f,Silver);
                }
            }
            foreach(int sign in Signs)
            {
                float y=sign*.22f;
                Part(0,y,13.15f,.103f,.067f,.092f,Navy);
                Part(0,y,13.15f,.066f,.093f,.129f,Titanium);
                Lamp(0,y-.014f,13.14f,.016f,.129f,Silver);
                Part(0,sign*.344f,13.15f,.128f,.013f,.062f,Titanium);
                Part(0,sign*.344f,13.14f,.092f,.064f,.086f,Gold,.004f,Finish.Hazard);
                float end=6.606f*sign;
                // Project the signal box in front of the side marquees.
                Part(end,.345f,.363f,.81f,.76f,.896f,Navy,.071f);
                Part(end,.345f,.319f,.737f,.897f,.919f,Ink,.061f);
                foreach(int pole in Signs)
                {
                    Part(end,.345f+pole*.16f,.291f,.291f,.92f,.96f,Bronze,.087f);
                    Part(end,.345f+pole*.16f,.244f,.244f,.961f,.998f,Red,.079f,Finish.Signal);
                }
            }
            Part(0,0,12.99f,.35f,.149f,.152f,Gold,.001f,Finish.Warning);
            return FinishMesh("Metro • crossing");
        }

        static readonly int[] Signs={-1,1};
        void Car(float center,float length,int end)
        {
            Part(center,0,length,.617f,.129f,.233f,Ink,.106f);
            Part(center,0,length-.029f,.731f,.221f,.352f,end==0?Blue:Gold,.114f);
            Part(center,0,length-.106f,.697f,.351f,.456f,Navy,.098f);
            Part(center,0,length-.151f,.563f,.455f,.52f,end==0?Titanium:0xffbb27,.089f);
            float deck=center-end*.172f;
            Part(deck,0,.886f,.491f,.522f,.558f,Ink,.044f);
            Part(deck,0,.846f,.452f,.558f,.603f,end==0?0x435582:Blue,.047f);
            foreach(int s in Signs)
            {
                Part(deck+s*.236f,0,.282f,.282f,.606f,.64f,Navy,.04f,Finish.Grill);
                Lamp(deck,s*.192f,.631f,.029f,.645f,Ice);
                for(int j=-1;j<=1;j++)
                {
                    float x=deck+j*.324f;
                    Part(x,s*.313f,.287f,.095f,.427f,.476f,Ink,.014f);
                    Lamp(x,s*.319f,.248f,.049f,.476f,j==0?Silver:Ice);
                }
                Part(deck+s*.458f,0,.054f,.518f,.526f,.562f,Silver,.015f);
            }
            Part(deck,0,.133f,.318f,.619f,.67f,Gold,.025f);
            if(end==0)return;
            float cab=center+end*(length*.5f-.302f);
            Part(cab,0,.367f,.546f,.525f,.577f,Ink,.093f);
            Part(cab,0,.293f,.486f,.578f,.606f,0x1688cc,.081f,Finish.Glass);
            Lamp(cab,0,.297f,.032f,.61f,Ink,Finish.Metal);
            foreach(int s in Signs)
            {
                Lamp(cab+.174f*end,s*.195f,.071f,.13f,.535f,end>0?0xe6ffff:Red);
                Part(cab+.059f*end,s*.291f,.258f,.069f,.461f,.506f,Gold,.026f);
            }
            Part(cab+.26f*end,0,.063f,.331f,.36f,.453f,Bronze,.018f);
        }

        public Mesh Express()
        {
            Part(0,0,4.80f,.272f,.106f,.225f,Ink);
            Car(-1.693f,1.614f,-1);
            Car(0,1.68f,0);
            Car(1.693f,1.614f,1);
            return FinishMesh("Metro • night express");
        }
    }
}
#endif
