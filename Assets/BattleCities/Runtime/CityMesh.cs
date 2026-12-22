#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using System.Collections.Generic;
using BattleCities.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace BattleCities
{
    // Local coordinates are east, south, height in tiles. All UV rectangles
    // reference the original 1254px city art, measured from the upper left.
    sealed partial class CityMesh
    {
        enum Finish : byte { Stone, Iron=2, Timber, Water, Leaf, House, Roof, Stucco, Star, Joint, Bank, Metal, Foliage, Blossom }
        readonly List<Vector3> vertices=new List<Vector3>(), normals=new List<Vector3>();
        readonly List<Vector2> uv=new List<Vector2>();
        readonly List<Color32> colors=new List<Color32>();
        readonly List<int> triangles=new List<int>();
        static Vector3 P(float x,float y,float h)=>new Vector3(x,h,-y);
        static Rect Art(float x,float y,float w,float h)=>new Rect(x,y,w,h);

        public void Upload(Mesh mesh)
        {
            mesh.Clear();
            if(vertices.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetColors(colors);
            mesh.SetTriangles(triangles,0);
            vertices.Clear();normals.Clear();uv.Clear();colors.Clear();triangles.Clear();
        }
        void V(Vector3 p,Vector3 n,float u,float v,Finish kind,int tone)
        {
            vertices.Add(p);normals.Add(n);
            // Water stores the distances to the nearest decks instead of atlas UVs.
            uv.Add(kind==Finish.Water ? new Vector2(p.x-u,v-p.x)
                : new Vector2((u+.5f)/1254,1-(v+.5f)/1254));
            colors.Add(new Color32((byte)kind,(byte)tone,0,255));
        }
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Rect art,Finish kind,int tone=128)
        {
            var n=Vector3.Cross(b-a,d-a).normalized;
            int i=vertices.Count;
            V(a,n,art.x,art.y,kind,tone);V(b,n,art.xMax,art.y,kind,tone);
            V(c,n,art.xMax,art.yMax,kind,tone);V(d,n,art.x,art.yMax,kind,tone);
            triangles.Add(i);triangles.Add(i+1);triangles.Add(i+2);
            triangles.Add(i);triangles.Add(i+2);triangles.Add(i+3);
        }
        void Top(float x,float y,float w,float d,float z,Rect art,Finish kind,int tone=128)
            =>Quad(P(x,y,z),P(x+w,y,z),P(x+w,y+d,z),P(x,y+d,z),art,kind,tone);

        // Limestone courses with staggered joints, interrupted by the canal.
        void Court(float north,float south,int seed)
        {
            int row=seed;
            for(float y=north;y<south-.001f;)
            {
                float h=Mathf.Min(south-y,.805f);
                // Continue the existing courses under the alleys on wide displays.
                float first=-3-(row*7%9)*.43f;
                for(float x=first;x>-10;x-=3.15f)
                    Top(x-3.15f,y,3.15f,h,-.023f,Art(488,426,257,61*h/.805f),Finish.Stone);
                int i=0;
                for(float x=first;x<23;)
                {
                    int k=(row*17+i*7)%6;
                    Rect tex=k==0?Art(424,254,327,61):k==1?Art(488,426,257,61):
                        k==2?Art(488,763,257,45):k==3?Art(133,427,218,66):
                        k==4?Art(488,915,254,62):Art(145,760,215,48);
                    float w=tex.width/81;
                    if((row+i)%2==0){tex.x+=tex.width;tex.width*=-1;}
                    tex.height*=h/.805f;
                    Top(x,y,w,h,-.023f,tex,Finish.Stone,125+(row*11+i*5)%8);
                    x+=w;i++;
                }
                y+=h;
                row++;
            }
        }

        const float WaterLevel=-.68f;
        public void Ground(MapData map,Material material)
        {
            foreach(var r in map.terrain.regions)
            {
                if(r.type!="water")continue;
                float north=r.y/64f,south=(r.y+r.height)/64f;
                Court(-5,-2,4);Court(-2,north,0);
                Court(south,15,7);Court(15,18,11);
                material.SetVector("_Canal",new Vector4(north,south,WaterLevel,0));
            }
            foreach(var part in BattleBridgeLayout.TerrainRegions(map))
            {
                if(part.type!="water")continue;
                float west=part.x==0?-32:part.x/64;
                float east=part.x+part.width==832?45:(part.x+part.width)/64;
                Top(west,part.y/64,east-west,part.height/64,WaterLevel,Art(west,east,0,0),Finish.Water);
            }
            // The distant streets remain covered on ultrawide and inspection cameras.
            Top(-32,-20,77,45,WaterLevel-.1f,default,Finish.Roof,88);
        }

        // Octagonal blocks with a bevel, recessed mortar and vertical courses.
        void Block(float x,float y,float w,float d,float h,float corner,Rect top,Rect sides,Finish kind,int tone=128)
        {
            float q=Mathf.Min(corner,Mathf.Min(w,d)*.22f);
            float bevel=Mathf.Min(.028f,q*.65f);
            Vector3 A(int j,float inset,float height)
            {
                float u=j==0||j==5?q:j==1||j==4?w-q:j==2||j==3?w-inset:inset;
                float v=j==0||j==1?inset:j==2||j==7?q:j==3||j==6?d-q:d-inset;
                return P(x+u,y+v,height);
            }
            int start=vertices.Count;
            for(int i=0;i<8;i++)
            {
                var a=A(i,bevel,h);
                V(a,Vector3.up,top.x+top.width*((a.x-x)/w),top.y+top.height*((-a.z-y)/d),kind,tone);
                if(i<2)continue;
                triangles.Add(start);triangles.Add(start+i-1);triangles.Add(start+i);
            }
            for(int i=0;i<8;i++)
            {
                int j=(i+1)%8;
                Quad(A(j,bevel,h),A(i,bevel,h),A(i,0,h-bevel),A(j,0,h-bevel),
                    Art(top.x+2,top.y+1,top.width*.7f,1),kind,Mathf.Min(tone+52,255));
                Quad(A(j,0,h-bevel),A(i,0,h-bevel),A(i,0,-.03f),A(j,0,-.03f),sides,kind,tone);
            }
        }
        void Steel(float x,float y)
        {
            Block(x+.064f,y+.06f,.872f,.881f,.496f,.072f,Art(595,335,64,59),Art(596,393,62,15),Finish.Iron);
        }

        // Layered crown, kept low enough for players to retain their identity
        // when moving through the map's passable jungle cells.
        void Hedge(float x,float y)
        {
            for(int i=0;i<4;i++)
            for(int j=0;j<4;j++)
            {
                Vector3 Point(int u,int v)
                {
                    float a=u*.25f,b=v*.25f;
                    float dome=1-1.62f*((a-.5f)*(a-.5f)+(b-.5f)*(b-.5f));
                    return P(x+.057f+a*.886f,y+.081f+b*.899f,.11f+.459f*dome);
                }
                Quad(Point(i,j),Point(i+1,j),Point(i+1,j+1),Point(i,j+1),
                    Art(224+i*16.5f,251+j*19.5f,16.5f,19.5f),Finish.Leaf);
            }
        }
        void Quay(float x0,float x1,float y,bool north)
        {
            int i=0;
            for(float x=x0;x<x1-.01f;i++)
            {
                float w=Mathf.Min(x1-x,.427f+.043f*(i%3));
                float u=346+(i%3)*42;
                float t=north?502:711;
                float edge=north?y-.205f:y-.085f;
                Top(x,edge,w,.29f,.031f,Art(u,t,41,17),Finish.Stone);
                Quad(P(x,edge+.29f,.031f),P(x+w,edge+.29f,.031f),P(x+w,edge+.29f,-.09f),P(x,edge+.29f,-.09f),
                    Art(u,t+17,41,north?17:11),Finish.Joint);
                x+=w;
            }
        }
        // Two staggered courses below the coping. Projecting corner stones
        // catch light on the reveal above the waterline.
        void RetainingWall(float start,float end,float edge,bool north)
        {
            for(int row=0;row<2;row++)
            {
                float top=row==0?-.064f:-.362f;
                float bottom=row==0?-.374f:WaterLevel-.036f;
                float face=edge+(north?1:-1)*(row==0?.057f:.038f);
                int index=row*2;
                for(float x=start;x<end-.001f;index++)
                {
                    float span=index==2 && row==1?.235f:.45f+.05f*(index%3);
                    float b=Mathf.Min(end,x+span);
                    var stone=Art(490+(index%5)*44,428,39,26);
                    float dx=Mathf.Min(.018f,(b-x)*.21f);
                    float lip=face+(north?.024f:-.024f);
                    int tone=105+(index*13)%38;
                    void Strip(float a,float l,float c,float r,int shade)
                    {
                        var v0=P(a,l,top);var v1=P(c,r,top);
                        var v2=P(c,r,bottom);var v3=P(a,l,bottom);
                        if(north)Quad(v0,v1,v2,v3,stone,Finish.Bank,shade);
                        else Quad(v1,v0,v3,v2,stone,Finish.Bank,shade);
                    }
                    Strip(x,face,x+dx,lip,70);
                    Strip(x+dx,lip,b-dx,lip,tone);
                    Strip(b-dx,lip,b,face,95);
                    x=b;
                }
            }
        }

        // Supports stay below deck level and use the actual bridge width.
        void Piers(float x,float y,float w,float d,bool plaza)
        {
            for(int side=0;side<2;side++)
            {
                float edge=side==0?x:x+w;
                float depth=WaterLevel-.055f;
                float inset=side==0?.1f:-.1f;
                float a=side==0?y:y+d,b=side==0?y+d:y;
                Quad(P(edge,a,.006f),P(edge,b,.006f),P(edge,b,-.151f),P(edge,a,-.151f),
                    Art(214,526,68,30),plaza?Finish.Joint:Finish.Timber,88);
                int count=plaza?2:3;
                for(int i=0;i<count;i++)
                {
                    float middle=y+.44f+(d-.88f)*i/(count-1);
                    float radius=plaza?.16f:.132f;
                    float cx=edge+inset;
                    float l=cx-radius,r=cx+radius;
                    var tex=plaza?Art(489,766,37,24):Art(218,541,50,30);
                    float front=middle+radius;
                    Quad(P(l,front,-.021f),P(r,front,-.021f),P(r,front,depth),P(l,front,depth),
                        tex,Finish.Bank,92);
                    Top(l,middle-radius,2*radius,2*radius,-.049f,Art(195,566,14,20),Finish.Iron,95);
                }
            }
        }

        void Bridge(MapObjectData deck)
        {
            float x=deck.x/64,y=deck.y/64-.176f,w=deck.width/64,d=deck.height/64+.352f;
            Piers(x,y,w,d,deck.type=="city-plaza");
            if(deck.type=="city-plaza")
            {
                // The inset star, cut stone frame and mooring bolts are separate
                // faces so they catch sunlight at different angles.
                Top(x,y,w,d,.012f,Art(520,493,214,244),Finish.Star);
                float lip=w*.09f;
                Top(x,y,w,lip,.043f,Art(520,493,214,20),Finish.Star);
                Top(x,y+d-lip,w,lip,.043f,Art(520,716,214,20),Finish.Star);
                for(int i=0;i<2;i++)
                {
                    Top(x+i*(w-lip),y+lip,lip,d-2*lip,.043f,Art(520+i*195,513,19,202),Finish.Star);
                    for(int j=0;j<2;j++)
                    {
                        float cx=x+(i==0?.081f:.919f)*w,cy=y+(j==0?.063f:.93f)*d;
                        Block(cx-.114f,cy-.106f,.228f,.212f,.079f,.078f,Art(528,500,17,16),Art(532,516,10,2),Finish.Iron);
                    }
                }
                Quad(P(x,y+d,.043f),P(x+w,y+d,.043f),P(x+w,y+d,-.033f),P(x,y+d,-.033f),Art(520,736,214,11),Finish.Joint);
                return;
            }
            float rail=w*.181f;
            for(int i=0;i<8;i++)
            {
                float a=y+i*d/8;
                Top(x+rail,a,w-rail*2,d/8,.008f,Art(215,501+i*29,68,29),Finish.Timber,124+(i*5)%10);
            }
            for(int k=0;k<2;k++)
            {
                float u=x+(w-rail)*k;
                Top(u,y,rail,d,.044f,Art(193+94*k,501,18,233),Finish.Iron);
                Quad(P(u,y+d,.044f),P(u+rail,y+d,.044f),P(u+rail,y+d,-.037f),P(u,y+d,-.037f),Art(194,733,16,8),Finish.Iron);
            }
        }

        public void Town(MapData map)
        {
            foreach(var region in map.terrain.regions)
            {
                float x=region.x/64f,y=region.y/64f;
                if(region.type=="steel")Steel(x,y);
                if(region.type=="jungle")Hedge(x,y);
                if(region.type=="water")
                {
                    float south=(region.y+region.height)/64f;
                    Banks(y,south);
                }
            }
            foreach(var deck in map.objects)
                if(deck.bridge && deck.role=="groundDetail")Bridge(deck);
            // Use the same cut rectangles as collision so the rendered coping
            // never crosses an entrance, even if the decks are reordered.
            foreach(var part in BattleBridgeLayout.TerrainRegions(map))
            {
                if(part.type!="water")continue;
                float west=part.x/64, east=(part.x+part.width)/64;
                if(west==0)west=-10;
                if(east==13)east=23;
                Quay(west,east,part.y/64,true);
                Quay(west,east,(part.y+part.height)/64,false);
                RetainingWall(west,east,part.y/64,true);
                RetainingWall(west,east,(part.y+part.height)/64,false);
            }
        }
    }
}
#endif
