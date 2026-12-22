#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using UnityEngine;

namespace BattleCities
{
    // Share the snow lip, faceted timber and pine boughs with Ice Hill.
    sealed partial class IceHillMesh
    {
        public void Village(ChristmasVillage lights)
        {
            for(int side=0;side<4;side++)
            {
                bool across=side<2;
                float edge=(side&1)==0?-.13f:across?13.32f:13.13f;
                Vector3 Along(float distance,float height)=>new Vector3(across?distance:edge,across?edge:distance,height);
                const int spans=10;
                for(int i=0;i<=spans;i++)
                {
                    float t=i*13f/spans;
                    var post=Along(t,0);
                    Block(post.x,post.y,.159f,.159f,0,.57f,0x8c4628,Wood,.046f,.021f);
                    Cap(post.x,post.y,.175f,.175f,.574f,.083f);
                    if(i==spans)continue;
                    var p=Along(t+.65f,0);
                    for(int j=0;j<2;j++)
                        Block(p.x,p.y,across?1.2f:.08f,across?.08f:1.2f,.12f+.23f*j,.21f+.23f*j,0xb6602a,Wood,.03f,.016f);
                    for(int j=0;j<=12;j++)
                    {
                        float u=j/12f;
                        float h=.46f-.18f*Mathf.Sin(u*Mathf.PI);
                        var v=Along(t+.08f+u*1.14f,h);
                        // Small cut pine sprigs following the droop of the wire.
                        Sprig(v,.109f,.111f,j*.53f,Pine);
                        if(j%3==1)lights.Light(v+new Vector3(0,.035f,.127f),.114f);
                    }
                    if((i&1)==0)lights.Knot(post+new Vector3(0,.048f,.685f),.158f);
                }
            }
            for(int i=-1;i<=1;i+=2)
            {
                float x=i<0?0:13;
                for(int j=-1;j<=1;j+=2)
                {
                    float y=j<0?0:13;
                    Lodge(lights,x+.405f*i,y-.09f*j,-i*.56f);
                    HolidayFir(lights,x-i*1.11f,y+.29f*j,1.38f);
                    HolidayFir(lights,x+i*.27f,y-1.45f*j,1.16f);
                    HolidayFir(lights,x+i*1.1f,y-1.87f*j,1.42f);
                    HolidayFir(lights,x+i*.58f,y-4.72f*j,1.19f);
                    HolidayFir(lights,x+i*1.22f,y-5.21f*j,.84f);
                    HolidayFir(lights,x+i*1.9f,y-3.63f*j,1.36f);
                    HolidayFir(lights,x-i*3.73f,y+1.22f*j,1.3f);
                    Cane(x-i*1.79f,y+j*.21f,i);
                    Cane(x+i*.23f,y-j*2.79f,-i);
                }
                // Irregular tree line behind the fence. Distant pines use
                // compact crowns with blue shadows receding into the evening.
                for(int k=0;k<25;k++)
                {
                    float y=k*.76f-2.7f+.23f*Noise(k+11);
                    float depth=1.74f+.77f*Noise(k+17);
                    for(int j=0;j<3;j++)
                    {
                        float a=x+i*(depth+1.15f*j+.43f*Noise(j*7+3*k));
                        float b=y+.47f*j-.25f*j*Noise(k+31);
                        float scale=.52f+.61f*Noise(k+63*j+9);
                        var origin=new Vector3(a,b,0);
                        for(int tier=0;tier<3;tier++)
                        {
                            float radius=scale*(.77f-.171f*tier);
                            var basePoint=origin+new Vector3(0,0,.47f*tier*scale);
                            float phase=k*2.81f+tier*.28f;
                            Sprig(basePoint,radius,scale*.68f,phase,Pine,j);
                            Sprig(basePoint+new Vector3(0,0,.17f*scale),radius*.875f,scale*.66f,phase,Snow,j);
                        }
                    }
                }
            }
        }

