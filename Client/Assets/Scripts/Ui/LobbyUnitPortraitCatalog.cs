using System;
using UnityEngine;

/// <summary>Lobby-only artwork references; never used as gameplay or balance data.</summary>
[CreateAssetMenu(menuName = "MyDefense/Lobby/Unit Portrait Catalog")]
public sealed class LobbyUnitPortraitCatalog : ScriptableObject
{
    public const string ResourcePath = "Lobby/UnitPortraitCatalog";

    [Serializable]
    public sealed class Entry
    {
        public long alienId;
        public string grade;
        public Sprite sprite;
    }

    public Entry[] entries = new Entry[0];

    // Lobby art always wins. For missing art read only the matching front sheet,
    // never the entire battle animation or another grade's similarly named unit.
    private static readonly Sprite[] fronts=new Sprite[MyDefense.Battle.Presentation.BattleRosterArt.Count + 1];
    private static readonly string[] sheets={"Legend","Unique","Epic","Normal"};
    public static Sprite ForDisplay(long id,string grade,LobbyUnitPortraitCatalog catalog)
    {
        Sprite mapped=catalog!=null?catalog.Find(id,grade):null;
        if(mapped!=null||id<1||id>=fronts.Length)return mapped;
        int index=(int)id-1;
        string sheet=id>=29?"Mythic":sheets[index/7];
        if(NormalizeGrade(grade)!=sheet.ToUpperInvariant())return null;
        if(fronts[id]!=null)return fronts[id];
        Sprite portrait;
        if(id>=29)portrait=MyDefense.Battle.Presentation.BattleRosterArt.CreateAugmentPortrait(id);
        else
        {
            var atlas=Resources.Load<Texture2D>("Battle/Roster/"+sheet);
            if(atlas==null||atlas.width!=atlas.height){Debug.LogWarning("Missing lobby front sheet: "+sheet);return null;}
            int Pixel(int edge)=>Mathf.RoundToInt(edge*(float)atlas.width/3);
            int col=index%7%3,row=2-index%7/3;
            var rect=Rect.MinMaxRect(Pixel(col),Pixel(row),Pixel(col+1),Pixel(row+1));
            portrait=Sprite.Create(atlas,rect,new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
        }
        if(portrait!=null){portrait.hideFlags=HideFlags.HideAndDontSave;portrait.name="LobbyFront_"+id;}
        return fronts[id]=portrait;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPortraits()
    {
        ReleasePortraits();
        Application.quitting-=ReleasePortraits;
        Application.quitting+=ReleasePortraits;
    }
    private static void ReleasePortraits()
    {
        foreach(var item in fronts)
            if(item!=null){if(Application.isPlaying)Destroy(item);else DestroyImmediate(item);}
        Array.Clear(fronts,0,fronts.Length);
    }
#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
    private static void RegisterCleanup()
    {
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload-=ReleasePortraits;
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload+=ReleasePortraits;
    }
#endif

    public Sprite Find(long alienId, string grade)
    {
        if (entries == null) return null;
        string expected = NormalizeGrade(grade);
        foreach (var entry in entries)
            if (entry != null && entry.alienId == alienId &&
                NormalizeGrade(entry.grade) == expected && entry.sprite != null)
                return entry.sprite;
        return null;
    }

    private static string NormalizeGrade(string grade)
    {
        string value = (grade ?? string.Empty).Trim().ToUpperInvariant();
        return value == "LEGENDARY" ? "LEGEND" : value;
    }
}
