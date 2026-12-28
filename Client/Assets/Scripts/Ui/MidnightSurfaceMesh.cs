using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

/// <summary>Small rounded satin surfaces, using the regular masked UI mesh pipeline.</summary>
public static class MidnightSurfaceMesh
{
    public static void Draw(VertexHelper mesh,Rect bounds,Color surface,Color edge,Color tint,float radius,float scale,bool slanted=false)
    {
        if(bounds.width<8||bounds.height<8)return;
        float pixel=1f/Mathf.Max(.01f,scale);
        Rect body=Inset(bounds,Mathf.Max(2,pixel));
        Rect shadow=body;shadow.y-=Mathf.Min(2,body.height*.04f);
        Fill(mesh,shadow,radius,new Color(0,0,0,.22f),tint,false,slanted);
        Fill(mesh,body,radius,surface,tint,true,slanted);
        Stroke(mesh,body,radius,Mathf.Max(.85f,pixel*.8f),edge,tint,slanted);
        Color inner=new Color(.79f,.87f,1f,.075f);
        Stroke(mesh,Inset(body,Mathf.Max(2,pixel*1.5f)),Mathf.Max(0,radius-2),Mathf.Max(.65f,pixel*.55f),inner,tint,slanted);
    }
    /// <summary>Opt-in bevel/gloss for interactive controls only. Default satin Draw is unchanged.</summary>
    public static void DrawButton(VertexHelper mesh,Rect bounds,Color surface,Color edge,Color tint,float radius,float scale,bool primary,bool slanted)
    {
        Draw(mesh,bounds,surface,edge,tint,radius,scale,slanted);
        if(bounds.width<8||bounds.height<8)return;
        float pixel=1f/Mathf.Max(.01f,scale);
        Rect body=Inset(bounds,Mathf.Max(2,pixel));
        var outline=Outline(body,radius,slanted);
        float h=body.height;
        // Visible upper-third reflection fades before the label's quiet central area.
        float glossBottom=body.yMin+h*.69f;
        AddClipped(mesh,new[]{new Vector2(body.xMin,glossBottom),new Vector2(body.xMax,glossBottom),new Vector2(body.xMax,body.yMax),new Vector2(body.xMin,body.yMax)},outline,
            p=>new Color(.82f,.93f,1f,Mathf.Lerp(0,primary?.35f:.24f,Mathf.InverseLerp(glossBottom,body.yMax,p.y)))*tint);
        float strip=Mathf.Min(h*.085f,Mathf.Max(2.2f,pixel*1.3f));
        AddClipped(mesh,new[]{new Vector2(body.xMin,body.yMax-strip),new Vector2(body.xMax,body.yMax-strip),new Vector2(body.xMax,body.yMax),new Vector2(body.xMin,body.yMax)},outline,
            p=>new Color(.87f,.97f,1f,primary?.78f:.57f)*tint);
        float depth=Mathf.Min(h*.13f,Mathf.Max(4f,pixel*2.5f));
        AddClipped(mesh,new[]{new Vector2(body.xMin,body.yMin),new Vector2(body.xMax,body.yMin),new Vector2(body.xMax,body.yMin+depth),new Vector2(body.xMin,body.yMin+depth)},outline,
            p=>new Color(.005f,.018f,.045f,Mathf.Lerp(.50f,.18f,Mathf.InverseLerp(body.yMin,body.yMin+depth,p.y)))*tint);
        // Static diagonal facet confined above the text. Its alpha is independent of Draw's
        // base fill but receives the same group tint exactly once, including disabled controls.
        float x=body.xMin+body.width*.15f,w=body.width*.22f;
        AddClipped(mesh,new[]{new Vector2(x,body.yMax),new Vector2(x+w,body.yMax),new Vector2(x+w+h*.31f,glossBottom),new Vector2(x+h*.31f,glossBottom)},outline,
            p=>new Color(.92f,.98f,1f,(primary?.12f:.10f)*Mathf.InverseLerp(glossBottom,body.yMax,p.y))*tint);
    }
    /// <summary>Reference-blue soft finish. Header controls continue to use DrawButton above.</summary>
    public static void DrawReferenceButton(VertexHelper mesh,Rect bounds,Color tint,float radius,float scale,bool primary,bool slanted,Color? accent=null,bool symmetricHex=false,bool shopGacha=false)
    {
        if(bounds.width<8||bounds.height<8)return;
        float pixel=1f/Mathf.Max(.01f,scale);var body=Inset(bounds,Mathf.Max(1.5f,pixel*.7f));
        var outline=shopGacha?ShopGachaOutline(body):symmetricHex?MainHexOutline(body):slanted?ReferenceButtonOutline(body):Outline(body,radius,false);
        Color top=primary?new Color32(100,247,232,255):new Color32(79,104,142,255);
        Color bottom=primary?new Color32(17,186,183,255):new Color32(19,33,55,255);
        if(!primary&&accent.HasValue)
        {
            top=Color.Lerp(accent.Value,Color.white,.23f);bottom=Color.Lerp(accent.Value,Color.black,.12f);
            top.a=bottom.a=accent.Value.a;
        }
        int first=mesh.currentVertCount;Add(mesh,body.center,Color.Lerp(bottom,top,.5f)*tint);
        foreach(var p in outline)Add(mesh,p,Color.Lerp(bottom,top,Mathf.InverseLerp(body.yMin,body.yMax,p.y))*tint);
        for(int i=0;i<outline.Length;i++)mesh.AddTriangle(first,first+1+i,first+1+(i+1)%outline.Length);
        Color edge=primary?new Color(.76f,.98f,1f,.90f):new Color(.72f,.83f,.98f,.88f);
        if(!primary&&accent.HasValue){edge=Color.Lerp(accent.Value,Color.white,.55f);edge.a=.55f*accent.Value.a;}
        StrokePath(mesh,outline,body,Mathf.Max(1f,pixel),edge*tint);
        float bevel=Mathf.Min(body.height*.035f,Mathf.Max(1.2f,pixel));
        AddClipped(mesh,new[]{new Vector2(body.xMin,body.yMax-bevel),new Vector2(body.xMax,body.yMax-bevel),new Vector2(body.xMax,body.yMax),new Vector2(body.xMin,body.yMax)},outline,
            p=>new Color(.78f,.94f,1f,.48f)*tint);
        AddClipped(mesh,new[]{new Vector2(body.xMin,body.yMin),new Vector2(body.xMax,body.yMin),new Vector2(body.xMax,body.yMin+bevel),new Vector2(body.xMin,body.yMin+bevel)},outline,
            p=>new Color(.015f,.04f,.08f,.33f)*tint);
        // A small translucent corner reflection, not the old full-width metallic cap.
        float y=body.yMin+body.height*.82f;
        AddClipped(mesh,new[]{new Vector2(body.xMin,body.yMax),new Vector2(body.xMin+body.width*.40f,body.yMax),new Vector2(body.xMin+body.width*.24f,y),new Vector2(body.xMin,y)},outline,
            p=>new Color(.65f,.90f,1f,.10f*Mathf.InverseLerp(y,body.yMax,p.y))*tint);
    }
    public static Vector2[] ReferenceButtonOutline(Rect body)
    {
        float cut=Mathf.Min(body.height*.30f,body.width*.085f);
        return new[]{new Vector2(body.xMin+cut,body.yMax),new Vector2(body.xMax-cut*.18f,body.yMax),new Vector2(body.xMax,body.yMax-cut*.35f),new Vector2(body.xMax-cut,body.yMin),new Vector2(body.xMin+cut*.18f,body.yMin),new Vector2(body.xMin,body.yMin+cut*.35f)};
    }
    public static Vector2[] ShopGachaOutline(Rect r)
    {
        // Two long parallel slanted ends, each capped with two short chamfers.
        float slant=Mathf.Min(r.height*.20f,r.width*.06f),chamfer=Mathf.Min(r.height*.12f,r.width*.035f);
        return new[]{new Vector2(r.xMin+slant+chamfer,r.yMax),new Vector2(r.xMax-chamfer,r.yMax),
            new Vector2(r.xMax,r.yMax-chamfer),new Vector2(r.xMax-slant,r.yMin+chamfer),
            new Vector2(r.xMax-slant-chamfer,r.yMin),new Vector2(r.xMin+chamfer,r.yMin),
            new Vector2(r.xMin,r.yMin+chamfer),new Vector2(r.xMin+slant,r.yMax-chamfer)};
    }
    /// <summary>Decorative shop discount chip only; no Button owner or input target required.</summary>
    public static void DrawDiscountChip(VertexHelper mesh,Rect bounds,Color surface,Color tint,float scale)
    {
        if(bounds.width<8||bounds.height<8)return;
        float pixel=1f/Mathf.Max(.01f,scale);var body=Inset(bounds,Mathf.Max(1.5f,pixel*.7f));
        var outline=ShopGachaOutline(body);
        Color top=Color.Lerp(surface,Color.white,.19f),bottom=Color.Lerp(surface,Color.black,.21f);
        top.a=bottom.a=surface.a;
        int start=mesh.currentVertCount;Add(mesh,body.center,Color.Lerp(bottom,top,.5f)*tint);
        foreach(var point in outline)Add(mesh,point,Color.Lerp(bottom,top,Mathf.InverseLerp(body.yMin,body.yMax,point.y))*tint);
        for(int i=0;i<outline.Length;i++)mesh.AddTriangle(start,start+1+i,start+1+(i+1)%outline.Length);
        StrokePath(mesh,outline,body,Mathf.Max(1.5f,pixel),new Color(1,.88f,.98f,.93f*surface.a)*tint);
    }
    public static void DrawShop(VertexHelper mesh,Rect r,Color tint,float scale,LobbyNeonGraphic.ShopButtonShape shape,bool mint,Color? grade)
    {
        float pixel=1f/Mathf.Max(.01f,scale);
        bool gacha=shape==LobbyNeonGraphic.ShopButtonShape.Gacha;
        bool card=shape==LobbyNeonGraphic.ShopButtonShape.Supply;
        float cut=Mathf.Min(12,Mathf.Min(r.width,r.height)*.145f);
        Vector2[] Edge(Rect box)
        {
            if(gacha)return ShopGachaOutline(box);
            float x=box.xMin,y=box.yMin,u=box.xMax,v=box.yMax;
            return new[]{new Vector2(x+cut,v),new Vector2(u-cut,v),new Vector2(u,v-cut),new Vector2(u,y+cut),
                new Vector2(u-cut,y),new Vector2(x+cut,y),new Vector2(x,y+cut),new Vector2(x,v-cut)};
        }
        var path=Edge(r);
        Vector2 P(float x,float y)=>new Vector2(r.xMin+x*r.width,r.yMin+y*r.height);
        void Band(float a,float b,Color low,Color high)
        {
            AddClipped(mesh,new[]{P(0,a),P(0,b),P(1,b),P(1,a)},path,
                p=>Color.Lerp(low,high,Mathf.InverseLerp(a,b,(p.y-r.yMin)/r.height))*tint);
        }
        Color dark=mint?new Color32(21,184,185,255):card?new Color32(12,24,44,255):new Color32(19,32,51,255);
        Color middle=mint?new Color32(52,218,211,255):card?new Color32(24,39,64,255):new Color32(44,64,93,255);
        Color light=mint?new Color32(111,247,228,255):card?new Color32(41,59,86,255):new Color32(73,97,132,255);
        Color trim=mint?new Color32(174,255,253,255):new Color32(179,204,234,255);
        if(card&&grade.HasValue)trim=Color.Lerp(trim,grade.Value,.6f);
        var shadow=new Rect(r.x,r.y-2*pixel,r.width,r.height);
        var shade=Edge(shadow);
        AddClipped(mesh,shade,shade,p=>new Color(0,.015f,.045f,.6f)*tint);
        Band(0,.49f,dark,middle);Band(.49f,1,middle,light);
        if(!card)
        {
            Band(.71f,1,new Color(.7f,.82f,1,0),new Color(.73f,.92f,1,.13f));
            Band(.947f,1,new Color(1,1,1,0),new Color(1,1,1,.72f));
            Band(0,.095f,new Color(.04f,.14f,.23f,.39f),new Color(.09f,.16f,.26f,0));
            if(mint)
            {
                Band(.05f,.25f,new Color(.31f,1,.95f,.72f),new Color(.32f,1,.95f,0));
                Band(.045f,.081f,new Color(.9f,1,1,.6f),new Color(.35f,1,.98f,.06f));
            }
            AddClipped(mesh,new[]{P(0,.16f),P(.27f,1),P(0,1)},path,p=>new Color(.58f,.78f,1,.044f)*tint);
        }
        float line=Mathf.Max(1.5f,pixel*(gacha?1.3f:.94f));
        StrokePath(mesh,path,r,line,trim*tint);
    }
    public static Vector2[] MainHexOutline(Rect body)
    {
        float cut=Mathf.Min(body.height*.25f,body.width*.06f);
        return new[]{new Vector2(body.xMin+cut,body.yMax),new Vector2(body.xMax-cut,body.yMax),new Vector2(body.xMax,body.center.y),new Vector2(body.xMax-cut,body.yMin),new Vector2(body.xMin+cut,body.yMin),new Vector2(body.xMin,body.center.y)};
    }

