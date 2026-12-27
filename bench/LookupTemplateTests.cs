using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using DewWords;

internal static class LookupTemplateTests
{
    private const string Id="Pathoschild.LookupAnything";
    internal static void Run()
    {
        var index=new ModTextIndex();
        void Add(string key,string en,string zh)=>index.Add(Id,
            new Dictionary<string,string>{{key,en}},new Dictionary<string,string>{{key,zh}});
        void Check(string text,string? expected)
        {
            if(index.Find(text,Id)!=expected)throw new Exception("Unexpected Lookup Anything result for "+text);
        }
        const string template="{{name}} has {{count}} of {{max}} points";
        Add("test.points",template,"上限 {{max}}，{{name}} 已获 {{count}} 分");
        const string shown="Red Fox has 7 of 120 points";
        Check(shown,"上限 120，Red Fox 已获 7 分");
        Check("Red Fox\nhas 7 of 120 points","上限 120，Red Fox 已获 7 分");
        Check("Red Fox has seven of 120 points",null);
        Check("Red Fox has 1.5 of 120 points",null);
        Check("Red Fox has 7 of 120 points extra",null);
        Check("Red $Fox has 7 of 120 points",null);
        Check("{{name}} has 7 of 120 points",null);
        if(index.Find(shown)!=null||index.Find(shown,"Other.Mod")!=null)throw new Exception("Template left its source");
        Add("test.missing","Get {{item}} today","领取 {{other}}");
        Add("test.extra","Buy {{item}} today","买入 {{item}} {{item}}");
        Add("test.control","Use {{item}} today","使用 {{item}}$h");
        Add("test.any","{{name}}","你好{{name}}");
        Add("test.adjacent","With {{name}}{{item}}","带着{{item}}的{{name}}");
        foreach(string bad in new[]{"Get Pearl today","Buy Pearl today","Use Pearl today","Pearl","With SkyPearl"})Check(bad,null);
        Add("test.ambiguous",template,"另一个解释 {{name}} {{max}} {{count}}");
        Check(shown,null);
        Add("test.rate","At {{percent}}% with {{count}} left","还剩 {{count}} 个，进度 {{percent}}%");
        Check("At 17.5% with 1,234 left","还剩 1,234 个，进度 17.5%");
        Check("At 17.5% with 1,23 left",null);
        Check("At 17.5% with -2 left",null);
        Check("At 17.5,000% with 5 left",null);
        Add("test.status","{{name}} is ready","{{name}}已就绪");
        Check("Cup of Tea is ready","Cup of Tea已就绪");
        Check("He thinks it is ready",null);
        Add("test.multiple","Use {{search}} and {{item}}","使用{{item}}与{{search}}");
        Check("Use Silver and Gold and Milk",null);
        Check("Use Silver and Milk","使用Milk与Silver");
        Check("Use "+new string('X',161)+" and Milk",null);
        Add("condition.raw-condition","query \"{{tag}}\"","{{tag}}");
        Check("query \"HAS_ITEM 42\"","条件查询“HAS_ITEM 42”");
        Check("query \"bad\"token\"",null);
        Check("query \"$command\"",null);
        for(int i=0;i<200;i++)Add("overflow"+i,"Row "+i+" holds {{name}}","包含{{name}}");
        Check("Cup of Tea is ready",null);
        if(Environment.GetEnvironmentVariable("DEWWORDS_MOD_SAMPLES") is string path)Samples(path);
    }

