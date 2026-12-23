using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Content;
using StardewValley;
using StardewValley.GameData.SpecialOrders;
using GameLexicon=StardewValley.BellsAndWhistles.Lexicon;

namespace DewWords;

internal sealed partial class MenuTranslation
{
    // Build once from the local order definitions, without creating a quest or rolling random choices.
    private string? OrderItemText(string key)
    {
        if(!key.Contains(' '))return null;
        const string file="Data/SpecialOrders";
        if(tables.TryGetValue(file,out var cache))return cache.GetValueOrDefault(key);
        using var loader=new ContentManager(Game1.content.ServiceProvider,Game1.content.RootDirectory);
        var data=loader.Load<Dictionary<string,SpecialOrderData>>(file);
        var strings=Pair("Strings/SpecialOrderStrings");
        var variants=new Dictionary<string,string?>(StringComparer.Ordinal);
        foreach(var (id,en) in strings.English){
            int split=id.IndexOf('_');
            if(split<1||id.Contains("_RE_",StringComparison.Ordinal)||!en.Contains(":Text",StringComparison.Ordinal)||
                !data.TryGetValue(id[..split],out var order)||order.RandomizedElements==null||
                !strings.Chinese.TryGetValue(id,out var zh))continue;
            foreach(var element in order.RandomizedElements){
                string token="{"+element.Name+":Text";
                if(!en.Contains(token,StringComparison.Ordinal)||!zh.Contains(token,StringComparison.Ordinal))continue;
                foreach(var choice in element.Values){
                    const string pick="PICK_ITEM ";
                    if(!choice.Value.StartsWith(pick,StringComparison.Ordinal))continue;
                    foreach(string item in choice.Value[pick.Length..].Split(',',StringSplitOptions.TrimEntries))
                        if(Index("Objects").GetValueOrDefault(item) is string name)
                            AddOrderItem(variants,strings,id[..split],token,en,zh,item,name);
                }
            }
        }
        tables[file]=variants;
        return variants.GetValueOrDefault(key);
    }

    private static void AddOrderItem(Dictionary<string,string?> variants,OfficialText strings,string order,
        string token,string en,string zh,string item,string name)
    {
        string plural=GameLexicon.makePlural(item,false);
        string English(string text)=>text.Replace(token+"}",item).Replace(token+"Plural}",plural)
            .Replace(token+"PluralCapitalized}",Utility.capitalizeFirstLetter(plural));
        string Chinese(string text)=>text.Replace(token+"}",name).Replace(token+"Plural}",name)
            .Replace(token+"PluralCapitalized}",name);
        if(!en.Contains("{Text}",StringComparison.Ordinal)){
            Add(variants,English(en),Chinese(zh));
            return;
        }
        // The selected greeting and the objective must reference the same crop.
        for(int i=0;;i++){
            string field=order+"_RE_Text_"+i;
            if(!strings.English.TryGetValue(field,out var first))break;
            if(strings.Chinese.TryGetValue(field,out var other))
                Add(variants,English(en.Replace("{Text}",first)),Chinese(zh.Replace("{Text}",other)));
        }
    }
}
