#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using System.Collections.Generic;
using BattleCities.Core;
using UnityEngine;

namespace BattleCities
{
    // Test arena scenery. One fixed batch for the pipework, one rebuildable batch for
    // the living brick cells. Coordinates in this builder are east, south, height.
    sealed class FoundryWorks : System.IDisposable
    {
        readonly Mesh surround, masonry;
        readonly Builder bricks = new Builder();
        readonly bool[] occupied;
        readonly int columns, rows;
        readonly bool[] courseCells;
        const int Iron=0x364057, Edge=0x8695aa, Black=0x101622, Brass=0xe28a4a, Copper=0xc65b32;
        // Vertex alpha encodes the finish for Foundry.shader. GLB vertex alpha is 255.
        const byte Pipe=1, Warning=2, Neon=3, Lamp=4, Dial=5, Brick=6, Enamel=7;

        public FoundryWorks(Transform root, Material material, bool lite, int width=13, int height=13, bool perimeter=true, bool wide=false)
        {
            columns=width*4; rows=height*4;
            occupied=new bool[columns*rows];
            if (wide) courseCells=new bool[occupied.Length];
            masonry=Batch("Kiln brick",root,material);
            masonry.MarkDynamic();
            if (!perimeter) return;
            surround=Batch("Copper perimeter",root,material);
            // The 32x18 kit extends straight runs between fittings. A uniform
            // resize here would distort the dial, elbow radii and cable joints.
            var b=wide ? new Builder(width,height) : new Builder();
            for (int quadrant=0;quadrant<4;quadrant++)
            {
                b.FlipX=(quadrant&1)!=0;
                b.FlipY=(quadrant&2)!=0;
                b.Corner(lite);
            }
            b.Upload(surround);
            if (!wide && (width!=13 || height!=13))
            {
                // Keep the lip outside the board at its original thickness.
                var vertices=surround.vertices;
                for (int i=0;i<vertices.Length;i++)
                {
                    vertices[i].x=Fit(vertices[i].x,width);
                    vertices[i].z=-Fit(-vertices[i].z,height);
                }
                surround.vertices=vertices;
                surround.RecalculateBounds();
            }
            surround.UploadMeshData(true);
        }

        internal static float Fit(float p,int length) => p<=0 ? p : p>=13 ? length+(p-13) : p*length/13;

        static Mesh Batch(string name, Transform root, Material material)
        {
            var go = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(root,false);
            var mesh = new Mesh {name=name};
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial=material;
            return mesh;
        }

        public void SyncBricks(BattleSimulation state, HashSet<int> covered, HashSet<Vector2Int> cells=null)
        {
            System.Array.Clear(occupied,0,occupied.Length);
            foreach (var wall in state.Terrain)
            {
                if(!wall.Brick || !wall.Alive) continue;
                var r=wall.Bounds;
                int x=(int)r.X/16,y=(int)r.Y/16;
                // Nonstandard or temporary cells retain their stock renderer.
                if(r.W!=16 || r.H!=16 || x<0 || y<0 || x>=columns || y>=rows || x*16!=r.X || y*16!=r.Y) continue;
                if(cells!=null && !cells.Contains(new Vector2Int(x,y))) continue;
                occupied[y*columns+x]=true;
                covered.Add(wall.Id);
            }
            if (courseCells!=null)
            {
                LayEagleGuard(state.BaseBounds,false);
                LayEagleGuard(state.RivalBaseBounds,true);
                LayWideCourse(0);
                LayWideCourse(1);
            }
            else LayStaggered(0,0,columns,rows);
            bricks.Upload(masonry);
        }

        // Both HQs have a two-cell guard along the sides and the inward face.
        // Use the square arena's staggered masonry here, then exclude these
        // cells from the wide wall passes so a shot exposes the surviving row.
        void LayEagleGuard(Box eagle,bool north)
        {
            int left=(int)eagle.X/16-2, right=(int)eagle.Right/16+2;
            int top=(int)eagle.Y/16-(north?0:2), bottom=(int)eagle.Bottom/16+(north?2:0);
            LayStaggered(left,top,right,bottom);
            for(int y=top;y<bottom;y++)
                System.Array.Clear(occupied,y*columns+left,right-left);
        }

