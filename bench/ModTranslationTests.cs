using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using DewWords;
using StardewValley.Menus;

internal static class ModTranslationTests
{
    private sealed class ExampleMenu:IClickableMenu {}

    internal static void Run()
    {
        var root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"DewWords-"+Guid.NewGuid().ToString("N")));
        var font=new Artwork("src/assets/type.bin",out _);
        if(!font.CanDisplay("模组译文")||font.CanDisplay("🐔"))throw new Exception("Mod translation glyphs");
        var service=new MenuTranslation{Font=font};
        try{
            string Mod(string name,string id)
            {
                var dir=root.CreateSubdirectory(name);
                File.WriteAllText(Path.Combine(dir.FullName,"manifest.json"),"{\"UniqueID\":\""+id+"\",}",Encoding.UTF8);
                var lang=dir.CreateSubdirectory("i18n").FullName;
                File.WriteAllText(Path.Combine(lang,"default.json"),"{/*English*/\"Key\":\"This is an English sentence.\",\"action\":\"Old\",}",Encoding.UTF8);
                File.WriteAllText(Path.Combine(lang,"zh.json"),"{\"key\":\"这是一个英文句子。\",\"action\":\"旧\"}",Encoding.UTF8);
                return lang;
            }
            string path=Mod("group/sample","Example.Mod");
            File.WriteAllText(Path.Combine(path,"en.json"),"{\"action\":\"Toggle\"}");
            File.WriteAllText(Path.Combine(path,"zh-CN.json"),"{\"action\":\"切换\"}");
            Mod(".hidden","Hidden");Mod("disabled","Inactive");
            var active=new Dictionary<string,string?>{{"Example.Mod",typeof(ExampleMenu).Assembly.GetName().Name+".dll"},{"Hidden",null}};
            var mods=service.Mods;
            mods.Start(root,active);
            if(!SpinWait.SpinUntil(()=>mods.Ready!=null,5000))throw new Exception("Mod text task");
            var index=mods.Ready!;
            var menu=(ExampleMenu)FormatterServices.GetUninitializedObject(typeof(ExampleMenu));
            const string sentence="This is an English sentence.";
            if(index.Find(sentence)!="这是一个英文句子。"||index.Find("Toggle")!=null||
                index.Find("This is an^English sentence.")!="这是一个英文句子。"||
                index.Find(sentence,"Inactive")!=null||index.Find(sentence,"Hidden")!=null||
                service.Resolve("Toggle",menu,out bool fromMod)!="切换"||!fromMod)
                throw new Exception("Language overrides, owner or active mod filtering");
            service.Clear();
            if(mods.Ready!=index)throw new Exception("Do not rescan mods on asset invalidation");
            mods.Clear();
            if(mods.Ready!=null||mods.Owner(menu)!=null)throw new Exception("Title cleanup");
            string lang=Mod("group/SVE",SveDialogue.Id);
            File.WriteAllText(Path.Combine(lang,"default.json"),"{\"Nova.1\":\"The fresh apples are here.$h#$b#A second page for later.$2\"}");
            File.WriteAllText(Path.Combine(lang,"zh.json"),"{\"Nova.1\":\"新鲜苹果到了。$h#$b#下一页。$2\"}");
            active.Add(SveDialogue.Id,null);
            mods.Start(root,active,Path.Combine(root.FullName,"missing.tsv"));
            if(!SpinWait.SpinUntil(()=>mods.Ready!=null,5000))throw new Exception("SVE worker");
            var box=(DialogueBox)FormatterServices.GetUninitializedObject(typeof(DialogueBox));
            if(service.Resolve("The fresh apples^are here.",box,out fromMod)!="新鲜苹果到了。"||!fromMod)
                throw new Exception("SVE translation from a vanilla menu");
            mods.Clear();
            const string greeting="How are you?$1";
            string digest=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(greeting)));
            string notes=Path.Combine(root.FullName,"study.tsv");
            File.WriteAllText(notes,$"Festival.1\t{digest}\t最近好吗？$1\tNova\n");
            File.WriteAllText(Path.Combine(lang,"default.json"),JsonSerializer.Serialize(new Dictionary<string,string>{{"Festival.1",greeting}}));
            string chinese=Path.Combine(lang,"zh.json");
            File.Delete(chinese);
            SveDialogue? Read()=>ModTranslations.Load(root,new HashSet<string>{SveDialogue.Id},default,notes).Sve;
            string? Ask(SveDialogue? sve,string who)=>sve?.Find("How are you?",who,null,(_,_,v)=>v);
            var englishOnly=Read();
            if(Ask(englishOnly,"Nova")!="最近好吗？"||Ask(englishOnly,"Festival")!=null)
                throw new Exception("English-only SVE event speaker");
            File.WriteAllText(chinese,"{\"Festival.1\":\"你好吗？$1\"}");
            if(Ask(Read(),"Nova")!="你好吗？")throw new Exception("Installed translation retains verified speaker");
            File.WriteAllText(Path.Combine(lang,"default.json"),"{\"Festival.1\":\"How are you?$2\"}");
            if(Ask(Read(),"Nova")!=null)throw new Exception("Stale SVE speaker");
            string bad=Mod("broken","Bad");
            File.WriteAllText(Path.Combine(bad,"zh.json"),"{");
            var ids=new HashSet<string>{"Example.Mod","Bad"};
            index=ModTranslations.Load(root,ids,default);
            if(index.Find(sentence)!=null||index.Find("Toggle","Example.Mod")!="切换")throw new Exception("Incomplete scan leaked a shared match");
            Mod("duplicate","Example.Mod");
            if(ModTranslations.Load(root,ids,default).Find("Toggle","Example.Mod")!=null)throw new Exception("Duplicate ID");
            try{ModTranslations.Load(root,ids,new CancellationToken(true));throw new Exception("Scan was not cancelled");}
            catch(OperationCanceledException){}
            Console.WriteLine("Mod translation loader: active manifests, UTF-8 BOM, JSONC, locale overrides, menu owner, malformed, duplicate and cancellation OK.");
        }finally{service.Mods.Clear();root.Delete(true);}
        if(Environment.GetEnvironmentVariable("DEWWORDS_MOD_SAMPLES") is string samples)Samples(samples,font);
    }

    private static void Samples(string path,Artwork font)
    {
        var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(string name in new[]{"LookupAnything","Automate","ChestsAnywhere"})ids.Add("Pathoschild."+name);
        var time=Stopwatch.StartNew();
        var index=ModTranslations.Load(new DirectoryInfo(path),ids,default);
        time.Stop();
        var number=new Regex(@"\{0\}|\{\{ *(count|amount|number|quantity|value|level|days|price|total|percent|max|min) *\}\}",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        int total=0,exact=0,scoped=0,shared=0,renderable=0;
        int lookupRows=0,lookupMatches=0,lookupVisible=0;
        foreach(string line in File.ReadLines(Path.Combine(path,"pairs.jsonl"))){
            using var row=JsonDocument.Parse(line);
            string Get(string name)=>row.RootElement.GetProperty(name).GetString()!;
            string id="Pathoschild."+Get("mod"),en=Get("en");
            total++;
            bool lookup=id=="Pathoschild.LookupAnything";
            if(lookup)lookupRows++;
            if(index.Find(en,id)!=null)exact++;
            string shown=number.Replace(en,"17"),expected=MenuTranslation.Key(number.Replace(Get("zh"),"17"));
            if(index.Find(shown) is string common){
                if(common!=expected)throw new Exception("Incorrect unscoped match");
                shared++;
            }
            if(index.Find(shown,id) is not string result)continue;
            if(result!=expected&&!(lookup&&(en,result) is ("Love","好感度") or ("Growth","生长情况") or
                ("Sells for","售价") or ("Drops","掉落物，鱼塘产物") or ("Health","生命值，耐久度")))
                throw new Exception("Incorrect scoped match: "+Get("key"));
            if(lookup)lookupMatches++;
            if(font.CanDisplay(result)){
                renderable++;
                if(lookup)lookupVisible++;
            }
            scoped++;
        }
        if(scoped==0||shared==0)throw new Exception("Empty external language index");
        if(lookupRows>0)Console.WriteLine($"Lookup Anything: {lookupRows} pairs, numeric replay scoped {lookupMatches}, renderable {lookupVisible}.");
        Console.WriteLine($"Mod resources: {total} pairs, static {exact}, numeric replay scoped {scoped} (renderable {renderable}), unknown {shared}. Loader {time.Elapsed.TotalMilliseconds:F2} ms.");
    }
}
