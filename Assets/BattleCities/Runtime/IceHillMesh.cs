#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BattleCities
{
    // One batch for scenery, plus a separate batch for snow on destructible cover.
    // Inputs are east, south and height, in tiles. No colliders or gameplay RNG.
    sealed partial class IceHillMesh
    {
        const byte Snow=1, Iron=2, Glass=3, Rock=4, Pine=5, Wood=7;
        const int White=0xffffff;
        readonly List<Vector3> vertices=new List<Vector3>(), normals=new List<Vector3>();
        readonly List<Color32> colors=new List<Color32>();
        readonly List<int> triangles=new List<int>();

        public void Upload(Mesh mesh)
        {
            mesh.Clear();
            if(vertices.Count>65535) mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetColors(colors);
            mesh.SetTriangles(triangles,0);
            vertices.Clear(); normals.Clear(); colors.Clear(); triangles.Clear();
        }

        void Vertex(Vector3 v,Vector3 n,int rgb,byte tag)
        {
            vertices.Add(new Vector3(v.x,v.z,-v.y));
            normals.Add(new Vector3(n.x,n.z,-n.y));
            colors.Add(new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,tag));
        }

        void Connect(int first,int count)
        {
            for(int i=0;i<count;i++)
            {
                int a=first+i,b=first+(i+1)%count;
                triangles.Add(a);triangles.Add(b);triangles.Add(b+count);
                triangles.Add(a);triangles.Add(b+count);triangles.Add(a+count);
            }
        }

        void Lid(int first,int count)
        {
            for(int i=1;i<count-1;i++)
            {
                triangles.Add(first);triangles.Add(first+i);triangles.Add(first+i+1);
            }
        }

        // Rounded rectangle swept through a bevel profile. Snow overhangs the
        // supporting shape and has an uneven skirt and a gently scalloped crown.
        void Block(float x,float y,float w,float d,float lo,float hi,int rgb,byte tag,
                   float radius,float bevel,float rotation=0)
        {
            bool powder=tag==Snow;
            int segments=powder?4:3, count=4*segments;
            float c=Mathf.Cos(rotation),s=Mathf.Sin(rotation);
            float seed=x*27+y*13;
            radius=Mathf.Min(radius,Mathf.Min(w,d)*.49f);
            float lip=Mathf.Min(bevel,radius*.96f);
            int first=vertices.Count;
            for(int layer=0;layer<4;layer++)
            {
                float inset=layer==0?lip*.46f:layer==2?lip*.23f:layer==3?lip:0;
                float h=layer==0?lo:layer==1?hi-bevel:layer==2?hi-bevel*.35f:hi;
                float slope=layer==3?1:layer==2?.68f:layer==1?.08f:-.23f;
                float horizontal=Mathf.Sqrt(1-slope*slope);
                for(int i=0;i<count;i++)
                {
                    int q=i/segments;
                    float a=(q+(i%segments)/(segments-1f))*Mathf.PI*.5f;
                    float ca=Mathf.Cos(a),sa=Mathf.Sin(a);
                    float undulation=Mathf.Sin(seed+i*2.81f)*.56f+Mathf.Cos(i*1.24f-seed)*.44f;
                    float r=radius-inset+(powder?.013f:tag==Rock?.016f:0)*undulation;
                    float u=(q==0||q==3?1:-1)*(w*.5f-radius)+ca*r;
                    float v=(q<2?1:-1)*(d*.5f-radius)+sa*r;
                    float height=h;
                    if(powder)height+=undulation*(layer==0?.038f:.016f);
                    else if(tag==Rock)height+=undulation*.018f;
                    Vector3 normal=new Vector3((ca*c-sa*s)*horizontal,(sa*c+ca*s)*horizontal,slope);
                    if(powder && layer==3)
                        normal=new Vector3(ca*.54f+undulation*.13f,sa*.53f,1).normalized;
                    Vertex(new Vector3(x+c*u-s*v,y+s*u+c*v,height),normal,rgb,tag);
                }
                if(layer>0)Connect(first+count*(layer-1),count);
            }
            Lid(first+3*count,count);
        }

        public void Cap(float x,float y,float w,float d,float top,float thickness=.112f)
        {
            Block(x,y,w+.012f,d+.012f,top-.026f,top+thickness,White,Snow,.13f,thickness*.82f);
            if(w<.29f || d<.22f)return;
            int tufts=w>.7f?4:2;
            for(int i=0;i<tufts;i++)
            {
                float t=(i+.5f)/tufts, bump=Mathf.Sin(y*9+x*27+i*4.2f);
                float r=(w/tufts)*.56f;
                Block(x+(t-.5f)*w,y+d*(.2f+.04f*bump),r*2,d*.64f,
                    top-.031f,top+thickness*(1.05f+.23f*bump),White,Snow,r,.084f);
            }
        }

        public void Brace(float x,float y)
        {
            Block(x,y,.96f,.96f,-.025f,.13f,0x13264b,Iron,.11f,.031f);
            Block(x,y,.94f,.94f,.12f,.32f,0x13387a,Iron,.104f,.037f);
            Block(x,y,.87f,.87f,.29f,.346f,0x102e62,Iron,.075f,.025f);
            Block(x,y,.79f,.79f,.34f,.365f,0x07348d,Iron,.063f,.021f);
            for(int i=-1;i<=1;i+=2)
            {
                Block(x,y,1.096f,.14f,.36f,.388f,0x101f44,Iron,.063f,.014f,i*.785398f);
                Block(x,y,1.06f,.103f,.387f,.419f+i*.002f,0xb8cce6,Iron,.049f,.018f,i*.785398f);
                for(int j=-1;j<=1;j+=2)
                {
                    float px=x+i*.345f,py=y+j*.345f;
                    Block(px,py,.188f,.188f,.376f,.431f,0x203256,Iron,.093f,.016f);
                    Block(px,py,.132f,.132f,.428f,.48f,0xe4efff,Iron,.065f,.032f);
                }
            }
        }

        // CrystalRidge.png is a relief atlas. Each point is a texel location
        // and its height in tiles. Lay out the cut lines at the arena's 70° pitch
        // so the textured faces meet along the actual seams in the artwork.
        const byte Prism=10, Crown=11, Slate=12;
        public void CrystalLedge(float left,float y,float length)
        {
            float scale=length/428f;
            Vector3 Position(Vector3 p) => new Vector3(left+(p.x-28)*scale,
                y+(p.y-123)*scale/.939693f+p.z*.36397f,p.z);

            // Use the colour bytes as exact texel coordinates for this small
            // part of the batch. This avoids adding UVs to the whole mountain rim.
            void Point(Vector3 p,Vector3 normal,byte material)
            {
                int x=(int)p.x;
                Vertex(Position(p),normal,((x&255)<<16)|((int)p.y<<8)|(x>>8),material);
            }
            void Facet(Vector3 a,Vector3 b,Vector3 c,byte material)
            {
                int k=vertices.Count;
                var n=Vector3.Cross(Position(b)-Position(a),Position(c)-Position(a)).normalized;
                Point(a,n,material);Point(b,n,material);Point(c,n,material);
                triangles.Add(k);triangles.Add(k+1);triangles.Add(k+2);
            }
            void Strip(Vector3 a,Vector3 b,Vector3 c,Vector3 d,byte material)
            {
                Facet(a,b,d,material);
                Facet(a,d,c,material);
            }
            Vector3 P(int x,int v,float h)=>new Vector3(x,v,h);

            // The front of each column has a different shoulder, snow lip and
            // toe. Keeping the broken outline avoids a rectangular plinth.
            Vector3 back=default,rim=default,lip=default,toe=default;
            void Column(int x,int north,int snow,int edge,int south,float height)
            {
                var b=P(x,north,.14f);
                var r=P(x,snow,height+.09f);
                var l=P(x,edge,height);
                var t=P(x,south,.008f);
                if(x>30)
                {
                    Strip(back,b,rim,r,Slate);
                    Strip(rim,r,lip,l,Slate);
                    Strip(lip,l,toe,t,Slate);
                }
                back=b;rim=r;lip=l;toe=t;
            }
            Column(30,127,129,130,132,.06f);
            Column(38,115,123,130,137,.13f);
            Column(47,102,115,124,136,.23f);
            Column(52,94,114,123,148,.24f);
            Column(61,87,114,134,152,.26f);
            Column(72,84,116,133,155,.29f);
            Column(86,80,120,128,152,.28f);
            Column(100,80,118,136,156,.27f);
            Column(116,89,116,131,157,.23f);
            Column(127,78,113,125,160,.32f);
            Column(137,76,114,126,162,.35f);
            Column(154,72,122,137,158,.26f);
            Column(175,77,122,130,154,.24f);
            Column(195,86,117,132,157,.26f);
            Column(218,90,118,137,153,.22f);
            Column(227,84,117,126,143,.19f);
            Column(249,82,121,130,140,.17f);
            Column(261,87,121,125,146,.24f);
            Column(277,89,117,132,154,.25f);
            Column(292,80,114,124,152,.31f);
            Column(304,80,119,137,157,.27f);
            Column(318,80,119,130,158,.31f);
            Column(332,78,120,138,162,.23f);
            Column(349,87,116,134,157,.24f);
            Column(364,82,119,126,151,.28f);
            Column(378,82,122,131,148,.29f);
            Column(388,81,119,121,153,.29f);
            Column(404,80,116,128,154,.25f);
            Column(420,82,109,122,155,.29f);
            Column(433,89,104,121,152,.27f);
            Column(441,104,113,126,151,.21f);
            Column(446,114,120,130,137,.17f);
            Column(456,129,130,132,133,.06f);

            // A fan at the crown joins four cut faces. Finish the back of
            // each stone so the tips and side planes cast proper shadows.
            void Crystal(Vector3 tip,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 e,
                          Vector3 f,Vector3 g,Vector3 h,Vector3 i,Vector3 j)
            {
                Facet(a,tip,b,Crown); Facet(b,tip,c,Crown);
                Facet(c,tip,d,Crown); Facet(d,tip,e,Crown);
                Strip(a,b,f,g,Prism); Strip(b,c,g,h,Prism);
                Strip(c,d,h,i,Prism); Strip(d,e,i,j,Prism);
                var rear=P((int)c.x,(int)b.y,c.z*.56f);
                var heel=P((int)h.x,(int)f.y-13,.12f);
                Facet(tip,a,rear,Crown); Facet(e,tip,rear,Crown);
                Strip(rear,a,heel,f,Prism); Strip(e,rear,j,heel,Prism);
                Facet(g,f,heel,Prism);Facet(h,g,heel,Prism);
                Facet(i,h,heel,Prism);Facet(j,i,heel,Prism);
            }
            Crystal(P(86,44,1.92f),P(67,78,1.19f),P(80,82,1.41f),P(89,72,1.29f),P(101,77,1.32f),P(112,71,1.11f),
                P(73,104,.24f),P(87,119,.41f),P(96,115,.43f),P(106,115,.38f),P(115,106,.24f));
            Crystal(P(206,1,3.47f),P(147,38,2.36f),P(161,51,2.52f),P(183,46,2.31f),P(196,62,2.14f),P(217,65,1.54f),
                P(118,107,.26f),P(135,113,.38f),P(164,121,.51f),P(181,118,.45f),P(197,112,.23f));
            Crystal(P(285,35,2.49f),P(237,59,1.68f),P(248,70,1.88f),P(264,67,1.79f),P(273,82,1.55f),P(288,84,1.13f),
                P(210,110,.25f),P(222,116,.38f),P(247,121,.47f),P(261,117,.39f),P(272,111,.25f));
            Crystal(P(325,60,1.55f),P(300,85,.98f),P(309,88,1.23f),P(320,85,1.15f),P(329,92,1.06f),P(338,91,.81f),
                P(295,112,.23f),P(307,118,.36f),P(317,119,.41f),P(324,116,.35f),P(332,111,.19f));
            Crystal(P(414,26,2.77f),P(367,53,1.88f),P(378,65,2.02f),P(394,61,1.99f),P(405,77,1.68f),P(419,81,1.16f),
                P(340,110,.25f),P(352,116,.38f),P(376,121,.51f),P(392,118,.43f),P(401,111,.27f));
        }

        const byte Summit=8, Pennant=9;
        const float Tau=2*Mathf.PI;
        static float Noise(float n)=>Mathf.Repeat(Mathf.Sin(n*78.233f+4.372f)*4375.81f,1);
        // Flat stone and ice facets meet the softer snow at a broken snow line.
        void Face(Vector3 a,Vector3 b,Vector3 c,int rgb,byte finish)
        {
            int start=vertices.Count;
            Vector3 n=Vector3.Cross(b-a,c-a).normalized;
            Vertex(a,n,rgb,finish);Vertex(b,n,rgb,finish);Vertex(c,n,rgb,finish);
            triangles.Add(start);triangles.Add(start+1);triangles.Add(start+2);
        }

        void Band(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int rgb,byte tag)
        {
            Face(a,b,d,rgb,tag);
            Face(a,d,c,rgb,tag);
        }

        // Vary the spurs and the fall line independently along each face.
        void Peak(float x,float y,float w,float d,float h,int seed)
        {
            const int count=10;
            float lean=(Noise(seed+85)-.5f)*w*.41f;
            float summitY=y+d*.08f;
            Vector3 tip=new Vector3(x+lean,summitY,h);
            Vector3 a=default,b=default,c=default,e=default;
            for(int i=0;i<=count;i++)
            {
                int j=i%count;
                float f=seed*17+j*5;
                float angle=Tau*(j+.31f*Noise(f))/count;
                float u=Mathf.Cos(angle),v=Mathf.Sin(angle);
                bool spur=(j&1)==0;
                float foot=(spur?.99f:.82f)+.055f*(Noise(f+1)-.5f);
                var toe=new Vector3(x+w*u*foot,y+d*v*foot,.028f);
                float bend=.21f+Noise(f+2)*.17f;
                var ledge=Vector3.Lerp(toe,tip,bend);
                ledge.x+=u*w*(spur?.095f:-.078f);
                ledge.y+=d*v*(spur?.034f:-.03f);
                float snowline=(spur?.652f:.515f)+.154f*(Noise(f+3)-.5f);
                var line=Vector3.Lerp(toe,tip,snowline);
                line.x+=u*w*(spur?.081f:-.038f);
                line.y+=v*d*(spur?.065f:-.025f);
                var shoulder=Vector3.Lerp(line,tip,.65f);
                shoulder.x+=w*u*.043f;
                if(i>0)
                {
                    int rock=Noise(f+6)>.5f?0x53678b:0x405577;
                    Band(a,toe,b,ledge,rock,Rock);
                    Band(b,ledge,c,line,rock,Rock);
                    Band(c,line,e,shoulder,White,Summit);
                    Face(e,shoulder,tip,White,Summit);
                }
                a=toe;b=ledge;c=line;e=shoulder;
            }
        }

        // Short columns have a wider lip of snow, exposed blue shale and
        // irregular overhangs. Keep the geometry on the exterior of the arena.
        void Crag(float x,float y,float w,float d,float h,int seed,bool snow)
        {
            const int count=8;
            Vector3 a=default,b=default,c=default;
            for(int i=0;i<=count;i++)
            {
                int j=i%count;
                float f=seed*19+j*4;
                float angle=Tau*(j+.42f+Noise(f)*.21f)/count;
                float u=w*Mathf.Cos(angle),v=d*Mathf.Sin(angle);
                float r=.95f+Noise(f+1)*.126f;
                var toe=new Vector3(x+u*r,y+v*r,-.022f);
                float s=.74f+.26f*Noise(f+2);
                var edge=new Vector3(x+u*s,y+v*s,h*(.56f+.31f*Noise(f+3)));
                var top=new Vector3(x+u*.647f,y+v*.647f,h*(.93f+.12f*Noise(f+4)));
                if(i>0)
                {
                    int color=Noise(f+5)>.5f?0x475a7b:0x394865;
                    Band(a,toe,b,edge,color,Rock);
                    Band(b,edge,c,top,0x657ea6,Rock);
                    Face(c,top,new Vector3(x,y,h*1.04f),0x899abe,Rock);
                }
                a=toe;b=edge;c=top;
            }
            if(snow)Block(x,y,w*1.69f,d*1.64f,h*.78f,h+.067f,White,Snow,Mathf.Min(w,d)*.78f,.082f);
        }

        void Shard(float x,float y,float r,float baseZ,float tipZ,float tilt,int color)
        {
            Vector3 p=new Vector3(x+tilt,y+.024f,tipZ),a=default;
            for(int i=0;i<=5;i++)
            {
                float angle=i*(tipZ>baseZ?1:-1)*Tau/5;
                Vector3 b=new Vector3(x+Mathf.Cos(angle)*r,y+Mathf.Sin(angle)*r,baseZ);
                if(i>0)Face(a,b,p,color,Glass);
                a=b;
            }
        }

        void Icicles(float x,float y,float top)
        {
            for(int i=-1;i<=1;i++)
            {
                float drop=i==0?.36f:i<0?.175f:.244f;
                Shard(x+i*.132f,y,.078f,top,top-drop,-.012f,0x36dcff);
            }
        }

        // Layers of drooping spruce branches with a second, smaller shell of snow.
        void Bough(float x,float y,float z,float radius,float height,float phase,bool snowy)
        {
            const int count=18;
            int first=vertices.Count;
            for(int layer=0;layer<3;layer++)
            {
                for(int i=0;i<count;i++)
                {
                    float a=i*(Mathf.PI*2/count)+phase;
                    float u=Mathf.Cos(a),v=Mathf.Sin(a);
                    float tuft=i%2==0?1:.74f;
                    float r=radius*(layer==0?tuft:layer==1?.83f*tuft:.08f);
                    float h=(layer==0?.32f*(1-tuft):layer==1?.24f:1)*height;
                    var n=new Vector3(u,v,layer==0?-.3f:layer==1?.72f:1.7f).normalized;
                    Vertex(new Vector3(x+u*r,y+v*r,z+h),n,snowy?White:layer==0?0x06394a:0x058662,snowy?Snow:Pine);
                }
                if(layer>0)Connect(first+count*(layer-1),count);
            }
            Lid(first+2*count,count);
        }

        void Spruce(float x,float y,float scale)
        {
            Block(x,y,.18f,.18f,0,.43f,0x683727,Wood,.089f,.024f);
            for(int k=0;k<3;k++)
            {
                float h=(.165f+k*.273f)*scale, r=(.445f-k*.09f)*scale;
                Bough(x,y,h,r,.545f*scale,k*.41f,false);
                Bough(x,y,h+.137f*scale,r*.843f,.441f*scale,k*.41f,true);
            }
        }

        void Marker(float x,float y,int direction)
        {
            Block(x,y,.086f,.086f,.21f,.846f,0x824025,Wood,.041f,.015f);
            Block(x,y,.103f,.103f,.394f,.435f,0xffaf37,Iron,.05f,.011f);
            Block(x,y,.115f,.115f,.8f,.912f,0xffc13a,Iron,.055f,.048f);
            // Reinforced hoist and two folds with a raised tip, visible from overhead.
            var a=new Vector3(x,y,.495f);
            var b=new Vector3(x,y,.816f);
            var c=new Vector3(x+direction*.22f,y+.042f,.579f);
            var d=new Vector3(x+direction*.22f,y-.053f,.785f);
            var tip=new Vector3(x+direction*.519f,y-.032f,.666f);
            if(direction>0)
            {
                Band(c,a,d,b,0xff2528,Pennant);
                Face(tip,c,d,0xdf132c,Pennant);
            }
            else
            {
                Band(a,c,b,d,0xff2528,Pennant);
                Face(c,tip,d,0xdf132c,Pennant);
            }
        }

        void Rail(float x,float y,bool across,int direction)
        {
            float w=across?1.29f:.112f,d=across?.112f:1.29f;
            for(int k=0;k<2;k++)
            {
                float h=.139f+.158f*k;
                Block(x,y,w,d,h-.096f,h,0xd77c32,Wood,.053f,.026f);
            }
            Block(x,y,w,d,.278f,.338f,White,Snow,.054f,.032f);
            for(int k=-1;k<=1;k+=2)
            {
                float px=x+(across?.563f*k:0),py=y+(across?0:.563f*k);
                Block(px,py,.187f,.187f,-.02f,.407f,0xb55d26,Wood,.091f,.026f);
                Block(px,py,.196f,.196f,.268f,.329f,0xf29632,Iron,.096f,.017f);
                if(k==direction)Marker(px,py,across?direction:(x<0?1:-1));
                else Cap(px,py,.17f,.17f,.4f,.076f);
            }
        }

        public void Border(float size)
        {
            // Three depths: distant summits, overlapping escarpments and the
            // short, snow-loaded lip by the lane. Only the lip marks play bounds.
            for(int side=0;side<4;side++)
            {
                bool across=side<2;
                bool south=side==1;
                int sign=(side&1)==0?-1:1;
                float edge=sign<0?0:size;
                float rail=across?2.6f:3.28f;
                for(int row=0;row<2;row++)
                {
                    int count=row==0?10:7;
                    for(int i=-1;i<=count;i++)
                    {
                        int seed=side*103+i+29+row*17;
                        float t=(i+.38f+.277f*Noise(seed))*size/count;
                        float h=(row==0?.88f:1.28f)+Noise(seed+4)*(row==0?.93f:1.43f);
                        float b=edge+sign*((row==0?1.08f:2.33f)+.15f*Noise(seed+1));
                        if(south)b+=.298f*h;
                        float w=(row==0?1.12f:1.7f)+.25f*Noise(seed+2);
                        float d=row==0?.896f:1.42f;
                        Peak(across?t:b,across?b:t,across?w:d,across?d:w,h,seed);
                    }
                }
                const int stones=23;
                float stride=size/stones;
                for(int i=0;i<stones;i++)
                {
                    int seed=side*97+i+1;
                    float t=(i+.5f)*stride;
                    bool gate=Mathf.Abs(Mathf.Min(t,size-t)-rail)<.52f;
                    float h=.316f+.365f*Noise(seed*3);
                    float inset=.304f+(south?h*.334f:0);
                    float b=edge+sign*inset;
                    float x=across?t:b,y=across?b:t;
                    if(gate)
                    {
                        Crag(x+(across?0:sign*.373f),y+(across?sign*.366f:0),.43f,.423f,.38f,seed,true);
                        continue;
                    }
                    float r=.36f+.098f*Noise(seed+21);
                    Crag(x,y,across?r:.314f,across?.314f:r,h,seed,true);
                    if(h>.458f && i%3!=0)
                    {
                        float lip=across?.236f:.67f*r;
                        Icicles(x,y+lip,h*.91f);
                    }
                    if(i%3==1)
                    {
                        float p=t+stride*.46f;
                        float e=edge+sign*(south?.272f:.146f);
                        Crag(across?p:e,across?e:p,.19f,.18f,.196f,seed*3,true);
                    }
                }
                for(int end=-1;end<=1;end+=2)
                {
                    float t=end<0?rail:size-rail;
                    float e=edge+sign*(south?.272f:.126f);
                    Rail(across?t:e,across?e:t,across,-end);
                }
            }
            for(int i=-1;i<=1;i+=2)
            for(int j=-1;j<=1;j+=2)
            {
                float x=i<0?0:size,y=j<0?0:size;
                // Snowy tree groups stand on natural terraces outside the spawns.
                Spruce(x+i*.44f,y+j*.61f,1.39f);
                Spruce(x-i*.392f,y+j*.638f,1.08f);
                Spruce(x+i*.588f,y-j*.274f,.951f);
                Spruce(x+i*.61f,size*.5f+j*1.44f,1.084f);
                Spruce(x+i*.565f,size*.5f+j*.821f,.854f);
            }
        }
    }
}
#endif
