using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework.Content;
using StardewValley;
using StardewValley.Menus;

namespace DewWords;

// Index paired local resources lazily, only on a translation request. A duplicated
// spelling with conflicting translations in one table is not a reliable match.
internal sealed partial class MenuTranslation
{
    internal readonly Translation Dialogue;
    internal readonly ModTranslations Mods=new();
    internal Artwork? Font {get;set;}
    internal MenuTranslation()=>Dialogue=new Translation(DialogueParameter);
    private readonly Dictionary<string,OfficialText> pairs=new(StringComparer.Ordinal);
    internal OfficialText Pair(string name)
    {
        if(!pairs.TryGetValue(name,out var pair))
            pairs[name]=pair=name=="Strings/Objects"?Pickups.Names:new OfficialText(name);
        return pair;
    }
    private readonly Dictionary<string,Dictionary<string,string?>> tables=new();
    private readonly Dictionary<string,string> menuFormats=new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> itemFormats=new(StringComparer.Ordinal);
    private static readonly Regex AttributeLine=new(@"\A([+-]?[0-9]+(?:\.[0-9]+)?)(?:-([0-9]+))?( [A-Za-z. ]+)\z");
    private static readonly Regex Money=new(@"^(Current Funds|Total Earnings|Your Funds|Farm Earnings): ([0-9]{1,3}(?:,[0-9]{3})*|[0-9]+)g$");
    private static readonly Regex DateLine=new(@"^Day ([1-9]|1[0-9]|2[0-8]) of (Spring|Summer|Fall|Winter), Year ([1-9][0-9]*)$");
    private static readonly Regex Days=new(@"\A(0|[1-9][0-9]*) (Days?)\z");
    private static readonly Regex Age=new(@"\AAge: (?:1 month|([2-9]|[1-9][0-9]+) months)( \(Baby\))?\z");
    private static readonly Regex Year=new(@"\AYear ([1-9][0-9]*)\z");
    private static readonly string[] Common={"UI","StringsFromCSFiles","1_6_Strings"};
    private static readonly string[] Items={"Objects","Tools","Weapons","BigCraftables","Furniture","Shirts","Pants","EnchantmentNames","Data/hats","Data/Boots"};
    private static readonly string[] Other={"Locations","StringsFromMaps","Buildings","NPCNames","WorldMap","BundleNames","SpecialOrderStrings","SimpleNonVillagerDialogues"};
    private static readonly Regex Whitespace=new(@"\s+");
    private static readonly char[] Control={'{','}','[',']','$','@','¦'};
    internal static string Key(string s)
    {
        s=s.Trim();
        for(int i=0;i<s.Length;i++)
            if(s[i]<' '||s[i]==' '&&i+1<s.Length&&s[i+1]==' ')return Whitespace.Replace(s," ");
        return s;
    }
    private static bool Unwrap(string text,string format,out string value)
    {
        value=string.Empty;
        int i=format.IndexOf("{0}",StringComparison.Ordinal);
        if(i<0||format.Length==3||format.IndexOf('{',i+1)>=0||format.IndexOf('{')!=i)return false;
        int length=text.Length-format.Length+3;
        if(length<=0||!text.AsSpan().StartsWith(format.AsSpan(0,i))||!text.AsSpan().EndsWith(format.AsSpan(i+3)))return false;
        value=text.Substring(i,length);
        return true;
    }

    internal void Clear()
    {
        tables.Clear();pairs.Clear();menuFormats.Clear();itemFormats.Clear();letterFormats.Clear();ClearItemText();
        Dialogue.Clear();QuestTranslation.Clear();ClearEventText();
    }

    private static void Add(Dictionary<string,string?> table,string en,string zh)
    {
        // SpriteText uses ^ for a line break. Keep raw NPC scripts out of
        // this conversion: Translation.Match handles their gender switches.
        string key=Key(en.Replace('^','\n'));
        zh=zh.Trim().Replace('^','\n');
        if(key.Length==0||zh.Length==0||key==zh||zh.IndexOfAny(Control)>=0)return;
        // A numeric percentage is ordinary prose. Never display an unresolved %command.
        for(int i=zh.IndexOf('%');i>=0;i=zh.IndexOf('%',i+1))
            if(i==0||!char.IsDigit(zh[i-1])||i+1<zh.Length&&zh[i+1] is >= 'a' and <= 'z' or >= 'A' and <= 'Z')return;
        if(!table.TryAdd(key,zh)&&table[key]!=zh)table[key]=null;
    }

