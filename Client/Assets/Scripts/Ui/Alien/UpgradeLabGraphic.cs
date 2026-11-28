using UnityEngine;
using UnityEngine.UI;

/// <summary>Upgrade-only bevelled surfaces. No textures, purchases or input ownership.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class UpgradeLabGraphic : MaskableGraphic
{
    public enum Surface { Panel, Header, Chip, PrimaryButton, SecondaryButton, MaterialCard }
    public Surface Kind { get; private set; }
    public bool Pressed { get; private set; }
    public bool Disabled { get; private set; }

    public void Configure(Surface kind)
    {
        Kind = kind;
        SetVerticesDirty();
    }

    public void SetInteraction(bool pressed, bool disabled)
    {
        if (Pressed == pressed && Disabled == disabled) return;
        Pressed = pressed; Disabled = disabled; SetVerticesDirty();
    }

    public static Vector2[] Outline(Rect r, bool hex)
    {
        float cut = Mathf.Min(r.height * (hex ? .48f : .14f), r.width * (hex ? .065f : .035f));
        if (hex) return new[] {
            new Vector2(r.xMin+cut,r.yMax),new Vector2(r.xMax-cut,r.yMax),
            new Vector2(r.xMax,r.center.y),new Vector2(r.xMax-cut,r.yMin),
            new Vector2(r.xMin+cut,r.yMin),new Vector2(r.xMin,r.center.y) };
        return new[] {
            new Vector2(r.xMin+cut,r.yMax),new Vector2(r.xMax-cut,r.yMax),
            new Vector2(r.xMax,r.yMax-cut),new Vector2(r.xMax,r.yMin+cut),
            new Vector2(r.xMax-cut,r.yMin),new Vector2(r.xMin+cut,r.yMin),
            new Vector2(r.xMin,r.yMin+cut),new Vector2(r.xMin,r.yMax-cut) };
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = GetPixelAdjustedRect();
        if (r.width < 8 || r.height < 8) return;
        float scale = canvas == null ? 1 : canvas.scaleFactor;
        float px = 1 / Mathf.Max(.01f, scale);
        bool primary = Kind == Surface.PrimaryButton;
        bool button = primary || Kind == Surface.SecondaryButton;
        bool hex = primary;
        float bevel = Mathf.Min(r.height * (button ? .08f : .018f), button ? 13 : 7);
        r = Inset(r, Mathf.Max(px, 2));
        if (button)
        {
            Rect shadow = r; shadow.y -= Mathf.Min(7, r.height * .05f);
            Fill(mesh, shadow, hex, new Color(0, .015f, .035f, .60f), new Color(0, 0, .02f, .85f));
        }

        Color rimTop = primary ? new Color(.80f, 1, .98f) : new Color(.48f, .69f, .88f);
        Color rimBottom = primary ? new Color(.02f, .71f, .73f) : new Color(.10f, .22f, .37f);
        if (Disabled) { rimTop = new Color(.34f,.46f,.53f); rimBottom = new Color(.10f,.20f,.26f); }
        Fill(mesh, r, hex, rimTop, rimBottom);
        r = Inset(r, Mathf.Max(1.1f, px));
        Fill(mesh, r, hex, new Color(.02f,.10f,.18f), new Color(.015f,.035f,.07f));
        r = Inset(r, Mathf.Max(2, px));
        // A real bevel band, not a single gradient outline: top/side/bottom facets differ.
        var outer = Outline(r, hex);
        Rect faceRect = Inset(r, Mathf.Max(2, bevel));
        var inner = Outline(faceRect, hex);
        Ring(mesh, outer, inner, primary, Disabled, Pressed);

        Color top, bottom;
        if (primary)
        {
            top = Disabled ? new Color(.22f,.40f,.46f) : new Color(.32f,1f,.93f);
            bottom = Disabled ? new Color(.09f,.21f,.28f) : new Color(.015f,.79f,.82f);
        }
        else
        {
            float lift = button || Kind == Surface.Header || Kind == Surface.Chip ? .08f : 0;
            top = new Color(.085f+lift,.16f+lift,.25f+lift);
            bottom = new Color(.022f,.055f,.105f);
        }
        if (Pressed) { top *= .76f; bottom *= .82f; top.a = bottom.a = 1; }
        Fill(mesh, faceRect, hex, top, bottom);
        Stroke(mesh, faceRect, hex, Mathf.Max(primary?1.4f:.8f, px*.7f),
            primary ? new Color(.81f,1,.98f,Disabled?.12f:.88f) : new Color(.42f,.64f,.84f,.37f));

        // Specular cap, a broad quiet reflection, and clipped diagonal glass streaks.
        if (button || Kind == Surface.Header || Kind == Surface.MaterialCard)
        {
            float alpha = Disabled ? .045f : Pressed ? .08f : primary ? .32f : .09f;
            ClipQuad(mesh, faceRect, hex, new[] {
                new Vector2(faceRect.xMin,faceRect.yMax),new Vector2(faceRect.xMax,faceRect.yMax),
                new Vector2(faceRect.xMax,faceRect.yMin+faceRect.height*.54f),new Vector2(faceRect.xMin,faceRect.yMin+faceRect.height*.54f)},
                new Color(.83f,1,1,alpha), new Color(.83f,1,1,0),faceRect.yMin+faceRect.height*.54f);
            float left=faceRect.xMin+faceRect.width*.08f, w=faceRect.width*.11f, slant=faceRect.height*.75f;
            for(int i=0;i<(primary?2:1);i++)
            {
                float x=left+i*faceRect.width*.72f;
                ClipQuad(mesh,faceRect,hex,new[]{new Vector2(x,faceRect.yMax),new Vector2(x+w,faceRect.yMax),
                    new Vector2(x+w-slant,faceRect.yMin),new Vector2(x-slant,faceRect.yMin)},
                    new Color(.87f,1,1,alpha*.65f),new Color(.87f,1,1,alpha*.06f));
            }
            Rect cap=faceRect; cap.yMin=cap.yMax-Mathf.Max(px,1.5f);
            ClipQuad(mesh,faceRect,hex,new[]{new Vector2(cap.xMin,cap.yMin),new Vector2(cap.xMax,cap.yMin),new Vector2(cap.xMax,cap.yMax),new Vector2(cap.xMin,cap.yMax)},
                new Color(.88f,1,1,Disabled?.18f:.86f),new Color(.88f,1,1,Disabled?.08f:.52f));
        }
        // Fine material brushing stays subordinate to the content, never a web-flat fill.
        if (!primary)
        {
            for(int i=1;i<=7;i++)
            {
                float y=faceRect.yMin+faceRect.height*i/8f;
                Quad(mesh,new Rect(faceRect.xMin+faceRect.width*.06f,y,faceRect.width*.88f,Mathf.Max(.3f,px*.3f)),new Color(.55f,.75f,1,.015f));
            }
        }
    }

    private void Ring(VertexHelper mesh,Vector2[] outer,Vector2[] inner,bool cyan,bool disabled,bool pressed)
    {
        for(int i=0;i<outer.Length;i++)
        {
            int j=(i+1)%outer.Length;
            Color c;
            if(cyan) c=i==0?new Color(.85f,1,.98f):i==3?new Color(.02f,.48f,.53f):new Color(.16f,.86f,.88f);
            else c=i==0?new Color(.38f,.60f,.79f):i>=3&&i<=5?new Color(.055f,.12f,.22f):new Color(.16f,.30f,.44f);
            if(disabled)c=Color.Lerp(c,new Color(.14f,.23f,.29f),.72f);
            if(pressed)c=Color.Lerp(c,Color.black,.32f);
            Polygon(mesh,new[]{outer[i],outer[j],inner[j],inner[i]},c,c,new Rect());
        }
    }
    private void Fill(VertexHelper mesh,Rect r,bool hex,Color top,Color bottom)=>Polygon(mesh,Outline(r,hex),top,bottom,r);
    private void Stroke(VertexHelper mesh,Rect r,bool hex,float width,Color c)
    {
        var a=Outline(r,hex);var b=Outline(Inset(r,width),hex);
        for(int i=0;i<a.Length;i++){int j=(i+1)%a.Length;Polygon(mesh,new[]{a[i],a[j],b[j],b[i]},c,c,r);}
    }
    private void Quad(VertexHelper mesh,Rect r,Color c)=>Polygon(mesh,new[]{new Vector2(r.xMin,r.yMin),new Vector2(r.xMax,r.yMin),new Vector2(r.xMax,r.yMax),new Vector2(r.xMin,r.yMax)},c,c,r);
    private void Polygon(VertexHelper mesh,Vector2[] points,Color top,Color bottom,Rect r)
    {
        if(points.Length<3)return;
        int first=mesh.currentVertCount;
        foreach(var p in points)
        {
            var vertex=UIVertex.simpleVert;vertex.position=p;
            vertex.color=Color.Lerp(bottom,top,r.height>0?Mathf.InverseLerp(r.yMin,r.yMax,p.y):1)*color;
            mesh.AddVert(vertex);
        }
        for(int i=1;i<points.Length-1;i++)mesh.AddTriangle(first,first+i,first+i+1);
    }
    private void ClipQuad(VertexHelper mesh,Rect r,bool hex,Vector2[] polygon,Color top,Color bottom,float fadeBottom=float.NaN)
    {
        var points=new System.Collections.Generic.List<Vector2>(polygon);var boundary=Outline(r,hex);
        for(int edge=0;edge<boundary.Length&&points.Count>0;edge++)
        {
            Vector2 a=boundary[edge],d=boundary[(edge+1)%boundary.Length]-a;
            var result=new System.Collections.Generic.List<Vector2>();var previous=points[points.Count-1];float pd=Cross(d,previous-a);
            foreach(var p in points)
            {
                float cd=Cross(d,p-a);bool inside=cd<=.0001f,wasInside=pd<=.0001f;
                if(inside!=wasInside&&Mathf.Abs(pd-cd)>.000001f)result.Add(Vector2.LerpUnclamped(previous,p,pd/(pd-cd)));
                if(inside)result.Add(p);previous=p;pd=cd;
            }
            points=result;
        }
        Rect gradient=r;if(!float.IsNaN(fadeBottom))gradient.yMin=fadeBottom;
        Polygon(mesh,points.ToArray(),top,bottom,gradient);
    }
    private static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
    private static Rect Inset(Rect r,float amount)=>new Rect(r.x+amount,r.y+amount,Mathf.Max(1,r.width-amount*2),Mathf.Max(1,r.height-amount*2));
}
