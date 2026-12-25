#if UNITY_EDITOR || (UNITY_WEBGL && BATTLE_COPPER_TEST)
using UnityEngine;

namespace BattleCities
{
    // All street furniture is part of the existing static town batch, outside
    // the playable square. The atlas supplies individual surface materials.
    sealed partial class CityMesh
    {
        readonly System.Action<Vector2,float> streetContact;
        public CityMesh(System.Action<Vector2,float> streetContact) => this.streetContact=streetContact;

        static readonly Rect Sandstone=Art(490,428,38,27);
        static readonly Rect Marble=Art(357,505,27,11);
        static readonly Rect Bronze=Art(614,602,20,15);
        static readonly Rect WroughtIron=Art(604,398,44,7);
        static readonly Rect TerraCotta=Art(439,360,31,20);
        static readonly Rect Leaves=Art(234,262,49,55);
        static readonly Rect Azalea=Art(372,2,47,27);

        // Turn a stone or clay profile around a vertical axis. The final
        // horizontal course closes the cap without a second mesh.
        void Band(Vector2 at,float low,float r0,float high,float r1,Rect tex,Finish kind,int tone=128)
        {
            const int sides=12;
            int first=vertices.Count;
            for(int i=0;i<=sides;i++)
            {
                float a=i*(2*Mathf.PI/sides);
                float u=Mathf.Cos(a),v=Mathf.Sin(a);
                var normal=new Vector3(u*(high-low),r0-r1,-v*(high-low)).normalized;
                void Point(float r,float h)
                {
                    float scale=.5f*r/Mathf.Max(r0,r1);
                    V(P(at.x+r*u,at.y+r*v,h),normal,tex.x+tex.width*(.5f+u*scale),
                        tex.y+tex.height*(.5f+v*scale),kind,tone);
                }
                Point(r0,low);Point(r1,high);
                if(i==0)continue;
                int k=first+2*i;
                triangles.Add(k-2);triangles.Add(k);triangles.Add(k-1);
                if(r1==0)continue;
                triangles.Add(k);triangles.Add(k+1);triangles.Add(k-1);
            }
        }

        void Bollard(Vector2 at)
        {
            streetContact(at,.17f);
            Band(at,-.023f,.177f,.119f,.177f,Sandstone,Finish.Stone,92);
            Band(at,.119f,.177f,.153f,.124f,Marble,Finish.Stone);
            Band(at,.153f,.124f,.354f,.116f,Sandstone,Finish.Stone,112);
            Band(at,.354f,.13f,.401f,.13f,Bronze,Finish.Metal,103);
            Band(at,.401f,.147f,.462f,.147f,Sandstone,Finish.Stone,105);
            Band(at,.462f,.147f,.49f,.12f,Marble,Finish.Stone,152);
            Band(at,.49f,.12f,.49f,0,Sandstone,Finish.Stone,126);
            Band(at,.491f,.052f,.495f,.043f,WroughtIron,Finish.Metal);
            Band(at,.495f,.043f,.511f,0,Bronze,Finish.Metal,117);
        }

        // Each span is anchored to the metal collars. The alternating widths
        // read as interlocking links even when a chain runs up the screen.
        void Chain(Vector2 a,Vector2 b)
        {
            var line=(b-a).normalized;
            var across=new Vector2(-line.y,line.x);
            int count=Mathf.RoundToInt((Vector2.Distance(a,b)-.19f)/.103f);
            float pitch=(Vector2.Distance(a,b)-.19f)/count;
            for(int j=0;j<count;j++)
            {
                float t=(j+.5f)/count;
                float sag=4*t*(1-t);
                var center=Vector2.Lerp(a+line*.095f,b-line*.095f,t)+across*(sag*.061f);
                int first=vertices.Count;
                for(int i=0;i<8;i++)
                {
                    float angle=i*Mathf.PI*.25f;
                    float u=Mathf.Cos(angle),v=Mathf.Sin(angle);
                    var radial=line*u+across*v;
                    var normal=new Vector3(radial.x,.83f,-radial.y).normalized;
                    for(int edge=0;edge<2;edge++)
                    {
                        float width=(j%2==0?.048f:.031f)-edge*.024f;
                        var q=center+line*(u*(pitch*.71f-edge*.024f))+across*(v*width);
                        V(P(q.x,q.y,.378f-.223f*sag+.012f*edge),normal,609+u*4,401+v*2,
                            Finish.Metal,edge==0?76:159);
                    }
                    int k=first+i*2,next=first+(i+1)%8*2;
                    triangles.Add(k);triangles.Add(next);triangles.Add(k+1);
                    triangles.Add(next);triangles.Add(next+1);triangles.Add(k+1);
                }
            }
        }

