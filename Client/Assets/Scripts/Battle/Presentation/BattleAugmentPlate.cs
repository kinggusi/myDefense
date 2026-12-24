using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MyDefense.Battle.Presentation
{
    /// <summary>Card-wide input with a console action face confined to the lower edge.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BattleAugmentPlate : RawImage, IPointerDownHandler, IPointerUpHandler
    {
        public bool IsReroll;
        private int? _press;
        public bool AcceptRelease { get; private set; } = true;

        // A second finger can still be down on a card while a reroll changes the reveal.
        public void CancelPress() => _press = null;
        public void OnPointerDown(PointerEventData data)
        {
            if (GetComponent<Button>().IsInteractable()) _press = data.pointerId;
        }
        public void OnPointerUp(PointerEventData data)
        {
            // InputSystemUIInputModule calculates isClick before delivering pointer-up.
            // The click handler must also check this release, not only eligibleForClick.
            AcceptRelease = _press == data.pointerId;
            if (AcceptRelease) CancelPress();
        }

        internal const float ChoiceTextOffset = 9f;
        private bool _available;
        internal void SetAvailable(bool active)
        {
            if (active == _available) return;
            _available = active;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (rect.width < 8 || rect.height < 8) return;
            if (IsReroll)
            {
                // The secondary command uses a dark glass face, independent of Kidnap's UVs.
                new AugmentFrameMesh(vh, rect, rect.height / 50f).Reroll(_available);
                return;
            }

            // Only the luminous center of Kidnap is mapped. The two long diagonal cuts
            // face opposite ways, so the key follows the bay without copying the console wings.
            float h = rect.height * .148f;
            float w = rect.width * .875f;
            float x = rect.center.x - w*.5f, y = rect.yMin + rect.height*.026f;
            float s = Mathf.Min(h/42f,w/90f);
            void Row(float height, float left, float right, float v, Color tint)
            {
                int i = vh.currentVertCount;
                vh.AddVert(new Vector2(x + left*s,y + height*h), tint*color, new Vector2(.36f,v));
                vh.AddVert(new Vector2(x + w - right*s,y + height*h), tint*color, new Vector2(.64f,v));
                if (i == 0) return;
                vh.AddTriangle(i-2,i-1,i);
                vh.AddTriangle(i,i-1,i+1);
            }
            Row(0,   3,11,.30f, new Color32(28,106,149,255));
            Row(.06f,1, 9,.31f, new Color32(47,166,197,255));
            Row(.10f,0, 8,.35f, Color.white);
            Row(.29f,0, 0,.42f, Color.white);
            Row(.79f,0, 0,.60f, Color.white);
            Row(.94f,7, 0,.67f, Color.white);
            Row(.98f,9, 2,.69f, Color.white);
            Row(1,  10, 3,.70f, Color.white);

            // The paired chevrons are part of the key, not a second pointer target.
            // On the dark idle texture pick up the blue rim instead of the navy center.
            var uv = new Vector2(.5f,_available ? .5f : .325f);
            for (int j=0; j<2; ++j)
            {
                int start = vh.currentVertCount;
                float anchor = rect.center.x+(14f+6*j)*s;
                Color32 ink = _available ? new Color32(14,51,78,(byte)(j==0 ? 130 : 245))
                    : new Color32(255,255,255,(byte)(j==0 ? 100 : 185));
                void Pair(float dx, float dy)
                {
                    float px = anchor + dx*s, py = y+h*.53f + dy*s;
                    vh.AddVert(new Vector2(px,py),ink,uv);
                    vh.AddVert(new Vector2(px+3.5f*s,py),ink,uv);
                }
                Pair(0,-6);
                Pair(4.5f,0);
                Pair(0,6);
                for (int i=start; i<=start+2; i+=2)
                {
                    vh.AddTriangle(i,i+1,i+2);
                    vh.AddTriangle(i+2,i+1,i+3);
                }
            }
        }
    }

    // The command bridge uses three fixed-width compartments. Rebuild its cut corners,
    // shoulder rails and luminous tips at the aspect ratio of each part of the reveal.
    internal readonly struct AugmentFrameMesh
    {
        private readonly VertexHelper _mesh;
        private readonly Rect _box;
        private readonly float _s;
        private static readonly Color32 Light = new(121, 246, 255, 255);
        private static readonly Color32 Cyan = new(71, 215, 240, 255);
        private static readonly Color32 Rail = new(51, 117, 151, 255);
        private static readonly Color32 Night = new(4, 17, 36, 255);

        internal AugmentFrameMesh(VertexHelper mesh, Rect box, float scale)
        {
            _mesh = mesh;
            _box = box;
            _s = Mathf.Max(.01f, scale);
        }

        private void Band(float x0, float x1, float y0, float x2, float x3, float y1, Color bottom, Color top)
        {
            int i = _mesh.currentVertCount;
            _mesh.AddVert(new Vector2(x0,y0), bottom, Vector2.zero);
            _mesh.AddVert(new Vector2(x1,y0), bottom, Vector2.zero);
            _mesh.AddVert(new Vector2(x3,y1), top, Vector2.zero);
            _mesh.AddVert(new Vector2(x2,y1), top, Vector2.zero);
            _mesh.AddTriangle(i,i+1,i+2);
            _mesh.AddTriangle(i,i+2,i+3);
        }

        private void Plate(Rect r, float cut, Color bottom, Color top)
        {
            float l=r.xMin, b=r.yMin, t=r.yMax, x=r.xMax;
            cut = Mathf.Min(cut, Mathf.Min(r.width,r.height)*.5f);
            Color low = Color.Lerp(bottom,top,cut/r.height);
            Color high = Color.Lerp(top,bottom,cut/r.height);
            Band(l+cut,x-cut,b,l,x,b+cut,bottom,low);
            Band(l,x,b+cut,l,x,t-cut,low,high);
            Band(l,x,t-cut,l+cut,x-cut,t,high,top);
        }

        private void Line(float x, float y, float dx, float dy, float weight, Color tint)
        {
            Vector2 a=new(x,y), b=new(x+dx,y+dy);
            Vector2 n=new Vector2(-dy,dx).normalized * (.5f*Mathf.Max(1,weight*_s));
            int start=_mesh.currentVertCount;
            _mesh.AddVert(a-n,tint,Vector2.zero);
            _mesh.AddVert(b-n,tint,Vector2.zero);
            _mesh.AddVert(b+n,tint,Vector2.zero);
            _mesh.AddVert(a+n,tint,Vector2.zero);
            _mesh.AddTriangle(start,start+1,start+2);
            _mesh.AddTriangle(start,start+2,start+3);
        }

        private void Glow(float x, float y, float rx, float ry, Color tint)
        {
            const int sides=36;
            int start=_mesh.currentVertCount;
            _mesh.AddVert(new Vector2(x,y),tint,Vector2.zero);
            tint.a=0;
            for (int i=0; i<sides; ++i)
            {
                float angle = i * 2 * Mathf.PI / sides;
                _mesh.AddVert(new Vector2(x + rx*Mathf.Cos(angle), y + ry*Mathf.Sin(angle)),tint,Vector2.zero);
                _mesh.AddTriangle(start,start+1+i,start+1+(i+1)%sides);
            }
        }

        // Keep the projection ring under the portrait when a wider screen fills the bay.
        internal static float PortraitBottom(float w, float h) =>
            Mathf.Clamp(.86f - w/Mathf.Max(h,1), .426f, .46f);

        private static Rect Inset(Rect r,float d) =>
            Rect.MinMaxRect(r.xMin+d,r.yMin+d,r.xMax-d,r.yMax-d);

        internal void Window()
        {
            float s=_s, center=_box.center.x, top=_box.yMax, bottom=_box.yMin;
            float bevel=Mathf.Max(1,1.4f*s);
            Rect panel=_box;
            panel.yMax-=14*s;
            Band(panel.xMin+9*s,panel.xMax-9*s,top-16*s,
                 panel.xMin+22*s,panel.xMax-22*s,top-3*s,Night,Night);
            Plate(panel,18*s,Rail,Cyan);
            Plate(Inset(panel,bevel),17*s,Night,new Color32(14,39,68,255));
            Plate(Inset(panel,4*s),15*s,new Color32(20,55,86,255),new Color32(33,80,111,255));
            Plate(Inset(panel,5*s),14*s,Night,new Color32(8,28,51,255));

            Rect cap = new(center-94*s,top-48*s,188*s,47*s);
            Plate(cap,12*s,Rail,Light);
            Plate(Inset(cap,bevel),11*s,new Color32(12,40,67,255),Night);
            Glow(center,cap.center.y,88*s,22*s,new Color32(39,121,160,100));
            Band(center-26*s,center+26*s,top-5*s,center-31*s,center+31*s,top-s,Light,Light);
            for (int sign=-1;sign<=1;sign+=2)
            {
                float d=s*sign, edge=center+sign*_box.width*.5f;
                float length=_box.width*.5f-144*s;
                Band(center+122*d,center+122*d+length*sign,top-10*s,
                     center+118*d,center+118*d+length*sign,top-6*s,Cyan,Cyan);
                for (int i=0; i<3; i++)
                    Line(center+(101+5*i)*d,top-10*s,-2*d,4*s,2,Light);
                Line(center+79*d,top-18*s,-4*d,-7*s,2,Cyan);
                Line(center+75*d,top-25*s,4*d,-7*s,2,Cyan);
                Line(edge-2*d,_box.center.y-24*s,0,48*s,3,Cyan);
                Line(edge-2*d,bottom+19*s,-17*d,-17*s,2,Light);
                Line(edge-2*d,top-33*s,-17*d,17*s,2,Light);
                float gap=_box.width*.5f-108*s;
                Line(center+78*d,bottom+17*s,gap*sign,0,1,Rail);
                Line(center+77*d,bottom+17*s,6*d,0,2,Cyan);
            }
        }

        // The face, title and cost use the same divider even on a wide safe area.
        internal const float RerollSplit = .445f;

        internal void Reroll(bool active)
        {
            float s=_s, y=_box.center.y;
            float split=_box.xMin+_box.width*RerollSplit;
            Color32 rim=active ? Cyan : Rail;
            Color32 ink=active ? Light : new Color32(116,147,172,255);
            Plate(_box,10*s,active ? Rail : Night,rim);
            Plate(Inset(_box,1.4f*s),9*s,Night,new Color32(18,47,76,255));

            // A sloped division separates the single action from its price and count.
            float bottom=_box.yMin+3*s, top=_box.yMax-3*s, left=_box.xMin+3*s;
            Color32 low=active ? new Color32(11,49,77,255) : new Color32(10,27,48,255);
            Color32 high=active ? new Color32(21,80,108,255) : new Color32(24,48,69,255);
            Band(left+8*s,split-7*s,bottom,left,split-4.5f*s,bottom+8*s,low,low);
            Band(left,split-4.5f*s,bottom+8*s,left,split+4.5f*s,top-8*s,low,high);
            Band(left,split+4.5f*s,top-8*s,left+8*s,split+7*s,top,high,high);
            Line(split-7*s,bottom,14*s,top-bottom,1.4f,rim);
            Line(_box.xMin+s,bottom+8*s,0,28*s,2,rim);
            Line(_box.xMax-s,bottom+8*s,0,28*s,2,rim);

            // Two open, opposing arrows. No arrow font or separate hit area.
            float x=(_box.xMin+split)*.5f-42*s;
            if (active) Glow(x,y,21*s,21*s,new Color32(52,219,247,69));
            for (int sign=-1;sign<=1;sign+=2)
            {
                float d=s*sign;
                Vector2 previous=new(x-9*d,y);
                for (int i=1;i<=14;i++)
                {
                    float a=i*2.43f/14;
                    Vector2 next=new(x-9*d*Mathf.Cos(a),y+9*d*Mathf.Sin(a));
                    Line(previous.x,previous.y,next.x-previous.x,next.y-previous.y,2.5f,ink);
                    previous=next;
                }
                Band(x+2*d,x+10*d,y+2*d,x+10*d,x+10*d,y+10*d,ink,ink);
            }
        }

        internal void Bay()
        {
            float s=_s, w=_box.width, h=_box.height, x=_box.center.x, t=_box.yMax, b=_box.yMin;
            Plate(_box,12*s,Rail,new Color32(74,174,207,255));
            Plate(Inset(_box,Mathf.Max(1,1.2f*s)),11*s,Night,new Color32(14,39,68,255));
            Glow(x,b+h*.65f,.49f*w,h*.30f,new Color32(35,121,183,142));

            // The number sits in the same recessed slot on all three independent bays.
            float tag=Mathf.Min(23*s,w*.23f);
            Band(x-tag+7*s,x+tag-7*s,t-h*.136f,x-tag,x+tag,t,Rail,Cyan);
            Band(x-tag+8*s,x+tag-8*s,t-h*.136f+s,x-tag+s,x+tag-s,t-s,
                new Color32(12,50,79,255),Night);
            for (int sign=-1;sign<=1;sign+=2)
            {
                float d=s*sign, edge=x+sign*w*.5f;
                Line(edge-d,t-12*s,-11*d,11*s,2,Light);
                Line(edge-d,b+h*.57f,0,20*s,2,Cyan);
                Line(edge-9*d,b+h*.397f,sign*(19*s-w*.5f),0,1,Rail);
            }
            // A thin projection ring below the silhouette keeps dark feet visible.
            float y=b+h*(PortraitBottom(w,h)+.009f);
            Glow(x,y,.47f*w,.046f*h,new Color32(49,224,255,193));
            const int segments=36;
            Vector2 previous=new(x+w*.37f,y);
            for(int i=1; i<=segments; i++)
            {
                float a=i*2*Mathf.PI/segments;
                Vector2 p=new(x+w*.37f*Mathf.Cos(a),y+h*.020f*Mathf.Sin(a));
                Line(previous.x,previous.y,p.x-previous.x,p.y-previous.y,1,
                    i<=segments/2 ? Rail : Cyan);
                previous=p;
            }
        }
    }
}