        void LayStaggered(int left,int firstRow,int right,int bottom)
        {
            // Stagger the two courses independently. Never span an empty cell.
            for(int course=0;course<2;course++)
            for(int y=firstRow;y<bottom;y++)
            for(int x=left;x<right;x++)
            {
                int k=y*columns+x;
                if(!occupied[k])continue;
                bool pair=x+1<right && ((x+y+course)&1)==0 && occupied[k+1];
                float width=pair?.5f:.25f;
                float h=.202f*course;
                int seed=(37*x+19*y+course*13)%11;
                int shade=seed<4 ? 0xde3508 : seed<8 ? 0xf6440d : 0xff5613;
                float top=h+.194f+seed*.00075f;
                bricks.Plate(x*.25f+width*.5f,y*.25f+.125f,width-.008f,.241f,h,top,shade,.022f,.018f,Brick);
                if(pair)x++;
            }
        }

        // Wider fired blocks stay readable across a 32-tile board. Only merge
        // live 16-unit cells. Rebuild both courses when a fragment breaks.
        void LayWideCourse(int course)
        {
            System.Array.Copy(occupied,courseCells,occupied.Length);
            for(int y=0;y<rows;y++)
            for(int x=0;x<columns;x++)
            {
                int k=y*columns+x;
                if (!courseCells[k]) continue;
                int seed=(37*x+19*y+13*course)%11;
                int w=1,h=1;
                int span=course==0 ? 2 : seed<3 ? 2 : 3;
                while(w<span && x+w<columns && courseCells[k+w])w++;
                while(h<2 && y+h<rows)
                {
                    int dx=0;
                    while(dx<w && courseCells[k+h*columns+dx])dx++;
                    if(dx<w)break;
                    h++;
                }
                for(int j=0;j<h;j++)for(int i=0;i<w;i++)courseCells[k+j*columns+i]=false;
                int color=seed<4?0xe83e0b:seed<8?0xf84a0e:0xff6017;
                float lo=course*.232f;
                bricks.Plate((x+w*.5f)*.25f,(y+h*.5f)*.25f,w*.25f-.012f,h*.25f-.012f,
                    lo,lo+.224f+.001f*seed,color,.037f,.032f,Brick);
            }
        }

        public void Dispose()
        {
            BattleVisualLifetime.Release(surround);
            BattleVisualLifetime.Release(masonry);
        }

        sealed class Builder
        {
            readonly List<Vector3> positions=new List<Vector3>(), normals=new List<Vector3>();
            readonly List<Color32> colors=new List<Color32>();
            readonly List<int> indices=new List<int>();
            public bool FlipX, FlipY;
            readonly int width,height;
            int sides;

            public Builder(int width=13,int height=13)
            {
                this.width=width;
                this.height=height;
            }
            const float Tau=2*Mathf.PI;
            static readonly Vector3 Up=Vector3.forward, East=Vector3.right, South=Vector3.up;

            public void Upload(Mesh mesh)
            {
                mesh.Clear();
                if(positions.Count>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(positions);
                mesh.SetNormals(normals);
                mesh.SetColors(colors);
                mesh.SetTriangles(indices,0);
                positions.Clear();normals.Clear();colors.Clear();indices.Clear();
            }

            void Vertex(Vector3 p, Vector3 n, int rgb, byte finish)
            {
                if(FlipX){p.x=width-p.x;n.x=-n.x;}
                if(FlipY){p.y=height-p.y;n.y=-n.y;}
                positions.Add(new Vector3(p.x,p.z,-p.y));
                normals.Add(new Vector3(n.x,n.z,-n.y));
                colors.Add(new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,finish));
            }
            void Triangle(int a,int b,int c)
            {
                indices.Add(a);indices.Add(FlipX==FlipY?b:c);indices.Add(FlipX==FlipY?c:b);
            }
            void Strip(int a,int b,int c,int d)
            {
                Triangle(a,b,c);Triangle(a,c,d);
            }

