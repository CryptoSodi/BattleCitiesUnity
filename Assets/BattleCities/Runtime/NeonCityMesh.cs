#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using System.Collections.Generic;
using UnityEngine;
using BattleCities.Core;

namespace BattleCities
{
    // Coordinates are east, south and elevation in tiles. Art coordinates refer
    // to the unmodified 1254px reference, with its origin in the top left.
    sealed class NeonCityMesh
    {
        enum Skin : byte { Road, Enamel, Shop, Sign, Fan, Alley, Fox }
        static readonly Color Pink=new Color(1,.008f,.43f);
        static readonly Color Aqua=new Color(.003f,.69f,1);
        static readonly Color Gold=new Color(1,.284f,.008f);
        static readonly Rect Trim=new Rect(590,488,31,10);
        static readonly Rect Cover=new Rect(498,247,69,78);
        static readonly Rect Exhaust=new Rect(111,119,34,28);
        static readonly Rect Steel=new Rect(501,310,61,11);
        readonly List<Vector3> points=new List<Vector3>();
        readonly List<Vector2> uv=new List<Vector2>();
        readonly List<Color32> finish=new List<Color32>();
        readonly List<int> indices=new List<int>();
        readonly System.Action<float,float,float,float,Color> light;
        public readonly List<Vector3> Vents=new List<Vector3>();

        public NeonCityMesh(System.Action<float,float,float,float,Color> reflection)=>light=reflection;
        static Vector3 P(float x,float y,float z)=>new Vector3(x,z,-y);
        void V(Vector3 p,float u,float v,Skin skin,int tone)
        {
            points.Add(p);
            uv.Add(new Vector2((u+.5f)/1254,1-(v+.5f)/1254));
            finish.Add(new Color32((byte)skin,(byte)tone,0,255));
        }

        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Rect art,Skin skin,int tone=128)
        {
            int k=points.Count;
            V(a,art.x,art.y,skin,tone);V(b,art.xMax,art.y,skin,tone);
            V(c,art.xMax,art.yMax,skin,tone);V(d,art.x,art.yMax,skin,tone);
            indices.Add(k);indices.Add(k+1);indices.Add(k+2);
            indices.Add(k);indices.Add(k+2);indices.Add(k+3);
        }

        void Upload(Mesh mesh)
        {
            mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetColors(finish);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            points.Clear();uv.Clear();finish.Clear();indices.Clear();
        }

