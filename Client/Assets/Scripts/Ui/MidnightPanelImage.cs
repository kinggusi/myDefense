using UnityEngine;
using UnityEngine.UI;

// Feather only outer edges of decorative cutouts. Keep UV and shared UI material intact.
public sealed class MidnightPanelImage : RawImage
{
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        if(name=="Avatar"||name=="Badge")
        {
            var box=GetPixelAdjustedRect();
            mesh.Clear();
            mesh.AddVert(box.center,color,uvRect.center);
            const int sides=40;
            for(int i=0;i<sides;i++)
            {
                float a=-Mathf.PI*2*i/sides;
                var p=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                mesh.AddVert(box.center+p*(.48f*Mathf.Min(box.width,box.height)),color,
                    uvRect.center+Vector2.Scale(uvRect.size,p)*.46f);
            }
            for(int i=0;i<sides;i++)mesh.AddTriangle(0,1+i,1+(i+1)%sides);
            return;
        }
        float fx,fy;
        switch (name)
        {
            case "CrystalArtwork": fx=.078f;fy=.035f;break;
            case "Floor": case "Podium": fx=.09f;fy=.12f;break;
            case "Glyph": case "ContentIcon": fx=fy=.115f;break;
            case "Landscape": case "Prop": fx=.14f;fy=.1f;break;
            case "Link": case "Facility": fx=.065f;fy=.09f;break;
            case "Guide": case "Steps": case "Mythics": fx=.09f;fy=.08f;break;
            case "Emblem": case "Crest": case "Station": case "People": case "Horn":
            case "Group": case "HeaderShield": case "QuestArt": case "Chest":
            case "RightLeaf": case "LeftLeaf": fx=fy=.075f;break;
            case "EntryScene": case "EntryRoof": fx=.01f;fy=.1f;break;
            case "CoopArt": case "ResultIllustration": case "LinkArt": fx=.06f;fy=.08f;break;
            default: base.OnPopulateMesh(mesh);return;
        }
        var r=GetPixelAdjustedRect();
        mesh.Clear();
        for(int j=0;j<4;j++)
        for(int i=0;i<4;i++)
        {
            float x=i==0?0:i==1?fx:i==2?1-fx:1;
            float y=j==0?0:j==1?fy:j==2?1-fy:1;
            var c=color;
            if((i==0&&name!="Prop")||j==0||(i==3&&name!="Landscape")||j==3)c.a=0;
            mesh.AddVert(new Vector3(r.x+r.width*x,r.y+r.height*y),c,
                new Vector2(uvRect.x+uvRect.width*x,uvRect.y+uvRect.height*y));
            if(i==0||j==0)continue;
            int n=j*4+i;
            mesh.AddTriangle(n-5,n-1,n);
            mesh.AddTriangle(n-5,n,n-4);
        }
    }
}