            // Chamfered footprint, hard side normals and a separate top bevel.
            static Vector3 CornerPoint(int j,float w,float d,float cut)
            {
                float x=(j==0||j>=5)?-w:w, y=(j<=2||j==7)?-d:d;
                if(j==0||j==1||j==4||j==5)x-=Mathf.Sign(x)*cut;
                else y-=Mathf.Sign(y)*cut;
                return new Vector3(x,y,0);
            }
            public void Plate(float x,float y,float width,float depth,float lo,float hi,int rgb,
                float cut=.045f,float lip=.016f,byte finish=Enamel)
            {
                Vector3 center=new Vector3(x,y,hi);
                float w=width*.5f,d=depth*.5f;
                lip=Mathf.Min(lip,(hi-lo)*.8f);
                int first=positions.Count;
                for(int j=0;j<8;j++)
                    Vertex(center+CornerPoint(j,w-lip,d-lip,cut*.72f),Up,rgb,finish);
                for(int j=1;j<7;j++)Triangle(first,first+j,first+j+1);
                for(int j=0;j<8;j++)
                {
                    int k=(j+1)%8;
                    Vector3 a=center+CornerPoint(j,w,d,cut)-Up*lip,b=center+CornerPoint(k,w,d,cut)-Up*lip;
                    Vector3 n=Vector3.Cross(b-a,Up).normalized;
                    int v=positions.Count;
                    Vertex(a-Up*(hi-lo-lip),n,rgb,finish);Vertex(b-Up*(hi-lo-lip),n,rgb,finish);
                    Vertex(b,n,rgb,finish);Vertex(a,n,rgb,finish);
                    Strip(v,v+1,v+2,v+3);
                    var bevel=(n+Up).normalized;
                    Vertex(a,bevel,rgb,finish);Vertex(b,bevel,rgb,finish);
                    Vertex(center+CornerPoint(k,w-lip,d-lip,cut*.72f),bevel,rgb,finish);
                    Vertex(center+CornerPoint(j,w-lip,d-lip,cut*.72f),bevel,rgb,finish);
                    Strip(v+4,v+5,v+6,v+7);
                }
            }

            // Rings swept over a path give continuous highlights around elbows and cables.
            void Ring(Vector3 p, Vector3 axis, float radius, int rgb, byte finish, int n, bool join, float slope=0)
            {
                Vector3 a=axis.z==1?East:Up;
                Vector3 b=Vector3.Cross(axis,a);
                int start=positions.Count;
                for(int j=0;j<n;j++)
                {
                    float theta=j*Tau/n;
                    var v=a*Mathf.Cos(theta)+b*Mathf.Sin(theta);
                    Vertex(p+radius*v,(v+axis*slope).normalized,rgb,finish);
                    if(join)
                    {
                        int i=start+j,k=start+(j+1)%n;
                        Strip(i-n,k-n,k,i);
                    }
                }
            }
            void Tube(Vector3 start, Vector3 axis, float length, float r, int rgb, byte finish=Pipe, int n=0)
            {
                if(n==0)n=sides;
                Ring(start,axis,r,rgb,finish,n,false);
                Ring(start+axis*length,axis,r,rgb,finish,n,true);
            }
            void Collar(Vector3 p,Vector3 axis,float width,float r,int rgb,byte finish=Pipe)
            {
                var a=p-axis*(width*.5f);
                var b=p+axis*(width*.5f);
                float bevel=Mathf.Min(width*.24f,.03f);
                Ring(a,axis,r-.075f,rgb,finish,sides,false,-2);
                Ring(a+axis*bevel,axis,r,rgb,finish,sides,true);
                Ring(b-axis*bevel,axis,r,rgb,finish,sides,true);
                Ring(b,axis,r-.075f,rgb,finish,sides,true,2);
            }
            void Disk(Vector3 p,float radius,float height,int rgb,byte finish=Enamel,int n=12)
            {
                Ring(p,Up,radius,rgb,finish,n,false);
                p+=Up*height;
                Ring(p,Up,radius,rgb,finish,n,true);
                int start=positions.Count;
                for(int i=0;i<n;i++)
                {
                    float a=Tau*i/n;
                    Vertex(p+new Vector3(Mathf.Cos(a)*radius,Mathf.Sin(a)*radius,0),Up,rgb,finish);
                    if(i>1) Triangle(start,start+i-1,start+i);
                }
            }
            void Stud(float x,float y,float z,float r=.046f)
            {
                var p=new Vector3(x,y,z);
                Disk(p,r*1.18f,.012f,Black,Enamel,8);
                Ring(p+Up*.012f,Up,r,Edge,Pipe,8,false,.25f);
                Ring(p+Up*(.012f+r*.52f),Up,r*.69f,Edge,Pipe,8,true,2);
                Ring(p+Up*(.012f+r*.58f),Up,0,Edge,Pipe,8,true,12);
            }

            void Pilot(float x,float y,bool horizontal)
            {
                Plate(x,y,horizontal?.69f:.40f,horizontal?.4f:.73f,.34f,.64f,Iron,.075f,.032f);
                Plate(x,y,horizontal?.32f:.19f,horizontal?.19f:.32f,.64f,.665f,Black,.076f);
                Plate(x,y,horizontal?.236f:.112f,horizontal?.112f:.236f,.665f,.69f,0x2affff,.051f,.009f,Neon);
                for(int k=-1;k<=1;k+=2)Stud(x+(horizontal?k*.251f:0),y+(horizontal?0:k*.264f),.64f);
            }

