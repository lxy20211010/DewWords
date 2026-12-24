using System;
using System.Collections.Generic;
using StardewValley;

namespace DewWords;

internal interface IHudBlit : IBlit { float Opacity {set;} }

// Follow the game's visible pickup messages, including its own stacking and timeout.
// No inventory scans, synthetic HUD messages, input hooks or changes to item names.
internal sealed class Pickups
{
    private readonly record struct Label(string? Text,int X,int Width);
    private readonly Dictionary<(string Id,string Text),Label> cache=new();
    private static OfficialText? names;
    internal static OfficialText Names=>names??=new OfficialText("Strings/Objects");
    private readonly Dictionary<string,string> notices=new(StringComparer.Ordinal);
    internal void Prepare(MenuTranslation translation)
    {
        _=Names;
        if(notices.Count!=0)return;
        // Fixed text from showRedMessage. Load at activation, not during HUD draw.
        void Register(string file,params string[] fields){
            var messages=translation.Pair("Strings/"+file);
            foreach(string key in fields){
                if(!messages.English.TryGetValue(key,out var en)||string.IsNullOrEmpty(en)||
                    !messages.Chinese.TryGetValue(key,out var zh)||string.IsNullOrEmpty(zh)||zh.Length>18||
                    en.Contains('{')||zh.Contains('{'))continue;
                notices[en]=zh;
            }
        }
        Register("StringsFromCSFiles","Crop.cs.588","WateringCan.cs.14335","Slingshot.cs.14254",
            "HoeDirt.cs.13915","HoeDirt.cs.13924","HoeDirt.cs.13925","Farmer.cs.2011","Quest.cs.13636",
            "RenovationBlocked","PurchaseAnimalsMenu.cs.11308","PurchaseAnimalsMenu.cs.11321",
            "Furniture.cs.12629","Furniture.cs.12632","Furniture.cs.12633","Furniture_Outdoors_Message",
            "Object.cs.13021","Object.cs.13053","Object.cs.13060","Object.cs.13060_Fruit","Object.cs.13068",
            "HoeDirt.cs.13916","TreeFertilizer1","TreeFertilizer2","FishTank_Full","NoSprinklers",
            "OnlyPlaceOnFarm","OnlyPlaceTwo","MiniObelisk_NeedsPair","MiniObelisk_NeedsSpace","MustBePlacedInBarn");
        Register("Buildings","DismountBeforeEntering","CantEnter");
        Register("UI","AnimalQuery_Moving_BuildingFull","AnimalQuery_Moving_AlreadyHome","Bed_InUse",
            "Bed_CantMoveOthersBeds","Bed_NeedsUpgrade","Kitchen_InUse","MiniFridge_NoKitchen","Item_CantBeUsedHere",
            "JunimoNote_MustBeAtCC","JunimoNote_MustBeAtAJM","Workbench_Chest_Warning",
            "Mini_JukeBox_NotFarmPlay","Mini_JukeBox_OutdoorRainy");
        Register("1_6_Strings","Tent_Blocked","FestivalTentWarning","Anvil_wrongtrinket");
        Register("Objects","CaskNoCellar");
    }
    internal void ClearLabels()=>cache.Clear();
    internal void Clear(){ClearLabels();notices.Clear();names=null;}

    // Red warnings (including Inventory Full) have the same icon row but no item.
    private bool Candidate(HUDMessage m)=>!m.noIcon&&m.transparency>0&&!string.IsNullOrEmpty(m.message)&&
        (m.messageSubject==null?m.whatType is 2 or 3&&notices.ContainsKey(m.message):
         m.messageSubject is StardewValley.Object o&&!o.bigCraftable.Value&&!o.preserve.Value.HasValue);

    internal bool HasLabels()
    {
        var list=Game1.hudMessages;
        if(list==null)return false;
        for(int i=list.Count-1;i>=0;i--)if(Candidate(list[i]))return true;
        return false;
    }

    internal static string? NameKey(string id)
    {
        const string prefix=@"[LocalizedText Strings\Objects:";
        if(!Game1.objectData.TryGetValue(id,out var data)||data.DisplayName is not string token
            ||!OfficialText.HasPrefix(token,prefix)||!token.EndsWith(']'))return null;
        return token[prefix.Length..^1];
    }

    // Never label a custom name or a flavored product with its generic base name.
    internal string? Name(string id,string text)
    {
        if(names==null||NameKey(id) is not string key)return null;
        if(!names.English.TryGetValue(key,out var raw)||raw!=text)return null;
        if(!names.Chinese.TryGetValue(key,out var value)||string.IsNullOrEmpty(value)||value.Length>18)return null;
        bool han=false;
        foreach(char c in value){
            if(c is '[' or ']' or '{' or '}' or '$' or '%' or '\r' or '\n' or '^')return null;
            if(c is >= '\u3400' and <= '\u9fff')han=true;
        }
        return han?value:null;
    }

    internal void Draw(IHudBlit sink,Artwork art,int width,int height)
    {
        var bounds=Game1.graphics.GraphicsDevice.Viewport.Bounds;
        int left=Game1.isOutdoorMapSmallerThanViewport()?Math.Max(bounds.Left,-Game1.uiViewport.X):bounds.Left;
        DrawStack(sink,art,width,height,left,bounds.Bottom);
    }

    internal void DrawStack(IHudBlit sink,Artwork art,int width,int height,int left,int bottom)
    {
        // Stardew 1.6.15 renders newest first. Icon rows use 112px, text-only rows
        // use the actual dialogue font height. The original icon frame is 128px + name.
        var list=Game1.hudMessages;
        int y=bottom-64-(width<1400?48:0);
        for(int i=list.Count-1;i>=0;i--){
            var m=list[i];
            if(m.noIcon){y-=64+(int)Game1.dialogueFont.MeasureString(m.message??"").Y;continue;}
            y-=112;
            if(y<0)break;
            if(!Candidate(m))continue;
            var key=(Id:m.messageSubject?.ItemId??"",m.message);
            if(!cache.TryGetValue(key,out Label label)){
                var name=m.messageSubject==null?notices[m.message]:Name(key.Id,key.message);
                label=name==null?default:new(name,16+128+6+(int)Math.Ceiling(Game1.smallFont.MeasureString(m.message).X),art.Length(name,2)+44);
                if(cache.Count>=128)cache.Clear();
                cache[key]=label;
            }
            int x=left+label.X;
            if(label.Text==null||x+label.Width>width-6||y+84>height)continue;
            sink.Opacity=Math.Clamp(m.transparency,0,1);
            Artwork.Frame(sink,x,y+16,label.Width,64);
            art.Text(sink,label.Text,x+22,y+32,2);
        }
    }
}