        void Railing(Vector2 a,Vector2 b,int spans)
        {
            Bollard(a);
            var last=a;
            for(int i=1;i<=spans;i++)
            {
                var p=Vector2.Lerp(a,b,(float)i/spans);
                Chain(last,p);
                Bollard(p);
                last=p;
            }
        }

        void Curb(Vector2 a,Vector2 b)
        {
            int count=Mathf.CeilToInt(Vector2.Distance(a,b)/.54f);
            Vector2 step=(b-a)/count;
            float w=step.x==0?.253f:Mathf.Abs(step.x)-.009f;
            float d=step.y==0?.253f:Mathf.Abs(step.y)-.009f;
            for(int i=0;i<count;i++)
            {
                var c=a+step*(i+.5f);
                Block(c.x-w*.5f,c.y-d*.5f,w,d,.065f,.037f,
                    Art(488+(i%5)*43,428,40,24),Marble,Finish.Stone,102+i*7%17);
            }
        }

        // A lobed crown with a slightly irregular outline, textured from
        // overhead so the leaves remain legible on the steep camera.
        void Crown(Vector2 at,float baseHeight,float radius,float height,Rect tex,Finish kind,int tone)
        {
            const int sides=12;
            int first=vertices.Count;
            float seed=at.x*37+at.y*43;
            for(int row=0;row<=4;row++)
            for(int i=0;i<sides;i++)
            {
                float angle=i*2*Mathf.PI/sides+row*.14f;
                float u=Mathf.Cos(angle),v=Mathf.Sin(angle);
                float variation=Mathf.Sin(i*7.3f+row*5.1f+seed);
                float r=(row==0?.68f:row==1?1:row==2?.87f:row==3?.51f:0)*(1+.11f*variation);
                float h=row==0?0:row==1?.26f:row==2?.62f:row==3?.86f:1;
                var n=new Vector3(u*r,(h-.17f)*radius*2/height,-v*r).normalized;
                V(P(at.x+u*r*radius,at.y+v*r*radius,baseHeight+height*(h+.052f*r*variation)),
                    n,tex.x+tex.width*(.5f+u*r*.45f),tex.y+tex.height*(.5f+v*r*.45f),kind,tone);
                if(row==4)continue;
                int k=first+row*sides+i,j=first+row*sides+(i+1)%sides;
                triangles.Add(k);triangles.Add(j);triangles.Add(k+sides);
                if(row==3)continue;
                triangles.Add(j);triangles.Add(j+sides);triangles.Add(k+sides);
            }
        }

        void Urn(float x,float y,bool cypress)
        {
            var p=new Vector2(x,y);
            float r=cypress?.315f:.267f;
            streetContact(p,r*.83f);
            Band(p,-.023f,r*.68f,.27f,r*.95f,TerraCotta,Finish.Stucco,87);
            Band(p,.27f,r,.364f,r,TerraCotta,Finish.Stucco,122);
            Band(p,.364f,r,.381f,r*.86f,TerraCotta,Finish.Stucco,179);
            Band(p,.361f,r*.86f,.361f,0,WroughtIron,Finish.Stucco,82);
            if(cypress)
            {
                Crown(p,.354f,.253f,.846f,Leaves,Finish.Foliage,98);
                Crown(p,.756f,.193f,1.094f,Leaves,Finish.Foliage,116);
            }
            else
            {
                Crown(p,.333f,.275f,.32f,Leaves,Finish.Foliage,100);
                for(int i=0;i<5;i++)
                {
                    float a=i*2.4f+x+y;
                    var offset=new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(i==0?0:.173f);
                    Crown(p+offset,i==0?.59f:.50f,.123f,.171f,Azalea,Finish.Blossom,144);
                }
            }
        }