            void Gauge()
            {
                var c=new Vector3(1.95f,-.42f,.29f);
                Disk(c,.406f,.316f,Black,Enamel,32);
                Disk(c+Up*.316f,.374f,.039f,Brass,Pipe,32);
                Disk(c+Up*.355f,.315f,.01f,Black,Enamel,32);
                Disk(c+Up*.365f,.289f,.009f,0xffefd2,Dial,32);
                // Raised round-section brass bezel.
                for(int j=0;j<=6;j++)
                {
                    float a=j*Mathf.PI/6;
                    Ring(c+Up*(.356f+Mathf.Sin(a)*.036f),Up,.335f+.035f*Mathf.Cos(a),
                        Brass,Pipe,32,j>0,Mathf.Sin(a)*2);
                }
                Stud(c.x,c.y,.665f,.04f);
                var stack=new Vector3(.98f,-.013f,.287f);
                Disk(stack,.178f,.18f,Iron,Enamel,8);
                Disk(stack+Up*.159f,.153f,.025f,Black);
                Disk(stack+Up*.18f,.127f,.06f,Brass,Pipe);
                Disk(stack+Up*.24f,.088f,.008f,Black);
            }

            void Loom(int index, int rgb, float offset)
            {
                const int steps=14;
                for(int i=0;i<=steps;i++)
                {
                    float u=i/(float)steps;
                    float v=Mathf.Clamp01((u-.1f)*1.43f);
                    float y=-.429f+index*.131f-.272f*v*v*(3-2*v);
                    var dir=new Vector3(1,-1.57f*v*(1-v),0).normalized;
                    Ring(new Vector3(offset+2.92f+1.77f*u,y,.27f),dir,.059f,rgb,Pipe,8,i>0);
                }
            }

