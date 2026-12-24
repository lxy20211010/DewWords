using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using GameLexicon=StardewValley.BellsAndWhistles.Lexicon;
using StardewValley.Menus;

namespace DewWords;

internal sealed partial class MenuTranslation
{
    private static readonly string[] ProductFields={
        "AgedRoe_Flavored_Name","Roe_Flavored_Name","Honey_Flavored_Name","Jelly_Flavored_Name",
        "Juice_Flavored_Name","Pickles_Flavored_Name","Wine_Flavored_Name","SpecificBait_Flavored_Name",
        "SmokedFish_Flavored_Name","DriedFruit_Flavored_Name","DriedFruit_Description",
        "SmokedFish_Description","SpecificBait_Description"
    };
    private static readonly string[] WeaponKinds={"Tool.cs.14304","Tool.cs.14305","Tool.cs.14306"};
    private static readonly Regex ItemNumber=new(@"[0-9]+(?:\.[0-9]+)?");
    private Dictionary<string,string?>? ingredientNames;
    private void ClearItemText()=>ingredientNames=null;

    // Only resolve a rejected homograph when the same tooltip supplied its title.
    // The table scan is reserved for actual collisions, never ordinary item text.
    internal string? ItemDescription(string title,string body)
    {
        if(string.IsNullOrWhiteSpace(title)||string.IsNullOrWhiteSpace(body))return null;
        title=Key(title);body=Key(body);
        string? result=null;
        foreach(string file in Items){
            var table=Index(file);
            if(!table.TryGetValue(body,out var value)||value!=null||table.GetValueOrDefault(title)==null)continue;
            bool legacy=file is "Data/hats" or "Data/Boots";
            var pair=Pair(legacy?file:"Strings/"+file);
            foreach(var (id,en) in pair.English){
                string? translation;
                if(legacy){
                    int slot=file=="Data/hats"?5:6;
                    var parts=en.Split('/');
                    if(parts.Length<=slot||Key(parts[slot])!=title||Key(parts[1])!=body)continue;
                    var cn=pair.Chinese.GetValueOrDefault(id)?.Split('/');
                    translation=cn is {Length:>1}?cn[1]:null;
                }else{
                    if(en!=title||!id.EndsWith("_Name",StringComparison.Ordinal))continue;
                    string key=id[..^5]+"_Description";
                    if(!pair.English.TryGetValue(key,out var description)||Key(description)!=body)continue;
                    translation=pair.Chinese.GetValueOrDefault(key);
                }
                if(result!=null||string.IsNullOrWhiteSpace(translation)||translation==body||
                    translation.IndexOfAny(Control)>=0||translation.Contains('%'))return null;
                result=translation.Trim();
            }
        }
        return result;
    }

    // Build a name index only after seeing a product template. Never generate a
    // cross-product of machines and ingredients, or re-run a machine's logic.
    private Dictionary<string,string?> Ingredients(OfficialText objects)
    {
        if(ingredientNames!=null)return ingredientNames;
        var names=new Dictionary<string,string?>(StringComparer.Ordinal);
        foreach(var (id,name) in objects.English){
            if(!id.EndsWith("_Name",StringComparison.Ordinal)||id.Contains("_Flavored_",StringComparison.Ordinal)||
                !objects.Chinese.TryGetValue(id,out var translated))continue;
            Add(names,name,translated);
        }
        return ingredientNames=names;
    }

    private string? Product(string key)
    {
        var pair=Pair("Strings/Objects");
        foreach(string id in ProductFields){
            if(!pair.English.TryGetValue(id,out string? en)||!Unwrap(key,en,out var raw)||
                !pair.Chinese.TryGetValue(id,out string? zh))continue;
            var names=Ingredients(pair);
            string? name=names.GetValueOrDefault(raw);
            // The game pluralizes the entire dried item label, but the original
            // ingredient is singular. Accept only a round trip through the game.
            if(id=="DriedFruit_Flavored_Name"&&raw.EndsWith('s')){
                string? Singular(string s)=>names.GetValueOrDefault(s) is string value&&
                    GameLexicon.makePlural(string.Format(en,s),false)==key?value:null;
                name=Singular(raw[..^1])??(raw.EndsWith("es",StringComparison.Ordinal)?Singular(raw[..^2]):null)??
                    (raw.EndsWith("ies",StringComparison.Ordinal)?Singular(raw[..^3]+"y"):null)??name;
            }
            // Some flavored names use a singular noun while its item name is plural.
            if(name==null&&raw.Length<64)name=names.GetValueOrDefault(GameLexicon.makePlural(raw,false));
            if(name!=null)return string.Format(zh,name);
        }
        return null;
    }

    private string? ItemLabel(string key)
    {
        var resources=Pair("Strings/StringsFromCSFiles");
        const string recipe="Object.cs.12657";
        string suffix="";
        if(resources.English.TryGetValue(recipe,out var ending)&&ending.Length>0&&
            key.EndsWith(ending,StringComparison.Ordinal)&&resources.Chinese.TryGetValue(recipe,out var translated)){
            key=key[..^ending.Length];
            suffix=translated;
        }
        foreach(string table in Items)
            if(Index(table).GetValueOrDefault(key) is string name)return name+suffix;
        return suffix.Length==0?Product(key):null;
    }

