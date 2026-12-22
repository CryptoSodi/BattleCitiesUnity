#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using System.Collections.Generic;
using BattleCities.Core;
using UnityEngine;

namespace BattleCities
{
    // The board stays on the normal 64-unit lattice. The artist's sheet is sampled
    // in top-left pixel coordinates on the individual solids, never as a map.
    sealed class ChristmasVillage
    {
        public readonly Material Paint,Glow;
        readonly List<Vector4> bulbs=new List<Vector4>();
        readonly List<Vector3> points=new List<Vector3>();
        readonly List<Vector3> art=new List<Vector3>();
        readonly List<int> indices=new List<int>();
        const int Deck=0, Enamel=1, Glass=2, Ribbon=3, Lamp=4, Window=5, Bow=6;

        public ChristmasVillage(CopperFoundryAssets kit,MapData map,Texture contact,IceHillMesh wood)
        {
            Paint=new Material(kit.village){name="Christmas Village - glass, hammered gold and powder"};
            Paint.SetTexture("_Art",kit.yule);
            Paint.SetTexture("_Frost",kit.frostSheet);
            Paint.SetTexture("_Contact",contact);
            Glow=new Material(Paint){name="Village candlelight",renderQueue=3000};
            Glow.SetFloat("_Halo",1);
            Glow.SetFloat("_ZWrite",0);
            Glow.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.One);
            Quad(new Vector3(-32,-16,-.019f),new Vector3(45,-16,-.019f),
                 new Vector3(45,29,-.019f),new Vector3(-32,29,-.019f),Deck);
            foreach(var r in map.terrain.regions)
            {
                float x=(r.x+r.width*.5f)/64f,y=(r.y+r.height*.5f)/64f;
                if(r.type==BattleTerrain.Ice)
                    Paint.SetVector(x<6.5f?"_West":"_East",new Vector4(r.x,r.y,r.width,r.height)/64f);
                if(r.type!="steel")continue;
                if(r.width>64)Globe(x,y,r.width/64f);
                else if(r.height>r.width)Presents(x,y,r.width/64f,r.height/64f);
                else wood.Brace(x,y);
            }
            wood.Village(this);
        }

        // The same shader clock drives the beads and their additive halos without
        // a per-frame mesh upload or separate point lights.
        public void UploadGlow(Mesh mesh)
        {
            int n=bulbs.Count;
            var p=new Vector3[4*n];
            var uv=new Vector2[4*n];
            var tris=new int[6*n];
            for(int j=0;j<n;j++)
            {
                var b=bulbs[j];
                var pos=new Vector3(b.x,b.z,-b.y)+new Vector3(0,.066f,-.024f);
                Vector3 right=Vector3.right*b.w,down=new Vector3(0,-.342f,-.94f)*b.w;
                int a=j*4;
                p[a]=pos-right-down;p[a+1]=pos+right-down;p[a+2]=pos+right+down;p[a+3]=pos-right+down;
                uv[a]=Vector2.up;uv[a+1]=Vector2.one;uv[a+2]=Vector2.right;
                int i=j*6;
                tris[i]=a;tris[i+1]=a+1;tris[i+2]=a+2;
                tris[i+3]=a;tris[i+4]=a+2;tris[i+5]=a+3;
            }
            mesh.vertices=p;mesh.uv=uv;mesh.triangles=tris;
            mesh.UploadMeshData(true);
            bulbs.Clear();
        }

        public void Upload(Mesh mesh)
        {
            mesh.SetVertices(points);mesh.SetUVs(0,art);mesh.SetTriangles(indices,0);
            mesh.UploadMeshData(true);
            points.Clear();art.Clear();indices.Clear();
            points.TrimExcess();art.TrimExcess();indices.TrimExcess();
        }