            public void Corner(bool lite)
            {
                sides=lite?12:20;
                float dx=(width-13)*.5f, dy=(height-13)*.5f;
                // Steel bed, lip and recessed pump housings extend out of the playable rectangle.
                Plate(-.45f,2.82f+dy*.5f,.90f,7.37f+dy,-.018f,.072f,0x28354b,.09f,.032f);
                Plate(3.255f+dx*.5f,-.45f,6.486f+dx,.90f,-.018f,.075f,0x263044,.036f,.028f);
                Plate(-.05f,2.58f+dy*.5f,.102f,4.79f+dy,.074f,.126f,Iron,.03f,.014f);
                Plate(4.74f+dx*.5f,-.051f,3.51f+dx,.104f,.075f,.15f,Iron,.024f);
                Plate(-.41f,-.42f,.92f,.92f,.08f,.117f,0x542918,.15f);
                Stud(-.687f,-.688f,.117f,.068f);
                Plate(dx+5.18f,-.39f,2.62f,.749f,.08f,.177f,0x34435b,.074f,.028f);
                Plate(dx+5.94f,-.346f,1.117f,.652f,.18f,.287f,Iron,.064f,.028f);
                Stud(dx+5.535f,-.184f,.287f);
                Stud(dx+5.535f,-.51f,.287f);

                // Supply lines and right-angle return.
                var x=new Vector3(.395f,-.42f,.35f);
                var y=new Vector3(-.42f,.395f,.35f);
                Tube(x,East,2.58f+dx,.259f,Copper);
                Tube(y,South,4.64f+dy,.259f,Copper);
                Collar(y+South*(4.556f+dy),South,.118f,.312f,Iron);
                for(int j=0;j<=12;j++)
                {
                    float a=Mathf.PI*.5f*j/12;
                    var center=new Vector3(.395f-.815f*Mathf.Sin(a),.395f-.815f*Mathf.Cos(a),.35f);
                    Ring(center,new Vector3(-Mathf.Cos(a),Mathf.Sin(a),0),.259f,Copper,Pipe,sides,j>0);
                }
                Collar(x,East,.325f,.317f,Black,Warning);
                Collar(x+East*.9f,East,.13f,.309f,Copper);
                Collar(x+East*(2.265f+dx),East,.248f,.321f,Copper);
                Collar(x+East*(2.53f+dx),East,.171f,.305f,Black);
                Collar(y,South,.17f,.314f,Copper);
                Collar(y+South*1.28f,South,.134f,.309f,Copper);
                Collar(y+South*2.16f,South,.165f,.319f,Copper);
                Collar(y+South*3.13f,South,.161f,.318f,Copper);
                Collar(y+South*(4.34f+dy),South,.353f,.332f,Black,Warning);
                // Bridge the extra span with couplings and an illuminated
                // support between the gauge and the central cable bundle.
                if(dx>0)
                {
                    float mid=2.53f+dx*.5f;
                    Collar(x+East*2.265f,East,.248f,.321f,Copper);
                    for(int s=-1;s<=1;s+=2)
                    {
                        Collar(x+East*(mid-.395f+s*1.08f),East,.182f,.31f,Copper);
                        Collar(x+East*(mid-.395f+s*2.82f),East,.33f,.316f,Black,Warning);
                    }
                    Pilot(mid,-.42f,true);
                    for(int j=0;j<8;j++) Stud(3.28f+j*1.19f,-.07f,.15f,.035f);
                }
                if(dy>0)
                {
                    Collar(y+South*4.28f,South,.18f,.319f,Copper);
                    Collar(y+South*5.59f,South,.161f,.318f,Copper);
                    for(int j=4;j<6;j++) Stud(-.087f,.724f+1.154f*j,.125f,.032f);
                }
                Gauge();
                Pilot(-.42f,2.105f,false);
                Pilot(dx+4.908f,-.418f,true);
                Loom(-1,0x237595,dx);Loom(0,0x1d2939,dx);Loom(1,0xb42226,dx);
                Plate(dx+3.385f,-.49f,.22f,.65f,.14f,.404f,Iron,.04f);
                Stud(dx+3.385f,-.68f,.404f);Stud(dx+3.385f,-.30f,.404f);
                Plate(dx+4.665f,-.682f,.22f,.432f,.174f,.422f,Iron,.046f,.024f);
                Stud(dx+4.663f,-.788f,.424f,.038f);
                Plate(dx+3.834f,-.196f,.314f,.248f,.177f,.226f,Black,.051f);
                Plate(dx+3.834f,-.196f,.16f,.104f,.226f,.248f,0xff751a,.036f,.018f,Lamp);
                for(int k=0;k<3;k++)
                    Plate(dx+5.831f+k*.178f,-.355f,.085f,.315f,.287f,.307f,Black,.029f,.008f);

                // Shielded return section and safety brackets beside the hot trough.
                Plate(-.447f,dy+5.717f,.774f,1.562f,.079f,.235f,Iron,.065f,.034f);
                Plate(-.425f,dy+5.826f,.451f,1.349f,.235f,.243f,Black,.061f,.004f);
                for(int k=0;k<6;k++)
                    Plate(-.428f,dy+5.267f+.217f*k,.395f,.108f,.242f,.279f,0x657182,.023f);
                Plate(-.405f,dy+5.088f,.717f,.338f,.12f,.642f,Iron,.078f,.032f);
                Stud(-.402f,dy+5.088f,.642f,.079f);
                for(int j=0;j<4;j++)Stud(-.087f,.724f+1.154f*j,.125f,.032f);
                for(int j=0;j<3;j++)Stud(-.725f,dy+5.385f+.45f*j,.235f,.034f);

                // Secondary service lines and catwalks for wide screens and zoom-out.
                // Clip the last segment at the mirror seam.
                int segments=dy>0?7:5;
                float spacing=dy>0?(height*.5f+.6f)/segments:1.57f;
                for(int k=0;k<segments;k++)
                {
                    float a=-.6f+k*spacing;
                    float length=Mathf.Min(spacing-.02f,height*.5f-.01f-a);
                    Plate(-1.42f,a+length/2,.91f,length,-.012f,.042f,0x172132,.068f);
                    if(k%2==1)
                    {
                        Plate(-1.376f,a+.79f,.685f,1.05f,.04f,.109f,0x243345,.081f,.032f);
                        Plate(-1.376f,a+.789f,.54f,.863f,.109f,.128f,Black,.045f,.01f);
                        for(int i=0;i<6;i++)Plate(-1.382f,a+.451f+i*.134f,.51f,.065f,.129f,.159f,Iron,.017f,.009f);
                        Stud(-1.416f,a+.148f,.042f,.047f);
                    }
                    else
                    {
                        Tube(new Vector3(-1.36f,a,.12f),South,length,.128f,0x633320,Pipe,10);
                        Tube(new Vector3(-1.65f,a,.107f),South,length,.065f,Iron,Pipe,8);
                        if(k==segments-1)continue;
                        Plate(-1.43f,a+.788f,.78f,.169f,.04f,.28f,Iron,.032f);
                        Stud(-1.16f,a+.788f,.28f);
                    }
                }
            }
        }
    }
}
#endif