        // A clipped-corner roof with a rolled edge, a pitched storefront and
        // a narrow foot. Keep projected artwork continuous between elevations.
        // Project each shop face at the arena's 70-degree camera pitch, so
        // lit windows, awnings and the sign align even over the roof bevel.
        const float PitchSlope=.364f;
        // At 70 degrees this puts the back edge 0.62 tiles up-screen.
        // A tank flush against the north face has its center 0.5 tiles
        // away and its hull above ground. The roof hides its nearer half
        // through the depth buffer, without moving the simulation wall.
        const float RoofHeight=.62f/PitchSlope;
        void Block(float x,float y,float w,float d,float h,Rect art,float cut,
                   float front=.16f,Skin skin=Skin.Shop,int tone=128,float bottom=.012f)
        {
            float lip=Mathf.Min(Mathf.Min(.028f,(h-bottom)*.18f),Mathf.Min(cut,Mathf.Min(w,d)*.24f)*.7f);
            bool projected=skin==Skin.Shop||skin==Skin.Sign;
            void Paint(Vector3 p)
            {
                float u=(p.x-x)/w;
                float v=projected ? (-p.z-y+(h-p.y)*PitchSlope)/(d+(h-bottom)*PitchSlope) : (-p.z-y)/d;
                V(p,art.x+art.width*u,art.y+art.height*v,skin,tone);
            }
            void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 e)
            {
                int k=points.Count;
                Paint(a);Paint(b);Paint(c);Paint(e);
                indices.Add(k);indices.Add(k+1);indices.Add(k+2);
                indices.Add(k);indices.Add(k+2);indices.Add(k+3);
            }
            float roof=Mathf.Max(cut*2,d*(1-front));
            Vector3 Corner(int k,float inset,float z)
            {
                float u=k==0||k==5?cut:k==1||k==4?w-cut:k==2||k==3?w-inset:inset;
                float v=k<2?inset:k==2||k==7?cut:k==3||k==6?roof-cut:roof-inset;
                return P(x+u,y+v,z);
            }
            int index=points.Count;
            for(int i=0;i<8;i++)
            {
                var p=Corner(i,lip,h);
                Paint(p);
                if(i<2)continue;
                indices.Add(index);indices.Add(index+i-1);indices.Add(index+i);
            }
            for(int i=0;i<8;i++)
            {
                int j=(i+1)%8;
                Vector3 a=Corner(i,0,h-lip),b=Corner(j,0,h-lip);
                if(projected)Face(Corner(j,lip,h),Corner(i,lip,h),a,b);
                else Quad(Corner(j,lip,h),Corner(i,lip,h),a,b,Trim,Skin.Enamel,skin==Skin.Alley?38:97);
                Vector3 Foot(int k,Vector3 p)
                {
                    p.y=bottom;
                    if(k==4||k==5||projected&&(k==3||k==6))p.z-=d*front;
                    return p;
                }
                if(projected)
                {
                    Face(b,a,Foot(i,a),Foot(j,b));
                    continue;
                }
                var wall=i==4?new Rect(art.x+art.width*cut/w,art.y+art.height*(1-front),
                    art.width*(1-2*cut/w),art.height*front):Steel;
                Quad(b,a,Foot(i,a),Foot(j,b),wall,i==4?skin:Skin.Enamel,i==4?tone:76);
            }
        }

        public void Street(Mesh mesh)
        {
            Quad(P(-32,-18,-.024f),P(45,-18,-.024f),P(45,31,-.024f),P(-32,31,-.024f),default,Skin.Road);
            // Flush service covers and gratings in the walking lanes.
            for(int i=0;i<2;i++)
            {
                float y=i==0?3.783f:9.217f;
                Quad(P(4.36f,y-.2f,0),P(4.77f,y-.2f,0),P(4.77f,y+.2f,0),P(4.36f,y+.2f,0),
                    new Rect(428,351,40,42),Skin.Enamel);
                foreach(float x in new[]{3.04f,9.96f})
                {
                    float v=i==0?1.57f:11.43f;
                    Quad(P(x-.12f,v-.18f,0),P(x+.12f,v-.18f,0),P(x+.12f,v+.18f,0),P(x-.12f,v+.18f,0),
                        new Rect(296,163,24,34),Skin.Enamel);
                }
            }
            Upload(mesh);
        }

        // The fan disks and the fox are separate raised surfaces. Their motors
        // and neon pulse share the arena clock without per-frame object updates.
        void Fan(float x,float y,float z,float r,int tone=128)
        {
            const int steps=20;
            int first=points.Count;
            V(P(x,y,z),0,0,Skin.Fan,tone);
            for(int i=0;i<=steps;i++)
            {
                float angle=i*(2*Mathf.PI/steps);
                float u=Mathf.Cos(angle),v=Mathf.Sin(angle);
                V(P(x+u*r,y+v*r,z-.017f),u,v,Skin.Fan,tone);
                if(i==0)continue;
                indices.Add(first);indices.Add(first+i);indices.Add(first+i+1);
            }
        }

        void Club(float x,float y,float w,float d)
        {
            const float z=RoofHeight;
            Block(x,y,w,d,z,new Rect(450,480,354,228),.216f,.142f);
            float X(float u)=>x+(u-450)*w/354;
            float Y(float v)=>y+(v-480)*(d+(z-.012f)*PitchSlope)/228;
            float radius=.18f*w/3.5f;
            Fan(X(510),Y(574),z+.025f,radius);
            Fan(X(747),Y(574),z+.025f,radius);
            void Facet(Vector2 a,Vector2 b,Vector2 c)
            {
                int start=points.Count;
                void Node(Vector2 v)
                {
                    float h=v.x==627?.164f:.048f;
                    V(P(X(v.x),Y(v.y)+PitchSlope*h,z+h),v.x,v.y,Skin.Fox,128);
                }
                Node(a);Node(b);Node(c);
                indices.Add(start);indices.Add(start+1);indices.Add(start+2);
            }
            var outline=new[]{new Vector2(561,548),new Vector2(572,479),new Vector2(604,521),
                new Vector2(652,521),new Vector2(683,479),new Vector2(694,548),new Vector2(679,581),
                new Vector2(648,597),new Vector2(633,623),new Vector2(620,623),new Vector2(605,597),
                new Vector2(575,582)};
            for(int i=0;i<outline.Length;i++)Facet(new Vector2(627,553),outline[i],outline[(i+1)%outline.Length]);
            light(x+w/2,y,.92f,.89f,Pink*.63f);
            light(x+w/2,y+d,.75f,1.8f,Aqua*.9f);
            for(int i=0;i<2;i++)
            {
                float u=x+w*(i==0?.267f:.733f);
                light(u,y+d+.19f,.542f,1.45f,Gold*1.2f);
                light(u,y-.05f,.46f,.98f,Pink*.68f);
            }
        }

        void CornerShop(float x,float y,float w,float d)
        {
            bool left=x<6.5f,north=y<6.5f;
            // Ramen, arcade, record shop, charging station.
            Rect art=north ? (left?new Rect(78,123,175,204):new Rect(995,123,180,204))
                           : (left?new Rect(75,883,177,197):new Rect(1000,882,177,197));
            const float z=RoofHeight;
            Block(x,y,w,d,z,art,.177f,.165f,Skin.Sign);
            float X(float u)=>x+w*(u-art.x)/art.width;
            float Y(float v)=>y+(d+(z-.012f)*PitchSlope)*(v-art.y)/art.height;
            float fan=left?x+.50f:x+w-.47f;
            if(!north || left)
            {
                float cx=north?X(128):left?X(118):X(1132);
                float cy=north?Y(134):left?Y(892):Y(885);
                Block(cx-.195f,cy-.19f,.39f,.38f,z+.088f,Exhaust,.049f,.08f,Skin.Enamel,128,z-.015f);
                Fan(cx,cy,z+.113f,.145f);
            }
            else
                Block(fan-.18f,y-.054f,.36f,.32f,z+.094f,new Rect(1096,105,35,30),.108f,.15f,Skin.Enamel,128,z-.015f);
            for(int i=0;i<3;i++)
                Block(x+w*.48f+i*.131f,y-.08f,.063f,.199f,z+.153f,new Rect(182,104,8,27),.018f,.3f,Skin.Enamel,128,z-.015f);
            light(x+w*.54f,y-.09f,.688f,1.18f,north==left?Pink:Aqua);
            light(x+w*.28f,y+d+.093f,.54f,1.21f,left?Gold:Aqua);
            light(x+w*.716f,y+d+.11f,.56f,1.34f,left?Aqua:Gold);
            light(left?x+w:x,y+d*.55f,.58f,1.36f,Pink*.74f);
        }

        void Kiosk(float x,float y,float w,float d)
        {
            bool left=x<6.5f;
            const float z=RoofHeight;
            Block(x,y,w,d,z,left?new Rect(143,539,163,141):new Rect(945,538,166,142),.144f,.46f,Skin.Sign);
            float chimney=x+w*(left?.249f:.724f);
            Block(chimney-.068f,y-.052f,.136f,.215f,z+.082f,new Rect(179,531,13,26),.029f,.2f,Skin.Enamel,128,z-.015f);
            Vents.Add(P(chimney,y-.018f,z+.093f));
            Block(x+w*(left?.625f:.192f),y-.062f,.297f,.207f,z+.092f,
                left?new Rect(231,524,26,21):new Rect(979,527,31,18),.04f,.23f,Skin.Enamel,128,z-.015f);
            light(x+w*.33f,y+d+.06f,.484f,1.66f,Gold);
            light(x+w*.744f,y+d+.07f,.553f,1.16f,Gold*.96f);
            light(x+w*.55f,y-.05f,.68f,.878f,left?Gold*.7f:Aqua*.87f);
        }

        public void Market(Mesh mesh,MapData map,bool metro)
        {
            foreach(var r in map.terrain.regions)
            {
                if(r.type!="steel")continue;
                float x=r.x/64f,y=r.y/64f,w=r.width/64f,d=r.height/64f;
                if(r.width==224 || (metro && r.width==176))Club(x,y,w,d);
                else if(r.height==112 || (metro && r.height==96))CornerShop(x,y,w,d);
                else if(r.height==96)Kiosk(x,y,w,d);
                else if(r.height==32)
                {
                    Block(x,y,w,d,.353f,new Rect(31,411,174,51),.064f,.422f);
                    light(x+w*.48f,y+.51f,.96f,1.27f,Aqua);
                }
                else
                {
                    Block(x,y,w,d,.423f,Cover,.058f,.21f);
                    light(x+w*.5f,y+d,.508f,1.07f,Gold*.97f);
                    light(x<6.5f?x-.1f:x+w+.1f,y+d,.46f,1.33f,Pink*.79f);
                }
            }
            for(int i=0;i<2;i++)
            {
                float y=i==0?1.48f:11.52f;
                light(6.5f,y,.72f,1.81f,Aqua*.72f);
                light(5.73f,y,.48f,1.23f,Gold*.84f);
                light(7.27f,y,.48f,1.23f,Gold*.84f);
            }
            if(metro)
            {
                foreach(float x in new[]{.05f,12.95f})
                    light(x,6.5f,.65f,1.28f,new Color(.99f,.014f,.002f));
            }
            Perimeter(metro);
            Upload(mesh);
        }

        // Individual rooftop service bays continue past the camera on wide
        // screens. No building or sign is cut off at the playable boundary.
        void Perimeter(bool metro)
        {
            var vent=new Rect(502,500,46,37);
            var steelPanel=new Rect(516,309,33,10);
            var duct=new Rect(731,503,31,30);
            var fans=new Rect(479,543,62,62);
            var sideSigns=new[]{new Rect(4,120,25,80),new Rect(1223,153,26,70),
                new Rect(2,256,22,82),new Rect(1223,279,25,76)};
            var rim=new[]{new Rect(109,1,113,30),new Rect(280,1,111,34),new Rect(817,0,157,31),
                new Rect(977,0,116,30),new Rect(353,1,107,32),new Rect(690,1228,145,25)};
            var strip=new[]{new Rect(172,13,47,12),new Rect(420,1,37,25),
                new Rect(295,1,29,16),new Rect(743,1231,52,19)};
            for(int side=0;side<2;side++)
            {
                float edge=side==0?0:13;
                float sign=side==0?-1:1;
                for(int j=-1;j<8;j++)
                {
                    for(int band=0;band<5;band++)
                    {
                        int step=(j+2)*13+band*7+side*3;
                        float x=edge+sign*(.164f+band*1.938f);
                        if(side==0)x-=1.923f;
                        float y=j*1.918f-.202f+.325f*(band%3);
                        float h=.39f+.05f*((step*7)%5);
                        Block(x,y,1.921f,1.898f,h,steelPanel,.067f,.1f,Skin.Alley,88);
                        // Set-back rooftops, service ducts and billboard strips.
                        // Keep this layer dimmer than the active combat area.
                        float dx=x+.19f+.15f*(step%3);
                        if(step%4==0)
                        {
                            Block(dx,y+.26f,.825f,.82f,h+.105f,fans,.062f,.068f,Skin.Alley,104,h);
                            Fan(dx+.412f,y+.647f,h+.132f,.238f,38);
                            Block(dx+.89f,y+.24f,.403f,.82f,h+.08f,duct,.047f,.08f,Skin.Alley,90,h);
                        }
                        else
                        {
                            float width=step%2==0?.73f:1.24f;
                            Block(dx,y+.2f,width,.652f,h+.138f,vent,.069f,.137f,Skin.Alley,99,h);
                            Block(dx,y+.938f,1.12f,.319f,h+.09f,rim[step%6],.038f,.09f,Skin.Alley,64,h);
                        }
                        Block(x+.164f,y+1.491f,1.591f,.231f,h+.08f,rim[(step+1)%6],.031f,.19f,Skin.Alley,119,h);
                        if(band==0 || step%2==0)
                            Block(x+.249f+.463f*(step%3),y+1.51f,.516f,.119f,h+.119f,
                                strip[step%4],.023f,.16f,Skin.Enamel,56,h+.075f);
                    }
                }
                for(int j=0;j<13;j++)
                {
                    int k=(j*3+j/4+side*3)%4;
                    float a=edge+sign*.184f;
                    Block(a-.182f,j,.364f,.999f,.72f,new Rect(9,54,21,52),.051f,.108f,Skin.Enamel);
                    if(!metro || j!=6)Block(a-.15f,j+.071f,.30f,.821f,.801f,sideSigns[k],.049f,.056f,Skin.Sign,116,.712f);
                    light(edge-sign*.225f,j+.39f,.66f,.986f,k==2?Aqua:k==1?Gold:Pink);
                    float top=side==0?-.526f:13.259f;
                    Block(j,top,1,.477f,.6f,rim[(j+side)%6],.058f,.133f,Skin.Sign);

                    light(j+.48f,edge-sign*.27f,.548f,1.445f,(j+side)%3==1?Pink:j%2==0?Aqua:Gold);
                }
                for(int j=0;j<8;j++)
                {
                    float x=1.632f*j-.024f;
                    float y=side==0?-2.28f:13.767f;
                    Block(x,y,1.61f,1.76f,.54f,steelPanel,.12f,.086f,Skin.Alley,87);
                    Block(x+.215f,y+.403f,1.18f,.922f,.68f,vent,.073f,.16f,Skin.Alley,105,.54f);
                    Block(x+.21f,y+.261f,1.181f,.102f,.61f,strip[(j+side)%4],.022f,.14f,Skin.Alley,86,.54f);
                }
            }
        }
    }
}
#endif