    // Some order descriptions and objectives share a localized choice table.
    // Index only complete pairs. Never roll an order or infer a missing substitution.
    private static void AddOrderVariants(Dictionary<string,string?> table,OfficialText pair,string id,string en,string zh)
    {
        int split=id.IndexOf('_'),start=en.IndexOf('{');
        if(split<1||start<0)return;
        int end=en.IndexOf('}',start);
        if(end<=start+1)return;
        string token=en[start..(end+1)];
        if(!zh.Contains(token,StringComparison.Ordinal))return;
        string[] parts=en[(start+1)..end].Split(':',2);
        string prefix=id[..split]+"_RE_"+parts[0]+"_";
        string suffix=parts.Length==1?"":"_"+parts[1];
        for(int i=0;;i++){
            string field=prefix+i+suffix;
            if(!pair.English.TryGetValue(field,out var value))return;
            if(!string.IsNullOrWhiteSpace(value)&&pair.Chinese.TryGetValue(field,out var translated)&&!string.IsNullOrWhiteSpace(translated))
                Add(table,en.Replace(token,value),zh.Replace(token,translated));
        }
    }

    private Dictionary<string,string?> Index(string name)
    {
        if(tables.TryGetValue(name,out var found))return found;
        var result=new Dictionary<string,string?>(name=="Buildings"?StringComparer.OrdinalIgnoreCase:StringComparer.Ordinal);
        tables[name]=result;
        try{
            if(name is "Data/SecretNotes" or "Data/Achievements"){
                using var loader=new ContentManager(Game1.content.ServiceProvider,Game1.content.RootDirectory);
                var localized=loader.Load<Dictionary<int,string>>(name+".zh-CN");
                foreach(var (id,en) in loader.Load<Dictionary<int,string>>(name)){
                    if(!localized.TryGetValue(id,out var zh))continue;
                    if(name=="Data/SecretNotes"){
                        string player=Game1.player?.Name??"@";
                        Add(result,en.Split('%',2)[0].Replace("@",player),zh.Split('%',2)[0].Replace("@",player));
                    }
                    else{
                        var a=en.Split('^');var b=zh.Split('^');
                        if(a.Length>=2&&b.Length>=2){
                            Add(result,a[0],b[0]);Add(result,a[1],b[1]);
                            Add(result,a[0]+" "+a[1],b[0]+"\n\n"+b[1]);
                        }
                    }
                }
                return result;
            }
            // Discard raw tables that are only needed to construct the lookup index.
            string path=name.StartsWith("Data/",StringComparison.Ordinal)?name:"Strings/"+name;
            var pair=name is "UI" or "StringsFromCSFiles" or "Objects" or "Tools" or "Locations" or "Buildings" or "FarmAnimals" or
                "1_6_Strings" or "SpecialOrderStrings" or "BigCraftables" or "Data/Boots" or "Data/hats"
                ?Pair(path):new OfficialText(path);
            foreach(var (id,en) in pair.English){
                if(string.IsNullOrEmpty(en)||!pair.Chinese.TryGetValue(id,out string? zh)||string.IsNullOrEmpty(zh))continue;
                // Keep only known formats from the same local resource pass.
                if(name=="UI"&&id is ("Inventory_FarmName" or "Inventory_CurrentFunds" or "Inventory_TotalEarnings" or
                    "Inventory_CurrentFunds_Separate" or "Inventory_TotalEarnings_Separate" or
                    "AnimalQuery_AgeN" or "Billboard_Year" or "Billboard_Birthday" or "Billboard_SBirthday")||
                    name=="StringsFromCSFiles"&&id is ("Utility.cs.5678" or "Utility.cs.5680" or "Utility.cs.5681" or
                    "Utility.cs.5682" or "Utility.cs.5683" or "QuestLog.cs.11374" or "QuestLog.cs.11375"))
                    menuFormats[en]=zh;
                if(name=="SpecialOrderStrings"&&en.Contains('{'))AddOrderVariants(result,pair,id,en,zh);
                if(name=="UI"&&id.StartsWith("ItemHover_",StringComparison.Ordinal)&&en.Contains("{0}",StringComparison.Ordinal))
                    itemFormats[en]=zh;
                if(name is "Data/Boots" or "Data/hats"){
                    var a=en.Split('/');var b=zh.Split('/');
                    int title=name=="Data/hats"?5:6;
                    if(a.Length>title&&b.Length>title){Add(result,a[title],b[title]);Add(result,a[1],b[1]);}
                }
                else if(name is "Data/Bundles" or "Data/TV/CookingChannel"){
                    int slot=name=="Data/Bundles"?6:1;
                    var a=en.Split('/');var b=zh.Split('/');
                    if(a.Length<=slot||b.Length<=slot)continue;
                    Add(result,a[slot],b[slot]);
                    if(name=="Data/Bundles"){
                        var ui=Pair("Strings/UI");
                        const string label="JunimoNote_BundleName";
                        Add(result,string.Format(ui.English[label],a[slot]),string.Format(ui.Chinese[label],b[slot]));
                    }
                }
                else if(name=="Locations"&&id.StartsWith("ScienceHouse_Renovation_",StringComparison.Ordinal)||
                    name=="1_6_Strings"&&id.StartsWith("Renovation_",StringComparison.Ordinal)){
                    // The catalogue, tooltip and placement prompt use separate fields.
                    var a=en.Split('/');var b=zh.Split('/');
                    if(a.Length==3&&b.Length==3)
                        for(int i=0;i<3;i++)Add(result,a[i],b[i]);
                }
                else if(name=="Data/Quests"){
                    var english=en.Split('/');var chinese=zh.Split('/');
                    for(int i=1;i<=3&&i<english.Length&&i<chinese.Length;i++)Add(result,english[i],chinese[i]);
                }
                else if(name=="Data/mail"){
                    var ea=en.Split("[#]",2);var ca=zh.Split("[#]",2);
                    if(ea.Length==2&&ca.Length==2)Add(result,ea[1],ca[1]);
                    string Body(string s){
                        s=Regex.Replace(s,@"%item\b.*?%%","",RegexOptions.Singleline);
                        return s.Replace('^','\n').Replace("@",Game1.player?.Name??"@");
                    }
                    AddLetter(result,Body(ea[0]),Body(ca[0]));
                }
                else Add(result,en,zh);
            }
        }catch(ContentLoadException){return result;}
        return result;
    }