        void Sprig(Vector3 p,float r,float height,float angle,byte tag,int row=-1)
        {
            // Keep distant crowns and the strands of evergreen on one 16-bit mesh.
            int origin=vertices.Count;
            int color=tag==Snow?0xe2eaff:tag==Wood?0xea1223:0x086244;
            int tip=color;
            if(row>=0)
            {
                bool snow=tag==Snow;
                color=snow?(row==0?0x879ccc:row==1?0x526797:0x324678):0x15355b;
                tip=snow?(row==0?0xe3efff:row==1?0x9fb9ed:0x5a77bb):0x30625d;
                tag=Wood;
            }
            Vertex(p+new Vector3(0,0,height),Vector3.forward,tip,tag);
            const int blades=12;
            for(int i=0;i<blades;i++)
            {
                float t=i*Mathf.PI*2/blades+angle;
                float u=Mathf.Cos(t),v=Mathf.Sin(t);
                float d=i%2==0?r:r*.76f;
                float variation=row<0?0:Noise(i*31+origin)*.13f;
                float extent=d*(1-variation);
                Vertex(p+new Vector3(extent*u,extent*v,variation*height),new Vector3(u,v,.51f).normalized,color,tag);
                triangles.Add(origin);triangles.Add(origin+1+i);triangles.Add(origin+1+(i+1)%blades);
            }
        }

        void Cane(float x,float y,int dir)
        {
            for(int i=0;i<12;i++)
            {
                float u=Mathf.Max(0,i-6)*Mathf.PI/5;
                float dx=.105f*(1-Mathf.Cos(u))*dir;
                float z=.114f*Mathf.Min(6,i)+.22f*Mathf.Sin(u);
                Block(x+dx,y,.103f,.108f,z,z+.134f,(i&1)==0?0xee1322:White,Iron,.061f,.015f);
            }
        }

        void HolidayFir(ChristmasVillage paint,float x,float y,float scale)
        {
            Spruce(x,y,scale);
            for(int tier=0;tier<3;tier++)
            {
                int count=12-2*tier;
                for(int i=0;i<count;i++)
                {
                    float angle=i*Mathf.PI*2/count+tier*.5f;
                    float r=(.354f-.076f*tier)*scale;
                    float h=(.335f+.27f*tier+.036f*Mathf.Cos(angle*3))*scale;
                    float a=x+Mathf.Cos(angle)*r,b=y+Mathf.Sin(angle)*r;
                    paint.Light(new Vector3(a,b,h),.09f*scale);
                    if(i%3==1)Sprig(new Vector3(a,b,h-.121f),.063f,.117f,i,Wood);
                }
            }
            paint.Light(new Vector3(x,y,1.398f*scale),.147f);
        }