    // Distinct substitutions make accidental swaps visible. Retain literal names
    // and item values so those hits aren't counted as fully Chinese translations.
    private static string Value(string slot)=>slot switch{
        "count"=>"7","max"=>"20","min"=>"3","value"=>"6","level"=>"5","price"=>"140",
        "percent"=>"18","amount"=>"4","days"=>"2","chance"=>"8.5","multiplier"=>"1.5",
        "x"=>"25","y"=>"61","index"=>"44","step"=>"2","filled"=>"12","hayCount"=>"15",
        "maxHayInLocation"=>"480","maxHayInBuilding"=>"240","requiredCount"=>"100",
        "daysToFirstHarvest"=>"9","daysToNextHarvests"=>"3","baseCount"=>"10","expNeeded"=>"32",
        "shownSpeed"=>"5","actualSpeed"=>"3","speed"=>"9","milliseconds"=>"75","lineBreak"=>"\n",
        "itemId"=>"24","qualifiedItemId"=>"(O)24","id"=>"2","quality"=>"gold","time"=>"11:30 am",
        "relativeDate"=>"tomorrow","date"=>"Fall 14","season"=>"Fall","seasons"=>"Summer, Fall",
        "name"=>"Fern","baseName"=>"Tea","item"=>"Pumpkin","itemName"=>"Copper Bar",
        "itemList"=>"Jam, Tea","label"=>"Berry","nextLabel"=>"Adult","locationName"=>"Forest",
        "tilesheetPath"=>"Maps/Forest","tags"=>"'food', 'red'","stage"=>"Sapling","stageName"=>"Sprout",
        "fruitName"=>"Apple","tag"=>"food","times"=>"6 am to 7 pm","locations"=>"Beach, River",
        "search"=>"tea","layer"=>"Back","recipes"=>"Bread, Toast","quests"=>"Gather Wheat",
        "conditions"=>"in summer","bundles"=>"Crops","tilesheetId"=>"sheet_1","areaName"=>"Cove",
        "location"=>"Farm","modName"=>"Example","type"=>"Crop",
        _=>throw new Exception("Add a replay fixture for slot "+slot)
    };

    internal static void Samples(string path,bool baseline=false)
    {
        var en=new Dictionary<string,string>();
        var zh=new Dictionary<string,string>();
        foreach(string line in File.ReadLines(Path.Combine(path,"pairs.jsonl"))){
            using var row=JsonDocument.Parse(line);
            string Get(string field)=>row.RootElement.GetProperty(field).GetString()!;
            if(Get("mod")!="LookupAnything")continue;
            en.Add(Get("key"),Get("en"));
            zh.Add(Get("key"),Get("zh"));
        }
        var index=new ModTextIndex();
        index.Add(Id,en,zh);
        var token=new Regex(@"\{\{ *([A-Za-z]+) *\}\}");
        string Render(string text)=>MenuTranslation.Key(token.Replace(text,m=>Value(m.Groups[1].Value)));
        var font=new Artwork("src/assets/type.bin",out _);
        int complete=0,partial=0,compatible=0,latinSlots=0;
        var unneeded=new List<string>();
        var missed=new List<string>();
        foreach(var (key,source) in en){
            string shown=Render(source),expected=Render(zh[key]);
            if(key=="condition.raw-context-tag"&&expected=="‘food’")expected="上下文标签“food”";
            if(key=="condition.raw-condition"&&expected=="food")expected="条件查询“food”";
            var actual=index.Find(shown,Id);
            if(actual!=null&&!font.CanDisplay(actual))throw new Exception("Missing Lookup glyph: "+key);
            if(actual==null){
                if(!Regex.IsMatch(token.Replace(source,""),"[a-zA-Z]")||shown==expected)unneeded.Add(key);
                else missed.Add(key);
                continue;
            }
            string? shared=source switch{
                "Health"=>"生命值，耐久度","Drops"=>"掉落物，鱼塘产物","Growth"=>"生长情况",
                "Love"=>"好感度","Sells for"=>"售价",_=>null};
            if(shared!=null){
                if(actual!=shared)throw new Exception("Bad shared label "+key);
                compatible++;
                continue;
            }
            if(actual!=expected)throw new Exception("Wrong scoped translation for "+key);
            if(Regex.IsMatch(actual,"[a-zA-Z]")){
                partial++;
                foreach(Match slot in token.Matches(zh[key]))
                    if(Regex.IsMatch(Value(slot.Groups[1].Value),"[a-zA-Z]")){latinSlots++;break;}
            }
            else complete++;
        }
        int hits=complete+partial+compatible;
        if(en.Count==0||hits+unneeded.Count+missed.Count!=en.Count)throw new Exception("Incomplete replay");
        Console.WriteLine($"Lookup template replay {hits}/{en.Count}: complete {complete}, Latin retained {partial} ({latinSlots} with Latin slot values), compatible labels {compatible}, no fixed translation needed {unneeded.Count}, unresolved {missed.Count}.");
        Console.WriteLine("Lookup no fixed translation: "+string.Join(", ",unneeded));
        Console.WriteLine("Lookup unresolved keys: "+string.Join(", ",missed));
        if(en.Count==532&&hits<(baseline?416:519))throw new Exception("Lookup template replay regression");
    }
}
