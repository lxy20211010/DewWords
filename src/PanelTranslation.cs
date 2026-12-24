using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Content;
using StardewValley;
using StardewValley.Menus;

namespace DewWords;

internal sealed partial class MenuTranslation
{
    // Identical English labels can have different official translations in different menus.
    private string? PanelLabel(string key,IClickableMenu? menu)
    {
        (string file,string id)=menu switch{
            BuildingPaintMenu or CarpenterMenu=>("Strings/UI","Carpenter_ChangeAppearance"),
            PondQueryMenu=>("Strings/UI","PondQuery_ChangeNetting"),
            ChooseFromIconsMenu=>("Strings/1_6_Strings","ChooseOne"),
            _=>("","")
        };
        if(file.Length==0)return null;
        var labels=Pair(file);
        return labels.English.GetValueOrDefault(id)==key?labels.Chinese.GetValueOrDefault(id):null;
    }

    private static readonly string[] CollectionCounts={"Collections_Description_FishCaught","Collections_Description_MineralsFound",
        "Collections_Description_ArtifactsFound","Collections_Description_RecipesCooked","Collections_Description_NumberShipped"};

    private string? CounterText(string text,string id)
    {
        var ui=Pair("Strings/UI");
        return Unwrap(text,ui.English[id],out var n)&&WholeNumber(n)?string.Format(ui.Chinese[id],n):null;
    }

    // The game draws name, wrapped description and one or two counters as a single tooltip.
    private string? CollectionText(string source)
    {
        string? Stat(string line){
            foreach(string id in CollectionCounts)
                if(CounterText(line,id) is string count)return count;
            const string size="Collections_Description_BiggestCatch",unit="FishingRod.cs.14083";
            var ui=Pair("Strings/UI");
            if(!Unwrap(line,ui.English[size],out var length))return null;
            var code=Pair("Strings/StringsFromCSFiles");
            return Unwrap(length,code.English[unit],out var n)&&WholeNumber(n)&&int.TryParse(n,out int inches)&&inches>0
                ?string.Format(ui.Chinese[size],string.Format(code.Chinese[unit],Math.Round(inches*2.54))):null;
        }
        string[] parts=source.Trim().Replace("\r","").Split("\n\n",3);
        if(parts.Length==2)return null;
        string[] counters=parts[^1].Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
        if(counters.Length is <1 or >2)return null;
        for(int i=0;i<counters.Length;i++){
            if(Stat(counters[i]) is not string result)return null;
            counters[i]=result;
        }
        parts[^1]=string.Join('\n',counters);
        for(int i=0;i<parts.Length-1;i++){
            if(Index("Objects").GetValueOrDefault(Key(parts[i])) is not string result)return null;
            parts[i]=result;
        }
        return string.Join("\n\n",parts);
    }

    private readonly List<(string Pattern,string Target,bool Gift)> letterFormats=new();

    private void AddLetter(Dictionary<string,string?> table,string en,string zh)
    {
        // Winter Star letters and medical invoices reveal their final values only at display time.
        const string guest="%secretsanta";
        bool gift=en.Contains(guest,StringComparison.Ordinal);
        if(gift||en.Contains("{0}g",StringComparison.Ordinal)){
            if(gift){en=en.Replace(guest,"{0}");zh=zh.Replace(guest,"{0}");}
            string literal=zh.Replace("{0}","");
            if(literal!=zh&&literal.IndexOfAny(Control)<0&&!literal.Contains('%'))
                letterFormats.Add((Key(en),zh.Trim(),gift));
            return;
        }
        // In the Skull Cavern letter a standalone dollar sign is the game's coin glyph.
        Add(table,en,en.Contains(" $ ",StringComparison.Ordinal)?zh.Replace(" $ ","金币"):zh);
    }

    private string? LetterBody(string key)
    {
        if(Index("Data/mail").GetValueOrDefault(key) is string mail)return mail;
        foreach(var (pattern,target,gift) in letterFormats){
            if(!Unwrap(key,pattern,out var value))continue;
            if(gift&&value!="???"){
                if(Index("NPCNames").GetValueOrDefault(value) is not string who)continue;
                value=who;
            }else if(!gift&&!WholeNumber(value))continue;
            return target.Replace("{0}",value);
        }
        return Index("Data/SecretNotes").GetValueOrDefault(key)??Index("Notes").GetValueOrDefault(key)
            ??Index("1_6_Strings").GetValueOrDefault(key);
    }

