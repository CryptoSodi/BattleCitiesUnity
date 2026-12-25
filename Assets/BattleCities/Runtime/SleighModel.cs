#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using System.Collections.Generic;
using UnityEngine;

namespace BattleCities
{
    // A small articulated model in sleigh space (+X forward, +Y up, +Z near).
    // Bake the key light and brass highlights into the mesh once per stage.
    sealed class SleighModel
    {
        const int Crimson=0xc1092b, Red=0xff2438, Wine=0x790c2a, Gold=0xffb321, Bright=0xffe58b,
            White=0xfffaf1, Pine=0x087241, Mint=0x16ce92, Coal=0x211728, Skin=0xffb287,
            Fur=0xb35a25, Cocoa=0x52232b, Cream=0xffd693;
        readonly List<Vector3> points=new List<Vector3>(),tags=new List<Vector3>();
        readonly List<Color> paint=new List<Color>();
        readonly List<int> tris=new List<int>();
        static readonly Vector3 Key=new Vector3(-.38f,.72f,.58f).normalized;
        static readonly Vector3 Half=(Key+Vector3.forward).normalized;
        static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);

        int Add(Vector3 p,Vector3 n,int tint,float flex=0)
        {
            float d=Vector3.Dot(n,Key);
            float spec=Mathf.Max(0,Vector3.Dot(n,Half));
            spec*=spec;spec*=spec;spec*=spec;
            bool metal=tint==Gold||tint==Bright;
            var c=new Color32((byte)(tint>>16),(byte)(tint>>8),(byte)tint,255);
            float diffuse=metal?.29f+.4f*d+.61f*Mathf.Max(0,d):.41f+.36f*d+.57f*Mathf.Max(0,d);
            var lit=((Color)c).linear*Mathf.Max(.09f,diffuse)+
                new Color(1,.89f,.67f)*spec*(metal?2.15f:.132f);
            lit+=new Color(.042f,.054f,.11f)*Mathf.Pow(1-Mathf.Abs(n.z),4)*.6f;
            if(tint==Bright)lit+=new Color(.65f,.34f,.09f);
            if(tint==Red||tint==Crimson)lit.r*=1.38f;
            paint.Add(lit);
            points.Add(p);tags.Add(P(flex,0f,8));
            return points.Count-1;
        }

        void Face(int a,int b,int c,int d)
        {
            tris.Add(a);tris.Add(b);tris.Add(c);
            tris.Add(a);tris.Add(c);tris.Add(d);
        }

        void Ball(int color,float x,float y,float z,float rx,float ry=0,float rz=0,float flex=0)
        {
            int sides=rx>.16f?16:10;
            if(ry==0)ry=rx;
            if(rz==0)rz=rx;
            int first=points.Count;
            for(int i=0;i<=sides/2;i++)
            {
                float a=i*Mathf.PI*2/sides-Mathf.PI*.5f;
                for(int j=0;j<sides;j++)
                {
                    float b=j*Mathf.PI*2/sides;
                    var n=P(Mathf.Cos(b)*Mathf.Cos(a),Mathf.Sin(a),Mathf.Sin(b)*Mathf.Cos(a));
                    int k=Add(P(x+rx*n.x,y+ry*n.y,z+rz*n.z),P(n.x/rx,n.y/ry,n.z/rz).normalized,color,flex);
                    if(i==0)continue;
                    int l=j==0?first+i*sides+sides-1:k-1;
                    Face(k,l,l-sides,k-sides);
                }
            }
        }

        void Rod(int tint,Vector3 from,Vector3 to,float radius,float end=-1,float flex=0)
        {
            if(end<0)end=radius;
            var axis=(to-from).normalized;
            var u=Vector3.Cross(axis,Mathf.Abs(axis.z)<.9f?Vector3.forward:Vector3.up).normalized;
            var v=Vector3.Cross(axis,u);
            int count=radius>.1f?16:8;
            for(int j=0;j<=count;j++)
            {
                float angle=j*(Mathf.PI*2/count);
                var n=u*Mathf.Sin(angle)+v*Mathf.Cos(angle);
                int k=Add(from+n*radius,n,tint);
                Add(to+n*end,n,tint,flex);
                if(j>0)Face(k-2,k-1,k+1,k);
            }
        }