    private string? ItemAttribute(string text)
    {
        // The toolbar capture adds the unit represented by the coin icon.
        if(text[0] is >= '0' and <= '9'&&text.EndsWith('g')){
            const string price="LoadGameMenu.cs.11020";
            var code=Pair("Strings/StringsFromCSFiles");
            if(code.English.TryGetValue(price,out var format)&&Unwrap(text,format,out var gold)&&
                CoinAmount(gold)&&code.Chinese.TryGetValue(price,out var money))return string.Format(money,gold);
        }
        var match=AttributeLine.Match(text);
        if(!match.Success)return null;
        Index("UI");
        string value=match.Groups[1].Value,label=match.Groups[3].Value;
        if(match.Groups[2].Success)
            return itemFormats.TryGetValue("{0}-{1}"+label,out var range)?string.Format(range,value,match.Groups[2].Value):null;
        // Some equipment labels supply their own plus sign. Food uses a signed value.
        if(value[0]=='+'&&itemFormats.TryGetValue("+{0}"+label,out var bonus))return string.Format(bonus,value[1..]);
        return itemFormats.TryGetValue("{0}"+label,out var stat)?string.Format(stat,value):null;
    }

    private string? TimeLabel(string text,IClickableMenu? menu)
    {
        string? Format(string pattern,string value)=>
            menuFormats.TryGetValue(pattern,out var zh)?string.Format(zh,value):null;
        if(menu is SpecialOrdersBoard or QuestLog or CarpenterMenu){
            var days=Days.Match(text);
            if(!days.Success)return null;
            string count=days.Groups[1].Value,unit=days.Groups[2].Value;
            if((count is "0" or "1")!=(unit=="Day"))return null;
            Index("StringsFromCSFiles");
            return Format("{0} "+unit,count);
        }
        if(menu is Billboard){
            Index("UI");
            var year=Year.Match(text);
            if(year.Success)return Format("Year {0}",year.Groups[1].Value);
            int mark=text.IndexOf('\'');
            if(mark>0&&text[mark..] is ("'s Birthday" or "' Birthday")&&
                Index("NPCNames").GetValueOrDefault(text[..mark]) is string who)
                return Format("{0}"+text[mark..],who);
        }
        if(menu is AnimalQueryMenu){
            var age=Age.Match(text);
            if(!age.Success)return null;
            var ui=Index("UI");
            string? value=age.Groups[1].Success?Format("Age: {0} months",age.Groups[1].Value):ui.GetValueOrDefault("Age: 1 month");
            if(value==null||!age.Groups[2].Success)return value;
            return ui.GetValueOrDefault("(Baby)") is string baby?value+baby:null;
        }
        return null;
    }