        // Snowbound log cabins with a steep double roof and a varnished gable.
        void Lodge(ChristmasVillage paint,float x,float y,float angle)
        {
            var axis=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
            var front=new Vector3(-axis.y,axis.x,0);
            Vector3 P(float u,float v,float z)=>new Vector3(x,y,z)+u*axis+v*front;
            void Woodwork(float u,float v,float w,float d,float z,float h,int color)
            {
                var p=P(u,v,z);
                Block(p.x,p.y,w,d,z,z+h,color,Wood,.029f,.014f,angle);
            }
            for(int i=0;i<7;i++)
                Woodwork(0,0,1.67f,1.22f,i*.147f,.155f,(i&1)==0?0xb9632a:0x98431c);
            for(int k=-1;k<=1;k+=2)
            {
                Woodwork(k*.744f,0,.147f,1.36f,0,1.11f,0x6c321d);
                Woodwork(0,k*.613f,1.73f,.136f,.04f,.166f,0x673521);
            }
            Face(P(-.86f,.615f,1),P(.86f,.615f,1),P(0,.615f,2.06f),0x994a1b,Wood);
            for(int k=-1;k<=1;k+=2)
            {
                for(int i=0;i<3;i++)
                {
                    float offset=.071f*i;
                    var a=P(0,-.82f,2.025f+offset);
                    var b=P(0,.82f,2.025f+offset);
                    var c=P(k*1.024f,-.82f,.9f+offset);
                    var d=P(k*1.024f,.82f,.9f+offset);
                    int rgb=i==0?0x672e1a:i==1?0xc36429:White;
                    if(i==2)paint.Roof(a,c,d,b);
                    else if(k>0)Band(a,c,b,d,rgb,Wood);
                    else Band(a,b,c,d,rgb,Wood);
                    if(i<2)
                    {
                        var rise=new Vector3(0,0,.072f);
                        Band(b,d,b+rise,d+rise,rgb,Wood);
                        Band(d,b,d+rise,b+rise,rgb,Wood);
                        Band(c,d,c+rise,d+rise,rgb,Wood);
                        Band(d,c,d+rise,c+rise,rgb,Wood);
                    }
                }
                // Timber-trimmed, recessed attic skylight on each slope.
                Vector3 Skylight(float u,float v,float lift)=>P(k*u,v,2.167f-1.0986f*u+lift);
                void Tile(float u,float v,float w,float h,float z,int color)
                {
                    var a=Skylight(u,v,z);var b=Skylight(u+w,v,z);
                    var c=Skylight(u,v+h,z);var d=Skylight(u+w,v+h,z);
                    if(k>0)Band(a,b,c,d,color,Wood);else Band(a,c,b,d,color,Wood);
                }
                Tile(.326f,-.16f,.448f,.68f,.022f,0x592718);
                Tile(.342f,-.144f,.415f,.642f,.047f,0xab5121);
                paint.Pane(Skylight(.38f,-.1f,.064f),Skylight(.715f,-.1f,.064f),
                    Skylight(.715f,.461f,.064f),Skylight(.38f,.461f,.064f));
                for(int i=0;i<9;i++)
                {
                    float u=(i+.5f)/9;
                    var snow=P(k*u,.793f,2.17f-u*1.096f);
                    Cap(snow.x,snow.y,.227f,.246f,snow.z-.02f,.129f);
                    if(i%2==0)paint.Light(P(k*u,.85f,1.99f-u*1.102f),.14f);
                }
                for(int i=0;i<8;i++)
                {
                    var snow=P(k*.977f,(i-3.5f)*.207f,1.062f);
                    Cap(snow.x,snow.y,.245f,.282f,snow.z,.126f);
                }
            }
            Woodwork(-.48f,-.46f,.283f,.29f,1.5f,.65f,0x813522);
            Woodwork(-.48f,-.46f,.351f,.362f,2.112f,.101f,0xdb8056);
            Woodwork(-.48f,-.46f,.205f,.205f,2.214f,.01f,0x351429);
            Woodwork(0,.638f,1.21f,.146f,.185f,.138f,0x663017);
            Woodwork(0,.638f,1.21f,.143f,1.08f,.084f,0x572717);
            for(int i=-1;i<=1;i+=2)
            {
                var c=P(i*.286f,.666f,.698f);
                Vector3 a=axis*.261f,b=new Vector3(0,0,.35f);
                paint.Pane(c-a+b,c+a+b,c+a-b,c-a-b);
                if(i<0)continue;
                var d=P(0,.666f,1.447f);
                paint.Pane(d-axis*.129f+b*.35f,d+axis*.129f+b*.35f,d+axis*.129f-b*.35f,d-axis*.129f-b*.35f);
            }
            for(int i=0;i<11;i++)
            {
                float u=(i-5)*.127f;
                float z=.124f+.246f*u*u;
                var p=P(u,.787f,z);
                Bough(p.x,p.y,p.z,.145f,.157f,u,false);
                if(i%2==0)paint.Light(P(u,.864f,z+.155f),.122f);
            }
            paint.Knot(P(0,.88f,.284f),.179f);
        }
    }
}
#endif