        // Extruded painted surfaces give the sleigh a raised, curved silhouette.
        void Panel(int tint,float z,float depth,params Vector2[] path)
        {
            int start=points.Count;
            foreach(var p in path)Add(P(p.x,p.y,z),Vector3.forward,tint);
            for(int j=0;j<path.Length;j++)
            {
                int h=(j+1)%path.Length;
                if(j>=2){tris.Add(start);tris.Add(start+j-1);tris.Add(start+j);}
                Vector3 a=points[start+j],b=points[start+h];
                var n=Vector3.Cross(a-b,Vector3.forward).normalized;
                var dz=Vector3.back*depth;
                Face(Add(a,n,tint),Add(b,n,tint),Add(b+dz,n,tint),Add(a+dz,n,tint));
            }
        }
        void Box(int tint,float x,float y,float z,float w,float h,float depth)
        {
            w*=.5f;h*=.5f;
            Panel(tint,z,depth,new Vector2(x-w,y-h),new Vector2(x+w,y-h),new Vector2(x+w,y+h),new Vector2(x-w,y+h));
        }
        void Gift(float x,float y,float z,float w,int color,int ribbon)
        {
            Box(color,x,y,z,w,w,w);
            Box(ribbon,x,y,z+.012f,w*.18f,w,w+.024f);
            Box(ribbon,x,y+.1f*w,z+.02f,w*1.05f,.15f*w,w+.04f);
            Box(color,x,y+.39f*w,z+.007f,w*1.09f,.22f*w,w+.01f);
            for(int i=-1;i<=1;i+=2)
            {
                Ball(ribbon,x+i*w*.17f,y+w*.58f,z-w*.14f,w*.19f,w*.138f,w*.1f);
                Ball(color,x+i*w*.19f,y+w*.604f,z-w*.08f,w*.10f,w*.054f,w*.063f);
            }
            Ball(ribbon,x,y+w*.51f,z-.01f,w*.11f);
        }
        Mesh Finish(string name)
        {
            var m=new Mesh{name=name};
            m.SetVertices(points);m.SetColors(paint);m.SetUVs(0,tags);m.SetTriangles(tris,0);
            m.UploadMeshData(true);
            points.Clear();paint.Clear();tags.Clear();tris.Clear();
            return m;
        }
        public Mesh Santa()
        {
            // Presents and a tied sack behind Santa.
            Ball(Pine,-.59f,.20f,-.22f,.35f,.44f,.23f);
            Ball(Mint,-.66f,.59f,-.1f,.17f,.13f,.1f);
            Ball(Gold,-.61f,.51f,-.1f,.13f,.048f,.12f);
            Gift(-.464f,.252f,.214f,.339f,Red,Gold);
            Gift(-.759f,.25f,.257f,.245f,Mint,Gold);
            Ball(Crimson,.016f,.19f,0,.405f,.395f,.28f);
            Ball(White,.07f,.425f,.03f,.365f,.255f,.31f);
            Ball(Skin,.11f,.557f,.13f,.29f,.266f,.255f);
            // Pom-pom, curved red cap and ermine band.
            Ball(Red,.013f,.787f,0,.326f,.245f,.296f);
            Rod(Crimson,P(-.052f,.866f,0),P(-.432f,.847f,0),.17f,.067f);
            Ball(White,-.445f,.795f,.012f,.11f);
            Ball(White,.055f,.735f,.09f,.357f,.103f,.32f);
            for(int i=-1;i<=1;i+=2)
            {
                float x=.165f+i*.103f;
                Ball(Coal,x,.591f,.371f,.034f,.051f,.027f);
                Ball(White,x-.008f,.607f,.397f,.011f);
                Ball(White,x,.673f,.345f,.068f,.021f,.049f);
                Ball(0xff6961,x+i*.061f,.52f,.333f,.063f,.044f,.042f);
                Ball(White,.165f+i*.108f,.447f,.395f,.14f,.07f,.075f);
            }
            Ball(Wine,.16f,.386f,.36f,.064f,.048f,.041f);
            Ball(0xff7755,.173f,.517f,.414f,.08f,.071f,.069f);
            for(int i=-2;i<=2;i++)
                Ball(White,.14f+i*.115f,.244f+.036f*i*i,.30f,.128f,.152f,.084f);
            // Curled runners, two brass stanchions and a fluted red seat.
            foreach(float x in new[]{-.49f,.456f})
                Rod(Gold,P(x,-.408f,.22f),P(x*.8f,-.2f,.22f),.047f);
            Rod(Gold,P(-.88f,-.408f,.26f),P(.64f,-.408f,.26f),.043f);
            Rod(Gold,P(.64f,-.408f,.26f),P(.844f,-.301f,.26f),.043f);
            Ball(Bright,.835f,-.278f,.26f,.077f);
            Panel(Wine,.341f,.66f,new Vector2(-.918f,.174f),new Vector2(-.668f,-.245f),
                new Vector2(.52f,-.245f),new Vector2(.788f,.158f));
            Panel(Crimson,.352f,.01f,new Vector2(-.84f,.106f),new Vector2(-.646f,-.166f),
                new Vector2(.486f,-.166f),new Vector2(.709f,.106f));
            for(int side=-1;side<=1;side+=2)
            {
                Rod(Gold,P(-.07f+side*.833f,.144f,.372f),P(-.07f+side*.59f,-.234f,.372f),.03f);
                Ball(Bright,-.07f+side*.564f,-.062f,.371f,.034f);
            }
            Rod(Gold,P(-.68f,-.226f,.35f),P(.54f,-.226f,.35f),.038f);
            Rod(Gold,P(-.91f,.153f,.375f),P(.756f,.136f,.375f),.04f);
            Ball(Gold,-.898f,.155f,.38f,.076f);
            Ball(Gold,.761f,.14f,.38f,.078f);
            for(int i=-1;i<=1;i+=2)
                Rod(Gold,P(-.07f+i*.113f,-.061f,.373f),P(-.07f+i*.48f,-.019f,.373f),.025f,.012f);
            Ball(Gold,-.07f,-.041f,.373f,.135f,.135f,.048f);
            Ball(Pine,-.07f,-.041f,.41f,.092f,.092f,.04f);
            Ball(Bright,-.07f,-.041f,.445f,.046f);
            Rod(Gold,P(.744f,.14f,-.018f),P(1.55f,.074f,-.02f),.019f);
            Rod(Gold,P(1.55f,.074f,-.02f),P(2.57f,.244f,-.02f),.019f);
            return Finish("Santa - ruby sleigh");
        }
        public Mesh Mitten()
        {
            Rod(Red,Vector3.zero,P(.098f,.291f,0),.113f,.087f);
            Ball(White,.099f,.28f,0,.128f,.069f,.106f);
            Ball(Mint,.106f,.415f,0,.098f,.129f,.067f);
            Ball(Pine,.017f,.39f,0,.053f,.073f,.06f);
            return Finish("Santa - wave");
        }
        public Mesh Reindeer()
        {
            for(int i=-1;i<=1;i+=2)
            for(int side=-1;side<=1;side+=2)
            {
                float z=side*.079f,flex=side*i*.129f;
                int color=side<0?Cocoa:Fur;
                float x=i*.169f;
                Rod(color,P(x,-.078f,z),P(x*1.44f,-.325f,z),.058f,.033f,flex);
                Ball(Cocoa,x*1.44f,-.335f,z,.068f,.052f,.052f,flex);
            }
            Ball(Cream,-.34f,.063f,0,.095f,.069f,.066f);
            Ball(Fur,0,0,0,.337f,.184f,.146f);
            Rod(Fur,P(.15f,.025f,0),P(.29f,.269f,0),.146f,.096f);
            Ball(Crimson,.161f,.024f,.063f,.058f,.194f,.134f);
            Ball(Gold,.168f,-.025f,.202f,.061f);
            for(int i=-1;i<=1;i+=2)
            {
                float x=.26f+i*.088f;
                var fork=P(x-.074f,.552f,.038f*i);
                Rod(Cocoa,P(x,.331f,0),fork,.035f,.026f);
                Rod(Cocoa,fork,P(x-.057f,.683f,.04f*i),.027f,.01f);
                Rod(Cocoa,fork,P(x-.171f,.612f,.04f*i),.025f,.012f);
            }
            Ball(Fur,.303f,.271f,.016f,.192f,.172f,.14f);
            Ball(Fur,.105f,.369f,.026f,.108f,.062f,.048f);
            Ball(Cream,.105f,.369f,.067f,.077f,.031f,.026f);
            Ball(Cream,.427f,.21f,.058f,.125f,.098f,.114f);
            Ball(Coal,.321f,.307f,.153f,.039f,.054f,.028f);
            Ball(White,.331f,.325f,.182f,.013f);
            Ball(Red,.533f,.247f,.103f,.067f);
            Ball(White,.549f,.272f,.156f,.019f);
            return Finish("Santa - reindeer");
        }
        public Mesh Bell()
        {
            Rod(Gold,P(0,-.052f,0),P(0,-.2f,0),.085f,.123f);
            Ball(Gold,0,-.059f,0,.086f,.054f,.086f);
            Rod(Gold,P(0,-.20f,0),P(0,-.273f,0),.121f,.171f);
            Rod(Bright,P(0,-.267f,0),P(0,-.294f,0),.17f);
            Rod(0xca610d,P(0,-.22f,0),P(0,-.235f,0),.144f,.154f);
            Ball(0x80300c,0,-.294f,0,.172f,.029f,.167f);
            Ball(Gold,0,-.33f,0,.052f);
            return Finish("Christmas Village - carillon");
        }
        public Mesh Comet()
        {
            for(int i=0;i<19;i++)
            {
                float t=i/19f;
                float x=-.91f-1.77f*t;
                float y=-.19f+.176f*Mathf.Cos(2.41f*i)+.088f*Mathf.Sin(i*.43f);
                float w=(.046f+.025f*Mathf.Sin(i*4.78f))*(1-.71f*t);
                int tint=(i%3)==0?White:Bright;
                Ball(tint,x,y,0,w*.47f,w*1.32f,w*.43f,.1f*t);
                Ball(tint,x,y,0,w*1.15f,w*.37f,w*.41f,.1f*t);
            }
            return Finish("Santa - stardust");
        }
    }
}
#endif