    private string? InventoryLine(string text,bool tip=false)
    {
        if(tip){
            // InventoryPage joins the level and farmer rank into one tooltip.
            if(!text.StartsWith("Level ",StringComparison.Ordinal))return null;
            int line=text.IndexOf('\n');
            if(line<1||CounterText(text[..line].Trim(),"Inventory_PortraitHover_Level") is not string level)return null;
            return FarmerRank(Key(text[(line+1)..])) is string rank?level+"\n"+rank:null;
        }
        // Only use values from the captured line, even if the player's balance changed.
        if(text.EndsWith(" Farm",StringComparison.Ordinal)&&text.Length>5){
            Index("UI");
            return menuFormats.TryGetValue("{0} Farm",out var farm)?string.Format(farm,text[..^5]):null;
        }
        var amount=Money.Match(text);
        if(amount.Success){
            Index("UI");
            string format=amount.Groups[1].Value+": {0}g";
            return menuFormats.TryGetValue(format,out var money)?string.Format(money,amount.Groups[2].Value):null;
        }
        var date=DateLine.Match(text);
        if(!date.Success)return null;
        Index("StringsFromCSFiles");
        return menuFormats.TryGetValue("Day {0} of {1}, Year {2}",out var pattern)&&
            menuFormats.TryGetValue(date.Groups[2].Value,out var season)
            ?string.Format(pattern,date.Groups[1].Value,season,date.Groups[3].Value):null;
    }

    internal string? Resolve(string source,IClickableMenu? menu,bool item=false)=>Resolve(source,menu,out _,item);

    internal string? Resolve(string source,IClickableMenu? menu,out bool fromMod,bool item=false,bool sveItem=false)
    {
        fromMod=false;
        var index=Mods.Ready;
        if(index is not {HasEntries:true})return Official(source,menu,item);
        string? id;
        try{id=Mods.Owner(menu);}
        catch(Exception){return Official(source,menu,item);}
        // Vanilla menus and unowned text retain the original game lookup priority.
        if(id==null&&Official(source,menu,item) is string native)return native;
        string? match;
        if(id==null&&menu is DialogueBox box&&index.Sve is { } sve){
            try{match=sve.Resolve(source,box,SveParameter,index);}
            catch(Exception){return null;}
        }
        else{
            match=index.Find(source,id,out bool conflict);
            if(id==null&&!conflict&&match==null&&index.Sve!=null&&MenuSection.VisiblePage(menu) is LetterViewerMenu letter)
                match=index.Sve.Letter(source,letter,SveParameter);
            if(id==null&&item&&sveItem&&!conflict&&match==null)
                match=index.Find(source,SveDialogue.Id);
        }
        if(match!=null&&Font?.CanDisplay(match)!=false){
            fromMod=true;
            return match;
        }
        return id==null?null:Official(source,menu,item);
    }

    private string? SveParameter(string key,int slot,string value)
    {
        // Pierre's sale uses an object's display name. Avoid loading unrelated
        // clothing, weapon and furniture tables for an unfamiliar crop.
        if(slot==2&&key==SveDialogue.PurchaseKey)
            return value.Length<=128?Index("Objects").GetValueOrDefault(value)??Product(value)??Mods.Ready?.Find(value,SveDialogue.Id):null;
        string token=SveDialogue.Variable(slot);
        if(token is "%time" or "%year")return DialogueParameter(token,slot,value);
        // The displayed text is the source of truth. Never fetch pets, children
        // or future dialogue state to fill a name which isn't on screen.
        if(value.Length>32||value!=value.Trim())return null;
        if(token=="@"&&Game1.player?.Name!=value)return null;
        if(token=="%farm"&&Game1.player?.farmName.Value!=value)return null;
        return value;
    }