        void Banks(float north,float south)
        {
            const float top=-.457f,bottom=13.47f;
            Curb(new Vector2(-.14f,-.136f),new Vector2(13.14f,-.136f));
            Curb(new Vector2(-.14f,13.136f),new Vector2(13.14f,13.136f));
            for(int side=0;side<2;side++)
            {
                float sign=side==0?1:-1;
                float corner=side==0?0:13;
                float x=corner-sign*.233f;
                float line=corner-sign*.136f;
                Curb(new Vector2(line,0),new Vector2(line,north-.204f));
                Curb(new Vector2(line,south+.214f),new Vector2(line,13));
                Railing(new Vector2(x,.728f),new Vector2(x,north-.53f),4);
                Railing(new Vector2(x,south+.663f),new Vector2(x,12.46f),4);
                float first=corner+sign*.848f, last=corner+sign*5.228f;
                Railing(new Vector2(first,top),new Vector2(last,top),4);
                Railing(new Vector2(first,bottom),new Vector2(last,bottom),4);
                Urn(corner-sign*.45f,-.01f,true);
                Urn(corner-sign*.45f,13.38f,true);
                Urn(corner+sign*.285f,-.307f,false);
                Urn(corner+sign*.285f,13.622f,false);
                Urn(corner-sign*.68f,north-.566f,false);
                Urn(corner-sign*.68f,south+.755f,false);
                Urn(corner-sign*.643f,2.13f,true);
                Urn(corner-sign*.643f,11.13f,true);
                Urn(corner+sign*2.452f,-.852f,false);
                Urn(corner+sign*3.532f,13.96f,false);
                Urn(corner+sign*5.777f,-.537f,true);
                Urn(corner+sign*5.777f,13.938f,true);
            }
            Townhouses(north,south);
        }

        // A street of individual houses in local (facade, depth, height)
        // coordinates. A small wall rake exposes the shutters on the side streets.
        void House(Vector2 origin,Vector2 outward,float width,float depth,int seed)
        {
            var right=new Vector2(-outward.y,outward.x);
            float eave=.818f+.073f*(seed%5), peak=eave+.63f;
            float rake=outward.x==0?0:.553f;
            int tone=98+(seed*13)%41;
            var plaster=Art(552,285,36,22);
            Vector3 A(float u,float d,float h)
            {
                var p=origin+right*u+outward*d;
                return P(p.x,p.y,h);
            }
            void Facade(float u,float w,float low,float high,float inset,Rect tex,Finish finish,int tint)
            {
                float top=inset+rake*high/eave,bottom=inset+rake*low/eave;
                Quad(A(u,top,high),A(u+w,top,high),A(u+w,bottom,low),A(u,bottom,low),tex,finish,tint);
            }
            Facade(0,width,-.03f,eave,0,plaster,Finish.Stucco,tone+4);
            Facade(0,width,0,.148f,-.018f,Sandstone,Finish.Joint,119);
            Facade(0,width,eave-.137f,eave,-.024f,TerraCotta,Finish.Stucco,66);
            int bays=Mathf.Max(2,Mathf.RoundToInt(width/1.06f));
            for(int i=0;i<bays;i++)
            {
                float u=(i+.5f)*width/bays;
                bool door=(i+seed)%4==0;
                float sill=door?0:.291f;
                Facade(u-.36f,.72f,sill,eave-.154f,-.041f,Marble,Finish.Stone,143);
                Facade(u-.312f,.624f,sill+.05f,eave-.206f,-.052f,
                    door?Art(134,63,13,37):Art(869,1,52,26),Finish.House,125);
                Facade(u-.383f,.766f,sill,sill+.056f,-.07f,Marble,Finish.Stone,157);
                if(door)
                {
                    for(int plank=0;plank<4;plank++)
                        Facade(u-.302f+plank*.152f,.142f,.061f,eave-.226f,-.062f,
                            Art(132+plank*3,63,3,35),Finish.Stucco,110+plank*6);
                    Facade(u-.306f,.612f,eave-.338f,eave-.305f,-.072f,WroughtIron,Finish.Metal,87);
                    Facade(u-.221f,.061f,.289f,.36f,-.074f,Bronze,Finish.Metal,151);
                }
                else if(outward.x!=0 && seed<13 && (seed+i)%3==1)
                {
                    // A shallow flower box on a few of the inner window sills.
                    Facade(u-.349f,.698f,sill-.088f,sill+.027f,-.186f,TerraCotta,Finish.Stucco,110);
                    for(int j=-1;j<=1;j++)
                    {
                        var point=origin+right*(u+.213f*j)+outward*(rake*sill/eave-.18f);
                        Crown(point,sill+.01f,.139f,.202f,j==0?Azalea:Leaves,
                              j==0?Finish.Blossom:Finish.Foliage,136);
                    }
                }
            }
            float back=rake+depth;
            float ridge=rake+depth*.5f;
            for(int i=0;i<2;i++)
            {
                float x=i==0?0:width;
                var a=A(x,rake,eave);var b=A(x,back,eave);var c=A(x,ridge,peak);
                var f=A(x,0,-.03f);var g=A(x,back,-.03f);
                if(i==0)
                {
                    Quad(b,a,f,g,plaster,Finish.Stucco,tone);
                    Quad(a,b,c,c,plaster,Finish.Stucco,tone);
                }
                else
                {
                    Quad(a,b,g,f,plaster,Finish.Stucco,tone);
                    Quad(b,a,c,c,plaster,Finish.Stucco,tone);
                }
            }
            Quad(A(width,back,eave),A(0,back,eave),A(0,back,-.03f),A(width,back,-.03f),plaster,Finish.Stucco,tone);
            // Rows of barrel tiles run from the ridge down to the projecting eaves.
            float rows=Mathf.Round(depth/.45f),tiles=Mathf.Round(width/.204f);
            void Slope(float d0,float h0,float d1,float h1,Rect tex,int tint)
            {
                Quad(A(-.034f,d0,h0),A(-.034f,d1,h1),A(width+.034f,d1,h1),
                    A(width+.034f,d0,h0),tex,Finish.Roof,tint);
            }
            Slope(rake-.127f,eave,ridge,peak,Art(0,0,rows,tiles),tone);
            Slope(ridge,peak,back+.11f,eave,Art(rows,0,-rows,tiles),tone-15);
            Slope(ridge-.078f,peak+.028f,ridge+.078f,peak+.028f,Art(0,0,1,tiles),tone+11);
            if(seed%3==1)return;
            var stack=origin+right*(width*(seed%2==0?.31f:.72f))+outward*(ridge-.392f);
            float x0=stack.x-.15f,y0=stack.y-.15f;
            Block(x0,y0,.3f,.3f,peak+.179f,.03f,Marble,plaster,Finish.Stucco);
            Block(x0-.032f,y0-.032f,.364f,.364f,peak+.223f,.032f,TerraCotta,plaster,Finish.Stucco,111);
            Top(x0+.041f,y0+.041f,.215f,.215f,peak+.226f,WroughtIron,Finish.Joint,78);
        }