    // Home uses bevelled facets, distinct from the shop and from the result dialog.
    // Coordinates follow the clockwise outline of the 462 x 100 battle control.
    public static Vector2[] HomeOutline(Rect r, LobbyNeonGraphic.HomeFinish finish)
    {
        if (finish == LobbyNeonGraphic.HomeFinish.Battle)
        {
            Vector2 P(float x,float y) => new Vector2(r.xMin+x*r.width,r.yMin+y*r.height);
            return new[] { P(.074f,1),P(.942f,1),P(1,.60f),P(.99f,.30f),
                           P(.94f,0),P(.052f,0),P(0,.31f),P(.009f,.59f) };
        }
        if (finish == LobbyNeonGraphic.HomeFinish.Record)
            return Outline(r,r.height*.21f,true);
        if (finish == LobbyNeonGraphic.HomeFinish.Wallet)
            return Outline(r,r.height*.13f,false);
        return ShopGachaOutline(r);
    }

    public static void DrawHome(VertexHelper mesh, Rect r, Color tint, float scale, LobbyNeonGraphic.HomeFinish finish)
    {
        float pixel=1f/Mathf.Max(.01f,scale);
        if (finish == LobbyNeonGraphic.HomeFinish.Header)
        {
            Color navy=new Color32(11,18,35,255);
            Color blue=new Color32(16,29,50,255);
            float y=r.yMin+27;
            int i=mesh.currentVertCount;
            Add(mesh,new Vector2(r.xMin,r.yMax),blue*tint);
            Add(mesh,new Vector2(r.xMin,y),navy*tint);
            Add(mesh,new Vector2(r.xMax,y),navy*tint);
            Add(mesh,new Vector2(r.xMax,r.yMax),blue*tint);
            mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
            // A cut-out central recess and two tapered steel shoulders below the HUD.
            float[] x={0,.043f,.08f,.26f,.292f,.50f,.71f,.74f,.89f,.94f,1};
            float[] depth={0,3,20,20,8,8,8,20,20,3,0};
            for(int j=0;j<x.Length;j++)
            {
                float px=r.xMin+r.width*x[j];
                float py=y-depth[j];
                Color trim=j==5?new Color32(189,222,255,255):new Color32(52,91,143,255);
                int v=mesh.currentVertCount;
                Add(mesh,new Vector2(px,y),trim*tint);
                Add(mesh,new Vector2(px,py-6),navy*tint);
                Add(mesh,new Vector2(px,py-7),trim*tint);
                if(j==0)continue;
                for(int k=v-3;k<v-1;k++)
                {
                    mesh.AddTriangle(k,k+1,k+3);mesh.AddTriangle(k+1,k+4,k+3);
                }
            }
            return;
        }
        if (finish == LobbyNeonGraphic.HomeFinish.Rail)
        {
            // Steel trim at the top of the lower control deck.
            var edge=new Color32(45,71,110,255);
            var center=new Color32(132,188,254,255);
            int first=mesh.currentVertCount;
            for (int i=0;i<=8;i++)
            {
                float x=r.xMin+r.width*i/8;
                Color c=i==4?center:edge;
                Add(mesh,new Vector2(x,r.yMin),new Color(.04f,.08f,.16f,.9f)*tint);
                Add(mesh,new Vector2(x,r.center.y),c*tint);
                Add(mesh,new Vector2(x,r.yMax),new Color(.12f,.20f,.35f,.7f)*tint);
                if(i==0)continue;
                for(int j=first+3*(i-1);j<=first+3*(i-1)+1;j++)
                {
                    mesh.AddTriangle(j,j+1,j+3);mesh.AddTriangle(j+1,j+4,j+3);
                }
            }
            var strip=new Rect(r.xMin,r.center.y-pixel*.42f,r.width,pixel*.84f);
            Fill(mesh,strip,0,new Color(.64f,.79f,1,.57f),tint,false,false);
            return;
        }
        bool battle=finish==LobbyNeonGraphic.HomeFinish.Battle;
        bool selected=finish==LobbyNeonGraphic.HomeFinish.Selected;
        bool record=finish==LobbyNeonGraphic.HomeFinish.Record;
        var path=HomeOutline(r,finish);
        Vector2 Point(float x,float y) => new Vector2(r.xMin+x*r.width,r.yMin+y*r.height);
        Color C(byte red,byte green,byte blue,byte alpha=255) => new Color32(red,green,blue,alpha);
        Color rim=battle||selected?C(156,255,255):C(178,204,233);
        Color top=battle?C(122,250,239):selected?C(37,133,142):record?C(11,25,45):C(77,100,132);
        Color mid=battle?C(54,216,208):selected?C(11,51,64):record?C(4,15,29):C(47,66,96);
        Color bottom=battle?C(37,204,194):selected?C(20,122,126):record?C(3,13,26):C(26,39,60);
        if (battle)
        {
            // Triangular ring falloff rather than a second translucent panel.
            int start=mesh.currentVertCount;
            foreach(var point in path)
            {
                Vector2 outward=Vector2.Scale(point-r.center,new Vector2(1/r.width,1/r.height)).normalized;
                Add(mesh,point,C(28,220,210,12)*tint);
                Add(mesh,point+outward*12,C(28,220,210,0)*tint);
            }
            for(int i=0;i<path.Length;i++)
            {
                int a=start+i*2,b=start+(i+1)%path.Length*2;
                mesh.AddTriangle(a,a+1,b);mesh.AddTriangle(a+1,b+1,b);
            }
        }
        var shadow=new Rect(r.x,r.y-pixel*2,r.width,r.height);
        var shadowPath=HomeOutline(shadow,finish);
        AddClipped(mesh,shadowPath,shadowPath,p=>new Color(0,0,.03f,.46f)*tint);
        void Band(float y0,float y1,Color a,Color b)
        {
            AddClipped(mesh,new[]{Point(0,y0),Point(0,y1),Point(1,y1),Point(1,y0)},path,
                p=>Color.Lerp(a,b,Mathf.InverseLerp(y0,y1,(p.y-r.yMin)/r.height))*tint);
        }
        Band(.50f,1,mid,top);
        Band(0,.50f,bottom,mid);
        if (battle)
        {
            Band(.04f,.30f,C(130,255,241,142),C(68,232,216,0));
            Band(0,.065f,C(2,136,152,200),C(2,136,152,16));
            Band(.9f,1,C(235,255,255,0),C(235,255,255,233));
            Band(.047f,.12f,C(187,255,249,133),C(147,255,249,0));
            Band(.061f,.083f,C(235,255,255,160),C(210,255,252,0));
            Band(.932f,.953f,C(222,255,255,37),C(243,255,255,205));
            // Broad diagonal end facets and a thin inner rim.
            AddClipped(mesh,new[]{Point(0,0),Point(.151f,1),Point(0,1)},path,
                p=>C(2,139,163,60)*tint);
            AddClipped(mesh,new[]{Point(.824f,0),Point(1,1),Point(1,0)},path,
                p=>C(5,131,159,74)*tint);
            AddClipped(mesh,new[]{Point(.824f,0),Point(1,.35f),Point(1,0)},path,
                p=>C(189,255,241,80)*tint);
            foreach(float start in new[]{0f,.824f})
            {
                float end=start==0?.151f:1;
                AddClipped(mesh,new[]{Point(start,0),Point(start+.003f,0),Point(end+.003f,1),Point(end,1)},path,
                    p=>C(203,255,250,37)*tint);
            }
            var inset=Inset(r,Mathf.Max(5,pixel*5));
            StrokePath(mesh,HomeOutline(inset,finish),inset,pixel*1.4f,C(196,255,253,178)*tint);
            foreach(float offset in new[]{.066f,.874f})
            {
                AddClipped(mesh,new[]{Point(offset,.948f),Point(offset+.071f,.948f),
                    Point(offset+.076f,1),Point(offset+.003f,1)},path,p=>C(242,255,255,210)*tint);
            }
        }
        else if (!record)
        {
            Band(.67f,1,C(190,222,255,0),selected?C(125,255,231,24):C(203,228,255,53));
            Band(0,.12f,C(2,13,36,100),C(2,13,36,0));
            if(!selected)AddClipped(mesh,new[]{Point(0,.03f),Point(.21f,1),Point(0,1)},path,
                p=>C(159,180,228,7)*tint);
            Band(.954f,1,C(211,230,255,20),C(220,239,255,149));
            Band(0,.06f,C(139,181,225,48),C(110,156,198,0));
            if(selected)Band(0,.28f,C(44,243,230,94),C(34,168,186,0));
        }
        StrokePath(mesh,path,r,Mathf.Max(1.7f,pixel*(battle?1.6f:1f)),rim*tint);
    }
    private static void StrokePath(VertexHelper mesh,Vector2[] outline,Rect body,float thickness,Color color)
    {
        int start=mesh.currentVertCount;Vector2 scale=new Vector2(1-2*thickness/body.width,1-2*thickness/body.height);
        foreach(var p in outline){Add(mesh,p,color);Add(mesh,body.center+Vector2.Scale(p-body.center,scale),color);}
        for(int i=0;i<outline.Length;i++){int j=(i+1)%outline.Length;mesh.AddTriangle(start+i*2,start+j*2,start+i*2+1);mesh.AddTriangle(start+i*2+1,start+j*2,start+j*2+1);}
    }
    private static void AddClipped(VertexHelper mesh,Vector2[] polygon,Vector2[] boundary,System.Func<Vector2,Color> color)
    {
        var points=new List<Vector2>(polygon);
        // Both public outlines are clockwise; interior is on the right of each edge.
        for(int edge=0;edge<boundary.Length&&points.Count>0;edge++)
        {
            Vector2 a=boundary[edge],b=boundary[(edge+1)%boundary.Length],direction=b-a;
            var result=new List<Vector2>();Vector2 previous=points[points.Count-1];float pd=Cross(direction,previous-a);
            foreach(var current in points)
            {
                float cd=Cross(direction,current-a);bool inside=cd<=.0001f,wasInside=pd<=.0001f;
                if(inside!=wasInside){float divisor=pd-cd;if(Mathf.Abs(divisor)>.000001f)result.Add(Vector2.LerpUnclamped(previous,current,pd/divisor));}
                if(inside)result.Add(current);previous=current;pd=cd;
            }
            points=result;
        }
        if(points.Count<3)return;
        // Clipping at a polygon vertex can repeat adjacent points. Skip zero-area triangles.
        int start=mesh.currentVertCount;foreach(var p in points)Add(mesh,p,color(p));
        for(int i=1;i<points.Count-1;i++)if(Mathf.Abs(Cross(points[i]-points[0],points[i+1]-points[0]))>.01f)mesh.AddTriangle(start,start+i,start+i+1);
    }
    private static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
    public static Vector2[] Outline(Rect r,float radius,bool slanted)
    {
        float c=Mathf.Clamp(radius,0,Mathf.Min(r.width,r.height)*.45f);
        if(slanted)return new[]{new Vector2(r.xMin+c,r.yMax),new Vector2(r.xMax-c,r.yMax),new Vector2(r.xMax,r.yMax-c),new Vector2(r.xMax-c*.25f,r.yMin+c),new Vector2(r.xMax-c,r.yMin),new Vector2(r.xMin+c,r.yMin),new Vector2(r.xMin,r.yMin+c),new Vector2(r.xMin+c*.25f,r.yMax-c)};
        const int steps=5;var points=new Vector2[4*(steps+1)];
        Vector2[] centers={new Vector2(r.xMax-c,r.yMax-c),new Vector2(r.xMax-c,r.yMin+c),new Vector2(r.xMin+c,r.yMin+c),new Vector2(r.xMin+c,r.yMax-c)};
        for(int corner=0;corner<4;corner++)for(int j=0;j<=steps;j++)
        {
            float angle=(90-corner*90-j*90f/steps)*Mathf.Deg2Rad;
            points[corner*(steps+1)+j]=centers[corner]+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*c;
        }
        return points;
    }
    private static Rect Inset(Rect r,float n)=>new Rect(r.x+n,r.y+n,Mathf.Max(1,r.width-2*n),Mathf.Max(1,r.height-2*n));
    private static Color SurfaceColor(Color baseColor,Vector2 point,Rect rect)
    {
        float x=Mathf.InverseLerp(rect.xMin,rect.xMax,point.x),y=Mathf.InverseLerp(rect.yMin,rect.yMax,point.y);
        float light=.025f+.065f*y+.018f*Mathf.Sin(x*3.1f+y*1.7f);
        Color result=Color.Lerp(baseColor,Color.white,light);
        result=Color.Lerp(result,Color.black,.10f*(1-y));result.a=baseColor.a;return result;
    }
    private static void Fill(VertexHelper mesh,Rect r,float radius,Color color,Color tint,bool shade,bool slanted)
    {
        var outline=Outline(r,radius,slanted);int first=mesh.currentVertCount;
        Add(mesh,r.center,(shade?SurfaceColor(color,r.center,r):color)*tint);
        foreach(var p in outline)Add(mesh,p,(shade?SurfaceColor(color,p,r):color)*tint);
        for(int i=0;i<outline.Length;i++)mesh.AddTriangle(first,first+1+i,first+1+(i+1)%outline.Length);
    }
    private static void Stroke(VertexHelper mesh,Rect r,float radius,float width,Color edge,Color tint,bool slanted)
    {
        var outer=Outline(r,radius,slanted);var inner=Outline(Inset(r,width),Mathf.Max(0,radius-width),slanted);int first=mesh.currentVertCount;
        for(int i=0;i<outer.Length;i++)
        {
            float y=Mathf.InverseLerp(r.yMin,r.yMax,outer[i].y);Color shade=edge;
            shade.a*=Mathf.Lerp(.70f,1f,y*y);Add(mesh,outer[i],shade*tint);Add(mesh,inner[i],shade*tint);
        }
        for(int i=0;i<outer.Length;i++){int next=(i+1)%outer.Length;mesh.AddTriangle(first+i*2,first+next*2,first+i*2+1);mesh.AddTriangle(first+i*2+1,first+next*2,first+next*2+1);}
    }
    private static void Add(VertexHelper mesh,Vector2 position,Color color){var vertex=UIVertex.simpleVert;vertex.position=position;vertex.color=color;mesh.AddVert(vertex);}
}