    private string? Official(string source,IClickableMenu? menu,bool item)
    {
        try{
            string key=Key(source.Replace('^','\n'));
            if(key.Length==0)return null;
            if(menu is DialogueBox box){
                if(key==Sample.Practice.Replace('^',' '))return TranslationPanel.Example;
                if(EventText(key,box) is string eventText)return eventText;
                if(NpcText(key,box) is string reaction)return reaction;
                if(Translation.CurrentLine(box.characterDialogue) is string line&&Key(line).Contains(key,StringComparison.Ordinal)
                    &&Dialogue.Resolve(box) is string dialogue)return dialogue;
                if(PromptText(key,box,source) is string prompt)return prompt;
                if(box.characterDialogue?.TranslationKey==null&&key.Length>8){
                    string? extra=Index("Data/ExtraDialogue").GetValueOrDefault(key);
                    if(extra!=null)return extra;
                    if(box.characterDialogue?.speaker==null){
                        var tv=Index("Data/TV/CookingChannel").GetValueOrDefault(key)
                            ??Index("Data/TV/TipChannel").GetValueOrDefault(key)??Index("Notes").GetValueOrDefault(key);
                        if(tv!=null)return tv;
                    }
                }
            }
            var visible=MenuSection.VisiblePage(menu);
            if(visible is LetterViewerMenu or CollectionsPage||menu is GameMenu tab&&tab.currentTab==GameMenu.collectionsTab){
                if(visible is not LetterViewerMenu&&CollectionText(source) is string stats)return stats;
                if(LetterText(key,visible) is string mail)return MatchLayout(source,mail);
            }
            if(menu is ItemListMenu&&CounterText(key,"ItemList_ItemsLostValue") is string loss)return loss;
            if(PanelLabel(key,menu) is string panel)return panel;
            if(menu is JunimoNoteMenu&&Index("Data/Bundles").GetValueOrDefault(key) is string bundle)return bundle;
            if(menu is PondQueryMenu&&PondText(key) is string pond)return pond;
            if((!item||menu is Billboard)&&TimeLabel(key,menu) is string label)return label;
            if(menu is Billboard {calendarDays:not null} calendar&&CalendarText(source,calendar) is string entry)return entry;
            if(menu is Billboard {calendarDays:null,acceptQuestButton:not null}&&Game1.questOfTheDay is { } daily&&
                daily._questDescription is string posted&&Key(posted)==key)
                return QuestTranslation.Resolve(daily);
            if(item&&ItemAttribute(key) is string stat)return stat;
            if(!item&&menu is (SpecialOrdersBoard or QuestLog)&&
                Index("SpecialOrderStrings").GetValueOrDefault(key) is string order)return order;
            if((visible is InventoryPage||menu is GameMenu game&&game.currentTab==GameMenu.inventoryTab)&&
                InventoryLine(source,item) is string field)return field;
            if(menu is GameMenu&&Index("Data/Achievements").GetValueOrDefault(key) is string achievement)return achievement;
            if(menu is QuestLog&&Index("Data/Quests").GetValueOrDefault(key) is string quest)return quest;
            if(LevelText(key,menu,item) is string level)return level;
            if(TaskText(key,menu,item) is string task)return task;
            string? Search(string[] names){
                foreach(string file in names)
                    if(Index(file).GetValueOrDefault(key) is string value)return value;
                return null;
            }
            bool inventory=item||menu is ItemGrabMenu or ShopMenu or GameMenu;
            return (inventory?Search(Items):null)??Search(Common)??Search(Other)??(!inventory?Search(Items):null)
                ??ItemText(source,menu,item);
        }
        // Missing optional files or third-party data must leave word lookup usable.
        catch(Exception){return null;}
    }

    // Preserve paragraph breaks and signature indentation, without mistaking
    // automatic word wraps for extra paragraphs or reordering translated text.
    internal static string MatchLayout(string source,string translated)
    {
        string[] en=source.Replace("\r","").Replace('^','\n').Split('\n');
        string[] zh=translated.Replace("\r","").Replace('^','\n').Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        if(en.Length==1||Array.FindAll(en,s=>!string.IsNullOrWhiteSpace(s)).Length!=zh.Length)return translated;
        int index=0;
        for(int i=0;i<en.Length;i++){
            string line=en[i];
            en[i]=string.IsNullOrWhiteSpace(line)?"":line[..(line.Length-line.TrimStart().Length)]+zh[index++];
        }
        return string.Join('\n',en);
    }

    internal const string GlossNote="未找到整段译文，仍可选词朗读";
    internal static string Gloss(Page page)
    {
        var result=new StringBuilder(GlossNote);
        int previous=0;
        for(int i=0;i<page.Marks.Count;){
            var entry=page.Lookup(i);
            if(result.Length>3000){result.Append('…');break;}
            if(i==0||page.Text.AsSpan(previous,page.Marks[i].Start-previous).IndexOfAny('\n','^')>=0)result.Append('\n');
            else result.Append("  ");
            result.Append(entry.Head);
            if(entry.Meaning!="暂未收录")result.Append(' ').Append(entry.Meaning);
            previous=page.Marks[entry.Last].End;
            i=entry.Last+1;
        }
        return result.ToString();
    }
}