        void Townhouses(float north,float south)
        {
            for(int i=0;i<2;i++)
            {
                float sign=i==0?-1:1;
                float edge=i==0?0:13;
                for(int block=0;block<2;block++)
                {
                    float end=block==0?north-.44f:south+.52f;
                    for(int j=0;j<3;j++)
                    {
                        int seed=7*i+block*3+j;
                        float hi=block==0?end-2.196f*j:end+2.196f*j+2.08f;
                        float y=i==0?hi:hi-2.08f;
                        House(new Vector2(edge+sign*(.982f+.098f*(seed%3)),y),new Vector2(sign,0),2.08f,2.41f,seed);
                    }
                    // Offset the back street from the inner blocks. The quayside
                    // gap leaves space for a small planted courtyard.
                    float direction=block==0?-1:1;
                    for(int j=0;j<2;j++)
                    {
                        float width=j==0?2.68f:2.25f;
                        float hi=end+direction*(j==0?1.14f:3.978f)+(block==0?0:width);
                        float y=i==0?hi:hi-width;
                        House(new Vector2(edge+sign*4.565f,y),new Vector2(sign,0),width,2.62f,13+4*i+block*2+j);
                    }
                    for(int j=0;j<3;j++)
                    {
                        var center=new Vector2(edge+sign*(4.71f+j*.91f),end+direction*(j==1?.62f:.39f));
                        Crown(center,0,.669f,.97f,Leaves,Finish.Foliage,106);
                        Crown(center,.54f,.482f,1.12f,Leaves,Finish.Foliage,129);
                    }
                }
            }
            for(int i=0;i<6;i++)
            {
                float x=-.868f+2.47f*i;
                House(new Vector2(x,-1.04f-.071f*(i%3)),new Vector2(0,-1),2.36f,2.64f,4+i);
                House(new Vector2(x+2.36f,14.88f+.083f*(i%3)),new Vector2(0,1),2.36f,2.64f,20+i);
            }
        }
    }
}
#endif