        // Geometry uses east, south, up until it crosses the render boundary.
        void Vertex(Vector3 p,float u,float v,int kind)
        {
            points.Add(new Vector3(p.x,p.z,-p.y));
            art.Add(new Vector3(u,v,kind));
        }
        void Join(int a,int b,int c,int d)
        {
            indices.Add(a);indices.Add(b);indices.Add(c);
            indices.Add(a);indices.Add(c);indices.Add(d);
        }
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int kind)
        {
            int n=points.Count;
            Vertex(a,0,0,kind);Vertex(b,1,0,kind);Vertex(c,1,1,kind);Vertex(d,0,1,kind);
            Join(n,n+1,n+2,n+3);
        }
        // A thin luminous bead sits over each catenary, with a soft falloff
        // outside its core. Windows share the same batch as the beads.
        public void Light(Vector3 p,float r)
        {
            var a=new Vector3(r,0,0);
            var b=new Vector3(0,r*.94f,-r*.342f);
            Quad(p-a-b,p+a-b,p+a+b,p-a+b,Lamp);
            bulbs.Add(new Vector4(p.x,p.y,p.z,r*1.28f));
        }
        public void Pane(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
        {
            Quad(a,b,c,d,Window);
            var p=(a+b+c+d)*.25f;
            bulbs.Add(new Vector4(p.x,p.y,p.z,(b-a).magnitude*1.16f));
        }
        public void Roof(Vector3 a,Vector3 b,Vector3 c,Vector3 d)=>Quad(a,b,c,d,7);
        public void Knot(Vector3 p,float r)
        {
            var a=new Vector3(r,0,0);
            var b=new Vector3(0,r*.94f,-r*.342f);
            Quad(p-a-b,p+a-b,p+a+b,p-a+b,Bow);
        }

        // Rounded metal corners, sloped shoulder, then a separate front apron.
        // The apron uses the vertical part of the painting so the bells and bows
        // don't smear over the lid. Each tier has its own bevel.
        void Casket(float x,float y,float w,float depth,float h,float radius,Rect uv,float lip,int kind)
        {
            int n=points.Count;
            const int N=24;
            for(int ring=0;ring<3;ring++)
            {
                float inset=ring==0?.012f:ring==1?0:.032f;
                float z=ring==0?.002f:ring==1?h-.064f:h;
                for(int i=0;i<N;i++)
                {
                    int q=i/6;
                    float angle=(q+(i%6)/5f)*Mathf.PI*.5f;
                    float dx=(q==0||q==3?1:-1)*(w*.5f-radius)+(radius-inset)*Mathf.Cos(angle);
                    float dy=(q<2?1:-1)*(depth*.5f-radius)+(radius-inset)*Mathf.Sin(angle);
                    float u=uv.x+uv.width*(.5f+dx/w);
                    float v=uv.y+(lip-uv.y)*(.5f+dy/depth)+(uv.yMax-lip)*(1-z/h)*Mathf.Clamp01(.5f+dy/depth);
                    Vertex(new Vector3(x+dx,y+dy,z),u,v,kind);
                }
            }
            int center=points.Count;
            Vertex(new Vector3(x,y,h),uv.center.x,(uv.y+lip)*.5f,kind);
            for(int i=0;i<N;i++)
            {
                int a=n+i,b=n+(i+1)%N;
                Join(a,b,b+N,a+N);Join(a+N,b+N,b+2*N,a+2*N);
                indices.Add(a+2*N);indices.Add(b+2*N);indices.Add(center);
            }
        }
        // The falling gift uses the same rounded box and ribbon as the cover.
        // Call after Upload, when the village buffers are empty.
        public Mesh Parcel()
        {
            var gift=new Mesh{name="Santa - falling gift"};
            Casket(0,0,.53f,.53f,.34f,.082f,new Rect(104,425,64,72),474,Ribbon);
            Upload(gift);
            return gift;
        }

        void Presents(float x,float y,float w,float d)
        {
            Casket(x,y-d*.25f,w,d*.5f,.36f,.108f,new Rect(104,349,64,75),404,Ribbon);
            Casket(x,y+d*.25f,w,d*.5f,.36f,.108f,new Rect(104,425,64,72),474,Ribbon);
        }
        void Globe(float x,float y,float w)
        {
            Casket(x,y,w,w,1.41f,.205f,new Rect(474,461,306,309),694,Enamel);
            // A convex glass dome leans out over the back of the music box.
            // Its equator is above the table, so rear traffic passes behind it.
            const int meridians=72, bands=18;
            int first=points.Count;
            float radius=w*139/306f;
            for(int b=0;b<=bands;b++)
            {
                float t=Mathf.PI*.5f*b/bands;
                for(int i=0;i<meridians;i++)
                {
                    float theta=i*Mathf.PI*2/meridians;
                    float u=Mathf.Cos(theta)*Mathf.Sin(t),v=Mathf.Sin(theta)*Mathf.Sin(t);
                    var p=new Vector3(x+u*radius,y+v*radius*.94f,2.12f-v*radius*.342f);
                    p+=new Vector3(0,.342f,.94f)*(Mathf.Cos(t)*radius);
                    Vertex(p,627+u*139,543+v*139,Glass);
                    if(b==0)continue;
                    int a=first+b*meridians+i,c=first+b*meridians+(i+1)%meridians;
                    Join(a,c,c-meridians,a-meridians);
                }
            }
            // Under the glass, close the back of the stand even from a low angle.
            for(int i=0;i<meridians;i++)
            {
                int a=first+bands*meridians+i,c=first+bands*meridians+(i+1)%meridians;
                var pos=points[a];
                Vertex(new Vector3(pos.x,-pos.z,1.38f),art[a].x,art[a].y,Enamel);
                Join(a,c,c+meridians,a+meridians);
            }
        }
    }
}
#endif