    private string? LetterText(string key,IClickableMenu? menu)
    {
        // The English and Chinese pages need not break at the same character.
        // Only match a whole document if this exact field is the current page.
        if(menu is LetterViewerMenu letter){
            if(letter.mailMessage is {Count:>1} pages&&(uint)letter.page<(uint)pages.Count&&
                Key(pages[letter.page].Replace('^','\n'))==key&&
                LetterBody(Key(string.Concat(pages).Replace('^','\n'))) is string full)
                return "全文\n"+full;
            if(LetterBody(key) is string text)return text;
            var ui=Pair("Strings/UI");
            const string learned="LetterViewer_LearnedRecipe",name="LetterViewer_LearnedRecipeName",money="LetterViewer_MoneyIncluded";
            if(Unwrap(key,ui.English[learned],out var kind)){
                string id=kind==ui.English["LearnedRecipe_cooking"]?"LearnedRecipe_cooking":"LearnedRecipe_crafting";
                if(ui.English[id]==kind)return string.Format(ui.Chinese[learned],ui.Chinese[id]);
            }
            if(Unwrap(key,ui.English[name],out var recipe)&&ItemLabel(recipe) is string label)
                return string.Format(ui.Chinese[name],label);
            if(Unwrap(key,ui.English[money],out var gold)&&WholeNumber(gold))
                return string.Format(ui.Chinese[money],gold);
            return null;
        }
        int at=key.LastIndexOf(" #",StringComparison.Ordinal);
        if(at>0&&WholeNumber(key[(at+2)..])){
            var loc=Pair("Strings/Locations");
            string id=key[..at]==loc.English["Secret_Note_Name"]?"Secret_Note_Name":"Journal_Name";
            if(key[..at]==loc.English[id])return loc.Chinese[id]+key[at..];
        }
        return Index("Data/mail").GetValueOrDefault(key);
    }

    private string? PondText(string key)
    {
        var ui=Pair("Strings/UI");
        const string population="PondQuery_Population";
        int slash=key.LastIndexOf('/');
        if(slash>0&&WholeNumber(key[(slash+1)..])){
            string limit=key[(slash+1)..];
            string pattern=ui.English[population].Replace("{1}",limit);
            if(Unwrap(key,pattern,out var count)&&WholeNumber(count))
                return string.Format(ui.Chinese[population],count,limit);
        }
        string name=key.EndsWith(" Pond",StringComparison.Ordinal)?"PondQuery_Name":"PondQuery_StatusOk_Coral";
        return Unwrap(key,ui.English[name],out var fish)&&Index("Objects").GetValueOrDefault(fish) is string label
            ?string.Format(ui.Chinese[name],label):PondRequest(key);
    }

    private string? CalendarText(string source,Billboard board)
    {
        if(!tables.TryGetValue("#calendar",out var names)){
            names=new(StringComparer.Ordinal);
            // Read only the eight display names once. Never retain the festival scripts.
            using var loader=new ContentManager(Game1.content.ServiceProvider,Game1.content.RootDirectory);
            foreach(var date in loader.Load<Dictionary<string,string>>("Data/Festivals/FestivalDates").Keys){
                if(date.Length>12||date.IndexOfAny(new[]{'/','\\','.'})>=0)continue;
                string path="Data/Festivals/"+date;
                if(loader.Load<Dictionary<string,string>>(path).TryGetValue("name",out var en)&&
                   loader.Load<Dictionary<string,string>>(path+".zh-CN").TryGetValue("name",out var zh))
                    Add(names,en,zh);
            }
            tables["#calendar"]=names;
        }
        var lines=source.Split('\n');
        for(int i=0;i<lines.Length;i++){
            string label=lines[i].Trim();
            if(label.Length==0)continue;
            string? result=names.GetValueOrDefault(label);
            if(result==null&&Game1.player?.Name is string farmer&&farmer.Length>0){
                var ui=Pair("Strings/UI");
                const string wedding="Calendar_Wedding";
                if(Unwrap(label,ui.English[wedding].Replace("{0}",farmer).Replace("{1}","{0}"),out var npc)
                   &&Index("NPCNames").GetValueOrDefault(npc) is string who)
                    result=string.Format(ui.Chinese[wedding],farmer,who);
            }
            if(result==null&&lines.Length>1)result=TimeLabel(label,board)??Index("1_6_Strings").GetValueOrDefault(label);
            if(result==null)return null;
            lines[i]=result;
        }
        return string.Join('\n',lines);
    }
}