    private static bool WholeNumber(string s)=>s.Length>0&&(s.Length==1||s[0]!='0')&&
        int.TryParse(s,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out _);

    private string? ItemValues(string key,OfficialText resources)
    {
        var numbers=ItemNumber.Matches(key);
        if(numbers.Count is <1 or >3)return null;
        string first=numbers[0].Value;
        string? Format(OfficialText pair,string id,string? second=null,string? translated=null){
            if(!pair.English.TryGetValue(id,out var en)||!pair.Chinese.TryGetValue(id,out var zh))return null;
            string? last=numbers.Count==3?numbers[2].Value:null;
            return string.Format(en,first,second,last)==key?string.Format(zh,first,translated??second,last):null;
        }
        if(numbers.Count==1&&WholeNumber(first)){
            var ui=Pair("Strings/UI");
            var result=Format(ui,"Crafting_NumberCrafted")??Format(ui,"Collections_Description_RecipesCooked")??
                Format(Pair("Strings/Tools"),"TrashCan_Description");
            if(result!=null)return result;
            foreach(string id in WeaponKinds)
                if(resources.English.TryGetValue(id,out var type)&&resources.Chinese.TryGetValue(id,out var kind)&&
                    Format(resources,"Tool.cs.14303",type,kind) is string label)return label;
        }
        var trinkets=Pair("Strings/1_6_Strings");
        if(numbers.Count==3)return Format(trinkets,"MagicQuiver_Description",numbers[1].Value);
        if(numbers.Count==2)return Format(trinkets,"IceRod_Description",numbers[1].Value);
        if(!WholeNumber(first))return null;
        for(int i=0;i<4;i++){
            string id="ParrotEgg_Chance_"+i;
            if(trinkets.English.TryGetValue(id,out var en)&&trinkets.Chinese.TryGetValue(id,out var zh)&&
                Format(trinkets,"ParrotEgg_Description",en,zh) is string text)return text;
        }
        return Format(trinkets,"FairyBox_Description2")??Format(trinkets,"IridiumSpur_Description");
    }

    private string? StackLabel(string key)
    {
        int count=key.LastIndexOf(" x",StringComparison.Ordinal);
        if(count<=0)return null;
        string n=key[(count+2)..];
        return n!="0"&&WholeNumber(n)&&ItemLabel(key[..count]) is string title?title+key[count..]:null;
    }

    // Called only after the ordinary exact lookups failed.
    private string? ItemText(string source,IClickableMenu? menu,bool item)
    {
        if(!item&&menu is not (ShopMenu or GameMenu or CraftingPage or CarpenterMenu))return null;
        string key=Key(source);
        if(StackLabel(key) is string stack)return stack;
        var resources=Pair("Strings/StringsFromCSFiles");
        if(menu is ShopMenu&&item){
            const string trade="ItemHover_Requirements",donate="Object.cs.13078";
            var labels=Pair("Strings/UI");
            if(Translation.Fill(Key(labels.English[trade]),labels.Chinese[trade],key,trade,
                (_,i,value)=>i==0?(value!="0"&&WholeNumber(value)?value:null):ItemLabel(value)) is string cost)return cost;
            int split=source.IndexOf("\n\n",StringComparison.Ordinal);
            if(split>0&&Key(source[(split+2)..])==Key(resources.English[donate])&&
                StackLabel(Key(source[..split])) is string mineral)return mineral+"\n\n"+resources.Chinese[donate];
        }
        if(resources.English.TryGetValue("Object.cs.12657",out var suffix)&&key.EndsWith(suffix,StringComparison.Ordinal))
            return ItemLabel(key);
        if(!item)return menu is ShopMenu?Product(key):null;
        if(ItemNumber.IsMatch(key)&&ItemValues(key,resources) is string stat)return stat;
        const string boots="CustomizedBootItemName";
        if(resources.English.TryGetValue(boots,out var format)&&Unwrap(key,format,out var baseName)&&
            Index("Data/Boots").GetValueOrDefault(baseName) is string name&&resources.Chinese.TryGetValue(boots,out var custom))
            return string.Format(custom,name);
        var ui=Pair("Strings/UI");
        const string dye="Clothes_Dyeable";
        if(ui.English.TryGetValue(dye,out var label)&&key.EndsWith(" "+label,StringComparison.Ordinal)&&
            ui.Chinese.TryGetValue(dye,out var tag)){
            string body=key[..^(label.Length+1)];
            var translated=Index("Shirts").GetValueOrDefault(body)??Index("Pants").GetValueOrDefault(body);
            if(translated!=null)return translated+"\n"+tag;
        }
        // Combined rings keep the two descriptions separated by a blank line.
        int gap=source.IndexOf("\n\n",StringComparison.Ordinal);
        if(gap>0&&Index("Objects").GetValueOrDefault(Key(source[..gap])) is string a&&
            Index("Objects").GetValueOrDefault(Key(source[(gap+2)..])) is string b)return a+"\n\n"+b;
        return Product(key);
    }
}
