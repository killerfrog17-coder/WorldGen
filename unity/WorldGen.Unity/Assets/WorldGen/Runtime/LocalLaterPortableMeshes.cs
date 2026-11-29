using System;
using System.Collections.Generic;
using UnityEngine;
using WorldGen.Core;

static partial class LocalScatterMeshes
{
    // Later craft objects have recognizable manufactured forms. Work in metres
    // before normalizing so shafts, grips, sheet metal and blade edges retain
    // their real thickness under the possession's nonuniform dimensions.
    static Mesh BuildLaterPortable(Possession item)
    {
        var kind=item.Kind;
        if(kind!=PossessionKind.MetalHelmet&&kind!=PossessionKind.WoodenShield&&(kind<PossessionKind.TinOre||kind>PossessionKind.WoodenTongs))return null;
        float width=(float)item.WidthM,height=(float)item.HeightM,depth=(float)item.DepthM;
        using var b=new Builder();var surfaces=new List<Vector2>();
        var wood=new Color(.48f,.32f,.17f,0);var leather=new Color(.51f,.32f,.19f,0);var iron=new Color(.47f,.49f,.51f,0);var bronze=new Color(.66f,.44f,.2f,0);var yarn=new Color(.75f,.69f,.54f,0);
        bool isBronze=kind==PossessionKind.BronzeAxe||kind==PossessionKind.BronzeAxeHead||kind==PossessionKind.BronzeSword||kind==PossessionKind.BronzeMetal;
        int metal=isBronze?10:17;var metalColor=isBronze?bronze:iron;
        Vector3 P(float x,float y,float z)=>new Vector3(x*width,y*height,z*depth);
        int Add(Vector3 p,Color color,int surface,Vector2 uv)
        {int i=b.Add(p,color,uv);surfaces.Add(new Vector2(surface,0));return i;}
        void Tri(Vector3 a,Vector3 c,Vector3 d,Color color,int surface)
        {int i=Add(a,color,surface,new Vector2(0,0)),j=Add(c,color,surface,new Vector2(1,0)),k=Add(d,color,surface,new Vector2(.5f,1));b.Triangle(i,j,k);}
        void Quad(Vector3 a,Vector3 c,Vector3 d,Vector3 e,Color color,int surface)
        {
            Vector2 UV(Vector3 p,float u,float v)=>surface==21?new Vector2(p.y/.8f,-p.x/.3f):new Vector2(u,v);
            int i=Add(a,color,surface,UV(a,0,0)),j=Add(c,color,surface,UV(c,1,0)),k=Add(d,color,surface,UV(d,1,1)),l=Add(e,color,surface,UV(e,0,1));b.Triangle(i,j,k);b.Triangle(i,k,l);
        }
        void Box(Vector3 center,Vector3 half,Color color,int surface)
        {
            var a=center+new Vector3(-half.x,-half.y,-half.z);var c=center+new Vector3(half.x,-half.y,-half.z);var d=center+new Vector3(half.x,half.y,-half.z);var e=center+new Vector3(-half.x,half.y,-half.z);
            var f=a+Vector3.forward*half.z*2;var g=c+Vector3.forward*half.z*2;var j=d+Vector3.forward*half.z*2;var k=e+Vector3.forward*half.z*2;
            Quad(a,e,d,c,color,surface);Quad(f,g,j,k,color,surface);Quad(a,c,g,f,color,surface);Quad(e,k,j,d,color,surface);Quad(a,f,k,e,color,surface);Quad(c,d,j,g,color,surface);
        }
        void Tube(Vector3 a,Vector3 c,float radius,Color color,int surface,int sides=10,float tip=-1)
        {
            if(tip<0)tip=radius;var axis=(c-a).normalized;var u=Vector3.Cross(axis,Mathf.Abs(axis.y)<.9f?Vector3.up:Vector3.right).normalized;var v=Vector3.Cross(axis,u);int first=b.V.Count;
            for(int ring=0;ring<2;ring++)for(int i=0;i<=sides;i++)
            {float angle=i*Mathf.PI*2/sides;Add((ring==0?a:c)+(u*Mathf.Cos(angle)+v*Mathf.Sin(angle))*(ring==0?radius:tip),color,surface,new Vector2(i/(float)sides,ring));}
            for(int i=0;i<sides;i++){int q=first+i;b.Triangle(q,q+1,q+sides+1);b.Triangle(q+1,q+sides+2,q+sides+1);}
            int start=Add(a,color,surface,new Vector2(.5f,.5f)),end=Add(c,color,surface,new Vector2(.5f,.5f));
            for(int i=0;i<sides;i++){b.Triangle(start,first+i+1,first+i);b.Triangle(end,first+sides+1+i,first+sides+2+i);}
        }
        void Crown(Vector3 center,Vector3 size,Color color,int surface,int seed,int sides=16,int rings=8,float rough=.03f)
        {int first=b.V.Count;b.Crown(center,size,sides,rings,color,seed,rough);for(int i=first;i<b.V.Count;i++)surfaces.Add(new Vector2(surface,0));}
        void Plate(Vector2[] outline,float halfThickness,Color color,int surface)
        {
            Vector2 center=Vector2.zero;foreach(var v in outline)center+=v;center/=outline.Length;
            for(int i=0;i<outline.Length;i++)
            {
                var a=outline[i];var c=outline[(i+1)%outline.Length];
                Tri(new Vector3(center.x,center.y,halfThickness),new Vector3(a.x,a.y,halfThickness),new Vector3(c.x,c.y,halfThickness),color,surface);
                Tri(new Vector3(center.x,center.y,-halfThickness),new Vector3(c.x,c.y,-halfThickness),new Vector3(a.x,a.y,-halfThickness),color,surface);
                Quad(new Vector3(a.x,a.y,-halfThickness),new Vector3(c.x,c.y,-halfThickness),new Vector3(c.x,c.y,halfThickness),new Vector3(a.x,a.y,halfThickness),color,surface);
            }
        }
        Vector2 XY(float x,float y)=>new Vector2(x*width,y*height);
        void Ingot(Color color,int surface)
        {
            var bottom=new[]{P(-.48f,.06f,-.45f),P(.48f,.06f,-.45f),P(.48f,.06f,.45f),P(-.48f,.06f,.45f)};var top=new[]{P(-.4f,.93f,-.34f),P(.4f,.93f,-.34f),P(.4f,.93f,.34f),P(-.4f,.93f,.34f)};
            Quad(bottom[3],bottom[2],bottom[1],bottom[0],color,surface);Quad(top[0],top[1],top[2],top[3],color,surface);for(int i=0;i<4;i++)Quad(bottom[i],bottom[(i+1)%4],top[(i+1)%4],top[i],color,surface);
        }
        if(kind==PossessionKind.MetalHelmet)
        {
            const int sides=40,rings=12;int first=b.V.Count;
            for(int row=0;row<=rings;row++)for(int i=0;i<=sides;i++)
            {
                float a=i*Mathf.PI*2/sides,lat=row*Mathf.PI*.5f/rings,r=Mathf.Cos(lat);
                Add(P(Mathf.Sin(a)*.49f*r,Mathf.Sin(lat)*.56f,Mathf.Cos(a)*.49f*r),iron,17,new Vector2(i/(float)sides,row/(float)rings));
            }
            for(int row=0;row<rings;row++)for(int i=0;i<sides;i++){int q=first+row*(sides+1)+i;b.Triangle(q,q+1,q+sides+1);b.Triangle(q+1,q+sides+2,q+sides+1);}
            for(int i=0;i<sides;i++)
            {
                float a=i*Mathf.PI*2/sides,c=(i+1)*Mathf.PI*2/sides;Tube(P(Mathf.Sin(a)*.49f,0,Mathf.Cos(a)*.49f),P(Mathf.Sin(c)*.49f,0,Mathf.Cos(c)*.49f),.003f,iron,17,6);
                if(i%4==0)Crown(P(Mathf.Sin(a)*.495f,.045f,Mathf.Cos(a)*.495f),Vector3.one*.003f,iron,17,i,8,4,0);
            }
            // A narrow nasal descends between the eyes; the whole face remains
            // open on either side, with no visor sheet crossing the eye line.
            Box(P(0,-.105f,.493f),new Vector3(.009f,height*.16f,.0025f),iron,17);
            Tube(P(0,.08f,.48f),P(0,.54f,.08f),.0035f,iron,17,8);
        }
        else if(kind==PossessionKind.WoodenShield)
        {
            const int planks=7,rows=16;float thick=Mathf.Max(.012f,depth*.16f);
            // Separately edged planks follow one shallow convex shield profile.
            for(int plank=0;plank<planks;plank++)for(int row=0;row<rows;row++)
            {
                Vector3 Vertex(int edge,int level,bool back)
                {
                    float y=level/(float)rows,outline=.48f*Mathf.Sqrt(Mathf.Max(0,1-Mathf.Pow((y-.55f)/.57f,2)));outline*=y<.18f?Mathf.Lerp(.4f,1,y/.18f):1;
                    float x=Mathf.Lerp(-outline,outline,(plank+edge)/(float)planks);x+=edge==0?.0009f:-.0009f;
                    float z=depth*(.03f+.16f*(1-Mathf.Pow(x/.5f,2)))- (back?thick:0);
                    return new Vector3(x*width,y*height,z);
                }
                var a=Vertex(0,row,false);var c=Vertex(1,row,false);var d=Vertex(1,row+1,false);var e=Vertex(0,row+1,false);var f=Vertex(0,row,true);var g=Vertex(1,row,true);var j=Vertex(1,row+1,true);var k=Vertex(0,row+1,true);
                var tint=wood*new Color(.92f+plank*.018f,.94f+plank*.012f,.96f,1);Quad(a,c,d,e,tint,21);Quad(f,k,j,g,tint,21);Quad(a,e,k,f,leather,14);Quad(c,g,j,d,leather,14);
                if(row==0)Quad(a,f,g,c,wood,21);if(row==rows-1)Quad(e,d,j,k,wood,21);
            }
            Crown(P(0,.5f,.24f),new Vector3(width*.13f,height*.095f,.025f),iron,17,0,24,10,0);
            for(int i=0;i<10;i++){float a=i*Mathf.PI*2/10;Crown(P(Mathf.Sin(a)*.145f,.5f+Mathf.Cos(a)*.105f,.24f),Vector3.one*.004f,iron,17,i,8,4,0);}
            // Rear grip is centered on y=.5 and follows the same longitudinal
            // grip axis as native held objects; the palm rests behind the boss.
            Box(P(0,.39f,-.23f),new Vector3(.035f,.012f,.008f),wood,1);Box(P(0,.61f,-.23f),new Vector3(.035f,.012f,.008f),wood,1);
            Tube(P(0,.39f,-.38f),P(0,.61f,-.38f),.014f,leather,14,12);
            foreach(float y in new[]{.3f,.72f})Box(P(0,y,-.03f),new Vector3(width*.38f,.018f,.006f),wood,1);
        }
        else if(kind==PossessionKind.BronzeSword||kind==PossessionKind.IronSword||kind==PossessionKind.SteelSword)
        {
            bool leaf=kind==PossessionKind.BronzeSword;float bladeWidth=Mathf.Min(.052f,width*.7f),guardWidth=width*.49f,bladeBase=height*.25f;
            Tube(P(0,.035f,0),P(0,.245f,0),Mathf.Min(.014f,depth*.48f),leather,14,12);
            Crown(P(0,.035f,0),new Vector3(width*.2f,height*.026f,depth*.49f),metalColor,metal,0,16,6,0);
            Tube(new Vector3(-guardWidth,bladeBase,0),new Vector3(guardWidth,bladeBase,0),.007f,metalColor,metal,10);
            float[] ys={.255f,.3f,.55f,.78f,.91f,1};float[] widths=leaf?new[]{.55f,.7f,1f,.86f,.57f,0}:new[]{1f,1f,.84f,.67f,.42f,0};
            for(int row=0;row<ys.Length-1;row++)for(int face=0;face<4;face++)
            {
                Vector3 Blade(int r,int edge){edge%=4;float x=edge%2==0?(edge==0?-1:1)*bladeWidth*.5f*widths[r]:0;float z=edge%2==1?(edge==1?1:-1)*Mathf.Min(.0035f,depth*.18f)*(1-.6f*(ys[r]-.25f)/.75f):0;return new Vector3(x,ys[r]*height,z);}
                Quad(Blade(row,face),Blade(row,face+1),Blade(row+1,face+1),Blade(row+1,face),metalColor,metal);
            }
            for(int i=0;i<7;i++){float y=.065f+i*.023f;Tube(P(-.12f,y,-.32f),P(.12f,y+.007f,-.32f),.001f,yarn,6,5);}
        }
        else if(kind==PossessionKind.BronzeAxeHead||kind==PossessionKind.IronAxeHead||kind==PossessionKind.BronzeAxe||kind==PossessionKind.IronAxe)
        {
            bool haft=kind==PossessionKind.BronzeAxe||kind==PossessionKind.IronAxe;float lo=haft?.71f:.07f,hi=haft?.99f:.94f;
            if(haft)Tube(P(-.22f,.015f,0),P(-.22f,.98f,0),.0165f,wood,1,12);
            var rim=new[]{XY(-.48f,lo+.05f),XY(.02f,lo+.08f),XY(.49f,lo),XY(.5f,hi),XY(.05f,hi-.015f),XY(-.48f,hi-.07f)};
            Vector3 ridge=new Vector3(-width*.18f,height*(lo+hi)*.5f,0);
            for(int side=0;side<2;side++)for(int i=0;i<rim.Length;i++)
            {
                float sign=side==0?1:-1;var a=rim[i];var c=rim[(i+1)%rim.Length];float za=a.x>width*.4f?.0007f:depth*.3f,zc=c.x>width*.4f?.0007f:depth*.3f;
                Tri(new Vector3(a.x,a.y,za*sign),new Vector3(c.x,c.y,zc*sign),ridge+Vector3.forward*depth*.47f*sign,metalColor,metal);
                if(side==0)Quad(new Vector3(a.x,a.y,-za),new Vector3(c.x,c.y,-zc),new Vector3(c.x,c.y,zc),new Vector3(a.x,a.y,za),metalColor,metal);
            }
            if(haft)for(int i=0;i<5;i++)Tube(P(-.35f,.72f+i*.018f,-.28f),P(-.08f,.73f+i*.018f,.28f),.002f,yarn,6,6);
        }
        else if(kind==PossessionKind.IronHammer)
        {Tube(P(0,.02f,0),P(0,.94f,0),.014f,wood,1,12);Box(P(0,.87f,0),new Vector3(width*.48f,height*.105f,depth*.43f),iron,17);}
        else if(kind==PossessionKind.IronTongs||kind==PossessionKind.WoodenTongs)
        {
            bool wooden=kind==PossessionKind.WoodenTongs;var color=wooden?wood:iron;int tag=wooden?1:17;float radius=wooden?.009f:.005f;
            foreach(float sign in new[]{-1f,1f})
            {Tube(P(sign*.38f,.02f,sign*.14f),P(-sign*.13f,.72f,sign*.14f),radius,color,tag);Tube(P(-sign*.13f,.72f,sign*.14f),P(-sign*.32f,.9f,sign*.14f),radius,color,tag);Tube(P(-sign*.32f,.9f,sign*.14f),P(-sign*.12f,.99f,sign*.14f),radius,color,tag);}
            Tube(P(0,.65f,-.48f),P(0,.65f,.48f),.01f,wooden?yarn:iron,wooden?6:17,10);
        }
        else if(kind==PossessionKind.IronSaw)
        {
            var rim=new List<Vector2>{XY(-.34f,.2f),XY(-.3f,.98f),XY(.28f,1)};
            for(int tooth=0;tooth<=24;tooth++)rim.Add(XY(tooth%2==0?.43f:.31f,Mathf.Lerp(.98f,.23f,tooth/24f)));
            Plate(rim.ToArray(),.0012f,iron,17);Tube(P(-.36f,.025f,0),P(-.36f,.23f,0),.014f,wood,1);Box(P(-.12f,.22f,0),new Vector3(width*.28f,.006f,.008f),iron,17);
        }
        else if(kind==PossessionKind.IronNails)
        {
            for(int i=0;i<5;i++){float x=(i-2)*width*.18f,z=(i%2-.5f)*depth*.55f;Tube(new Vector3(x,height*.04f,z),new Vector3(x,height*.9f,z),.002f,iron,17,4,.001f);Box(new Vector3(x,height*.91f,z),new Vector3(.005f,.0015f,.005f),iron,17);}
        }
        else if(kind==PossessionKind.WoodBoard)Box(P(0,.5f,0),P(.48f,.49f,.45f),wood,21);
        else if(kind==PossessionKind.Spindle)
        {Tube(P(0,.015f,0),P(0,1,0),.004f,wood,1,10,.0025f);Crown(P(0,.18f,0),P(.49f,.045f,.49f),wood,1,0,24,6,0);Crown(P(0,.5f,0),P(.29f,.24f,.29f),yarn,11,1,18,8,.01f);}
        else if(kind==PossessionKind.Loom)
        {
            foreach(float x in new[]{-.46f,.46f}){Box(P(x,.5f,0),P(.035f,.49f,.08f),wood,1);Box(P(x,.035f,0),P(.065f,.03f,.48f),wood,1);}
            foreach(float y in new[]{.14f,.94f})Box(P(0,y,0),P(.48f,.025f,.07f),wood,1);
            for(int i=0;i<28;i++){float x=Mathf.Lerp(-.4f,.4f,i/27f);Tube(P(x,.15f,.07f),P(x,.93f,.07f),.0009f,yarn,11,5);}
            Quad(P(-.4f,.16f,.075f),P(.4f,.16f,.075f),P(.4f,.5f,.075f),P(-.4f,.5f,.075f),yarn,11);Tube(P(-.47f,.49f,.11f),P(.47f,.49f,.11f),.009f,wood,1);
        }
        else if(kind==PossessionKind.PlantYarn||kind==PossessionKind.WoolYarn)
        {
            for(int strand=0;strand<12;strand++)for(int i=0;i<24;i++)
            {float a=i*Mathf.PI*2/24,c=(i+1)*Mathf.PI*2/24,x=(strand-5.5f)*width*.065f;Tube(new Vector3(x, height*(.5f+.42f*Mathf.Cos(a)),depth*.39f*Mathf.Sin(a)),new Vector3(x,height*(.5f+.42f*Mathf.Cos(c)),depth*.39f*Mathf.Sin(c)),.0018f,yarn,kind==PossessionKind.WoolYarn?12:11,5);}
            Tube(P(-.47f,.5f,.44f),P(.47f,.5f,.44f),.003f,leather,6,6);
        }
        else if(kind==PossessionKind.WoolFleece)
        {
            for(int i=0;i<11;i++){float a=i*2.399963f,r=Mathf.Sqrt(i/11f);Crown(P(Mathf.Cos(a)*r*.28f,.43f+Mathf.Sin(a*2)*.08f,Mathf.Sin(a)*r*.28f),P(.23f,.25f,.23f),new Color(.8f,.77f,.68f,0),13,i,14,8,.13f);}
        }
        else if(kind==PossessionKind.LinenCloth||kind==PossessionKind.WoolCloth)
        {
            int tag=kind==PossessionKind.LinenCloth?11:12;
            for(int layer=0;layer<4;layer++)
            {
                for(int i=0;i<12;i++){float x=i/12f-.5f,q=(i+1)/12f-.5f;float z=depth*(-.33f+layer*.2f);Vector3 A(float xx,float y)=>new Vector3(xx*width,(y+.008f*Mathf.Sin(xx*14+layer))*height,z);Quad(A(x,.07f),A(q,.07f),A(q,.93f),A(x,.93f),yarn,tag);}
                Tube(P(-.49f,.07f,-.33f+layer*.2f),P(.49f,.07f,-.33f+layer*.2f),.0012f,yarn,tag,6);
            }
        }
        else if(kind==PossessionKind.LeatherBellows)
        {
            const int sides=28;var rim=new Vector2[sides];for(int i=0;i<sides;i++){float a=i*Mathf.PI*2/sides;rim[i]=new Vector2(Mathf.Sin(a)*width*.47f*(.85f-.25f*Mathf.Cos(a)),height*(.45f+Mathf.Cos(a)*.35f));}
            for(int side=0;side<2;side++)for(int i=0;i<sides;i++){float z=(side==0?-1:1)*depth*.38f;var a=rim[i];var c=rim[(i+1)%sides];Tri(new Vector3(0,height*.45f,z),new Vector3(a.x,a.y,z),new Vector3(c.x,c.y,z),wood,1);}
            for(int ring=0;ring<6;ring++)for(int i=0;i<sides;i++)
            {var a=rim[i];var c=rim[(i+1)%sides];float z0=depth*Mathf.Lerp(-.38f,.38f,ring/6f),z1=depth*Mathf.Lerp(-.38f,.38f,(ring+1)/6f),r0=ring%2==0?1:.9f,r1=ring%2==0?.9f:1;Quad(new Vector3(a.x*r0,a.y,z0),new Vector3(c.x*r0,c.y,z0),new Vector3(c.x*r1,c.y,z1),new Vector3(a.x*r1,a.y,z1),leather,14);}
            Tube(P(0,.78f,0),P(0,1,0),.013f,iron,17,10,.005f);foreach(float z in new[]{-.38f,.38f})Box(P(0,.055f,z),P(.08f,.055f,.05f),wood,1);
        }
        else if(kind==PossessionKind.IronBar||kind==PossessionKind.SteelBar||kind==PossessionKind.BronzeMetal||kind==PossessionKind.TinMetal)
        {Ingot(kind==PossessionKind.TinMetal?new Color(.7f,.72f,.7f,0):metalColor,kind==PossessionKind.BronzeMetal?10:17);}
        else
        {
            bool tin=kind==PossessionKind.TinOre||kind==PossessionKind.CrushedTinOre,bloom=kind==PossessionKind.IronBloom;
            var ore=tin?new Color(.31f,.28f,.22f,0):kind==PossessionKind.RoastedIronOre?new Color(.47f,.22f,.12f,0):new Color(.43f,.2f,.12f,0);
            if(kind==PossessionKind.CrushedTinOre)for(int i=0;i<8;i++){float a=i*2.399963f;Crown(P(Mathf.Cos(a)*.3f,.23f+Mathf.Sin(a)*.12f,Mathf.Sin(a)*.3f),P(.14f,.18f,.14f),ore,8,i,10,6,.22f);}
            else{Crown(P(0,.49f,0),P(.46f,.47f,.45f),bloom?iron:ore,bloom?17:8,item.Variant,20,12,.18f);if(!bloom)for(int i=0;i<7;i++){float a=i*2.399963f;Crown(P(Mathf.Cos(a)*.34f,.5f+Mathf.Sin(a)*.3f,.3f),P(.065f,.06f,.065f),tin?new Color(.23f,.21f,.18f,0):new Color(.62f,.27f,.11f,0),8,i,8,4,.1f);}}
        }
        var mesh=b.Finish();var vertices=mesh.vertices;for(int i=0;i<vertices.Length;i++)vertices[i]=new Vector3(vertices[i].x/width,vertices[i].y/height,vertices[i].z/depth);mesh.vertices=vertices;mesh.SetUVs(1,surfaces);mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();mesh.name="Manufactured "+kind;return mesh;
    }
}
