using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.Serialization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using DewWords;
using StardewValley;
using StardewValley.Menus;

internal static class SveDialogueTests
{
    private const string Notes="src/assets/sve.tsv";
    private static T Empty<T>()=>(T)FormatterServices.GetUninitializedObject(typeof(T));
    private static string? Param(string _,int slot,string value)=>SveDialogue.Variable(slot) switch {
        "%time"=>value=="3:10 pm"?"下午3:10":null,
        "@"=>value is "June" or "Red Fox"?value:null,
        "%farm"=>value=="Green Hill"?value:null,
        _=>value
    };
    private static void Check(bool ok,string what)
    {
        if(!ok)throw new Exception("SVE: "+what);
    }

    internal static void Run()
    {
        var table=new SveDialogue();
        var box=Empty<DialogueBox>();
        var npc=Empty<NPC>();
        typeof(Character).GetField("name")!.SetValue(npc,new Netcode.NetString("Nova"));
        var d=Empty<Dialogue>();
        box.characterDialogue=d;d.speaker=npc;
        bool ran=false;
        void Line(string text)=>d.dialogues=new(){new DialogueLine(text,()=>ran=true)};
        string? Get(string shown)=>table.Resolve(shown,box,Param);
        const string en="Hello @, how is %farm today?$2#$b#%pet and %kid1 are here.$h#$e#See you!$1";
        const string zh="你好，@，%farm今天怎么样？$2#$b#%kid1和%pet在这里。$h#$e#再见！$1";
        table.Add("Nova.Intro",en,zh);
        Line("Hello Red Fox, how is Green Hill today?");
        Check(Get("how is Green^Hill")=="你好，Red Fox，Green Hill今天怎么样？","word wrap and names");
        Check(Get("See you!")==null,"hidden page");
        Line("Ollie and Jo are here.");
        Check(Get("Ollie and Jo are here.")=="Jo和Ollie在这里。","name reordering");
        Line("See you!");
        Check(Get("See you!")=="再见！"&&table.Find("See you!","Other",null,Param)==null,"speaker");
        table.Add("Nova.Clock","It is %time at the mill.","磨坊现在是%time。");
        Check(table.Find("It is 3:10 pm at the mill.",null,null,Param)=="磨坊现在是下午3:10。","clock");
        Check(table.Find("It is something at the mill.",null,null,Param)==null,"invalid time");
        table.Add("Nova.Repeat","@, you are really @?","@，你真是@吗？");
        Check(table.Find("June, you are really Jo?","Nova",null,Param)==null,"repeated slot");
        table.Add("Nova.Name","Meet me at the pier, @.","码头见，@。");
        table.Add("Nova.Married","Meet me at the pier, my dear.","码头见，亲爱的。");
        Check(table.Find("Meet me at the pier, my dear.","Nova",null,Param)=="码头见，亲爱的。","literal endearment");
        Check(table.Find("Meet me at the pier, June.","Nova",null,Param)=="码头见，June。","actual name");
        Check(table.Find("Meet me at the pier, my dear.","Nova",null,(_,_,v)=>v)==null,"name collision");
        table.Add("Nova.Branch","$p 23#Visit the hill.$1|Go down to the beach.$2","$p 23#去山上。$1|下去海滩。$2");
        Line("Visit the hill.");
        Check(Get("Visit the hill.")=="去山上。","selected branch");
        table.Add("Nova.Decision","$query SOME_FLAG#Left side|Right side","$query SOME_FLAG#左侧|右侧");
        Line("Right side");
        Check(Get("Right side")=="右侧","query without evaluating");
        table.Add("Nova.Gift","A little present for you.[11 22]$1","给你一份小礼物。[11 22]$1");
        table.Add("Nova.Other","This is another gift.[440]","还有这件礼物。[441]");
        Line("A little present for you.");
        Check(Get("A little present for you.")=="给你一份小礼物。"&&!ran,"item command");
        Line("This is another gift.");
        Check(Get("This is another gift.")==null,"mismatched item command");
        table.Add("Nova.Break","First.$0#$b$Second.","开头。$0#$b#第二句。");
        Line("Second.");Check(Get("Second.")=="第二句。","damaged separator");
        table.Add("Nova.Pair","Hello sir.$0^Hello ma'am.$1","先生好。$0^女士好。$1");
        Line("Hello ma'am.");Check(Get("Hello ma'am.")=="女士好。"&&Get("Hello sir.")==null,"selected variant");
        table.Add("String.42","This way to the old town^Here is the lake","前往旧城区^这里是湖");
        Check(table.Find("Here is the lake","String",null,Param)==null,"multiline sign");
        table.Add("Nova.Choices","$q 1 go#Leave now?#$r 1 0 stay#Wait.#$r 2 0 yes#Go.",
                  "$q 1 go#现在走吗？#$r 1 0 stay#等等。#$r 2 0 yes#走吧。");
        Line("Leave now?");box.isQuestion=true;box.responses=new[]{new Response("stay","Wait.")};
        Check(Get("Leave now?")=="现在走吗？"&&Get("Wait.")=="等等。"&&Get("Go.")==null,"visible answers");
        box.characterDialogue=null;
        Check(Get("Leave now?")=="现在走吗？","event question without an NPC");
        box.responses=new[]{new Response("other","Wait.")};
        Check(Get("Leave now?")==null,"unrelated event question");
        box.characterDialogue=d;
        box.responses=new[]{new Response("yes","Wait.")};
        Check(Get("Wait.")==null,"wrong response ID");
        box.responses=new[]{new Response("yes","Wait."),new Response("stay","Wait.")};
        Check(Get("Wait.")==null&&!ran,"ambiguous choices or action executed");
        table.LinkChoices(new Dictionary<string,string>{{"Wizard.8hearts.14","Ask?#$r -1 0 wizard_event3#"},{"Wizard.8hearts.15","That was kind."}},
            new Dictionary<string,string>{{"Wizard.8hearts.15","真贴心。"},{"Wizard.8hearts.14","问问？#$r -1 0 wizard_event3#"}});
        table.Add("Wizard.8hearts.15","That was kind.#$r -1 0 wizard_event4#","真贴心。#$r -1 0 wizard_event4#");
        box.responses=new[]{new Response("wizard_event3","That was kind.")};
        Check(Get("That was kind.")=="真贴心。","split choice");
        box.responses=new[]{new Response("wizard_event4","That was kind.")};
        Check(Get("That was kind.")==null,"split choice ID");
        table.Add("Linus.Event2.05","$y 'Ready now?_Yes._Great!_No._Maybe later.'","$y '准备好了吗？_好了。_太好了！_没有。_下次吧。'");
        typeof(Character).GetField("name")!.SetValue(npc,new Netcode.NetString("Linus"));
        Line("Ready now?");box.responses=new[]{new Response("quickResponse1","Yes."),new Response("quickResponse3","No.")};
        Check(Get("Yes.")=="好了。"&&Get("Ready now?")=="准备好了吗？"&&Get("Great!")==null,"quick question");
        table.Add("Nova.A","See you!$2","明天见！$2");
        Check(table.Find("See you!","Nova",null,Param)==null,"conflicting meanings");
        foreach(var invalid in new[]{"$q 1 go#走吗？#$r 2 0 changed#等等。","$q 1 go#走吗？|$r 1 0 stay#等等。","走吗？"}){
            var broken=new SveDialogue();
            broken.Add("Nova.Broken","$q 1 go#Ready?#$r 1 0 stay#Wait.",invalid);
            Check(broken.Find("Ready?","Nova",null,Param)==null,"misaligned commands");
        }
        table.Add("Nova.Bad","This is a %random story.","这是%random故事。");
        table.Add("Nova.Bad2","Home of @.","%farm的家。");
        Check(table.Find("This is a wild story.","Nova",null,Param)==null&&
              table.Find("Home of Jo.","Nova",null,Param)==null,"unknown or mismatched variables");
        var capped=new SveDialogue();
        for(int i=0;i<257;i++)capped.Add("Nova."+i,"I am visiting stop "+i+" with @.","我和@在第"+i+"站。");
        capped.Add("Nova.Ok","The library is open today!$1","今天图书馆开放！");
        Check(capped.Find("I am visiting stop 3 with June.",null,null,Param)==null&&
              capped.Find("The library is open today!",null,null,Param)=="今天图书馆开放！","isolated template limit");
        var all=new ModTextIndex();
        all.Add("Unrelated",new Dictionary<string,string>{{"Nova.Intro",en}},new Dictionary<string,string>{{"Nova.Intro",zh}});
        Check(all.Sve==null,"unrelated pack");
        all.Add(SveDialogue.Id,new Dictionary<string,string>{{"Nova.Intro",en}},new Dictionary<string,string>{{"Nova.Intro",zh}});
        Check(all.Sve!=null,"pack detection");all.DisableShared();
        Check(all.Sve==null,"partial scan");
        const string shared="These flowers grow in the winter.";
        box.isQuestion=false;box.responses=null;Line(shared);
        foreach(bool otherMod in new[]{true,false}){
            var collision=new ModTextIndex();
            collision.Add(SveDialogue.Id,new Dictionary<string,string>{{"a",shared}},new Dictionary<string,string>{{"a","冬天开花。"}});
            collision.Add(otherMod?"Other":SveDialogue.Id,new Dictionary<string,string>{{"b",otherMod?shared:shared+"$h"}},
                new Dictionary<string,string>{{"b","冬天生长。"}});
            Check(collision.Sve!.Resolve(shared,box,Param,collision)==null,"shared ambiguity");
        }
        Console.WriteLine("SVE dialogue: pages, slots, responses, conditional branches, speaker and collision checks OK.");
        if(Environment.GetEnvironmentVariable("DEWWORDS_MOD_SAMPLES") is string root&&File.Exists(Path.Combine(root,"sve.jsonl")))
            Replay(root);
    }

    private static void Replay(string root)
    {
        var en=new Dictionary<string,string>();
        foreach(string line in File.ReadLines(Path.Combine(root,"sve.jsonl"))){
            using var row=JsonDocument.Parse(line);
            en.Add(row.RootElement.GetProperty("key").GetString()!,row.RootElement.GetProperty("en").GetString()!);
        }
        var notes=File.ReadAllLines(Notes);
        var zh=new Dictionary<string,string>();
        SveDialogue.Supplement(notes,en,zh);
        Check(zh.Count==notes.Length&&zh.Count>0,"stale or duplicate notes");
        var time=Stopwatch.StartNew();
        var index=ModTranslations.Load(new DirectoryInfo(root),new HashSet<string>{SveDialogue.Id},default,Notes);
        time.Stop();
        Check(index.Sve!=null,"failed to load SVE directory");
        var table=new SveDialogue();
        table.LinkChoices(en,zh);
        foreach(var (key,value) in zh)table.Add(key,en[key],value);
        var font=new Artwork("src/assets/type.bin",out _);
        string installed=Path.Combine(root,"StardewValleyExpanded","i18n","zh.json");
        if(File.Exists(installed))Installed(installed,en,font);
        int fields=0,hits=0,lines=0,matched=0,choices=0,variables=0,independent=0,unscoped=0;
        var hints=new List<string>();
        string Show(string s,bool target)=>MenuTranslation.Key(Regex.Replace(s,@"\$(?:[hslauk]|\d+)","")
            .Replace("@","June").Replace("{{FarmName}}","Green Hill").Replace("%farm","Green Hill")
            .Replace("%pet","Spot").Replace("%kid1","Bo").Replace("%kid2","May")
            .Replace("%time",target?"下午3:10":"3:10 pm").Replace("%year","3"));
        foreach(var (key,meaning) in zh){
            string[] a=en[key].Split('#','|'),b=meaning.Split('#','|');
            if(key=="Linus.Event2.05"){
                var box=Empty<DialogueBox>();
                var d=box.characterDialogue=Empty<Dialogue>();
                var npc=d.speaker=Empty<NPC>();
                typeof(Character).GetField("name")!.SetValue(npc,new Netcode.NetString("Linus"));
                a=en[key][4..^1].Split('_');b=meaning[4..^1].Split('_');
                d.dialogues=new(){new DialogueLine(a[0],()=>throw new Exception("action"))};
                box.isQuestion=true;box.responses=new Response[a.Length/2];
                for(int i=1;i<a.Length;i+=2)box.responses[i/2]=new Response("quickResponse"+i,a[i]);
                for(int i=0;i<a.Length;i++){
                    Check(font.CanDisplay(Show(b[i],true)),"quick glyph");
                    if(i!=0&&i%2==0)continue;
                    Check(table.Resolve(a[i],box,Param)==b[i],"quick response "+i);
                    if(i!=0)choices++;
                    lines++;matched++;
                }
                fields++;hits++;continue;
            }
            Check(a.Length==b.Length,key);
            int n=0,ok=0;
            for(int i=0;i<a.Length;i++){
                if(a[i].StartsWith('$')||a[i].Length==0)continue;
                string? response=i>0&&a[i-1].StartsWith("$r ")?a[i-1].Split(' ',StringSplitOptions.RemoveEmptyEntries)[3]:null;
                if(key=="Wizard.8hearts.15")response="wizard_event3";
                if(key=="Wizard.8hearts.16")response="wizard_event4";
                string shown=Show(a[i],false),expected=Show(b[i],true);
                if(!ModTextIndex.HasHan(expected))continue;
                Check(font.CanDisplay(expected),"missing glyph "+key);
                n++;
                if(table.Find(shown,null,response,Param)==expected)independent++;
                if(response==null&&table.Find(shown,null,null,Param)==expected)unscoped++;
                string? found=table.Find(shown,key.Split('.')[0],response,Param);
                if(found==null){if(hints.Count<8)hints.Add(key);continue;}
                Check(found==expected,"wrong segment "+key);
                if(response!=null)choices++;
                if(a[i].Contains('@')||a[i].Contains('%')||a[i].Contains('{'))variables++;
                ok++;
            }
            if(n==0)continue;
            fields++;if(n==ok)hits++;lines+=n;matched+=ok;
        }
        string first=notes[0].Split('\t')[0];
        zh.Clear();zh[first]="本地译文";
        SveDialogue.Supplement(notes,en,zh);Check(zh[first]=="本地译文","local priority");
        zh.Clear();en[first]+="!";SveDialogue.Supplement(notes,en,zh);Check(!zh.ContainsKey(first),"revision mismatch");
        Console.WriteLine($"SVE notes: {notes.Length} of {en.Count} keys, replay with key prefix as speaker {hits}/{fields}, segments {matched}/{lines}, without actor or response ID {unscoped}, needs only response ID {independent-unscoped}, actor/quick {lines-independent}, answers {choices}, dynamic {variables}. Load {time.Elapsed.TotalMilliseconds:F2} ms. Unmatched keys: {string.Join(", ",hints)}");
        Check(hits==fields&&fields>0&&choices>0&&variables>0,"incomplete notes replay");
        // Stress a fully populated pack without distributing it or counting
        // synthetic pairs as translations. Keep scripts and original slots.
        zh.Clear();
        foreach(var (key,english) in en)zh[key]=Regex.Replace(english,@"(^|[#|])(?!\$|[#|]|$)","$1例");
        zh["probe"]="@，%farm今天怎么样？";en["probe"]="Hello @, how is %farm today?$0";
        time.Restart();
        var stress=new ModTextIndex();
        stress.Add(SveDialogue.Id,en,zh);
        time.Stop();
        double load=time.Elapsed.TotalMilliseconds;
        const string probe="Hello June, how is Green Hill today?";
        var ready=stress.Sve!;
        Check(ready.Find(probe,null,null,Param)=="June，Green Hill今天怎么样？","full index capacity");
        long start=GC.GetAllocatedBytesForCurrentThread();
        time.Restart();
        for(int i=0;i<2000;i++){
            ready.Find(probe,null,null,Param);
            ready.Find("Not a line in either language.",null,null,Param);
        }
        time.Stop();
        long bytes=GC.GetAllocatedBytesForCurrentThread()-start;
        Console.WriteLine($"Synthetic SVE pairs: index {load:F2} ms. Alternating hits/misses: {time.Elapsed.TotalMilliseconds/4000:F5} ms, {bytes/4000} B/request.");
    }

    // Optional local translation-pack audit. Exclude the bundled study notes,
    // use literal sample names, and count actor-dependent matches separately.
    private static void Installed(string path,Dictionary<string,string> en,Artwork font)
    {
        using var data=JsonDocument.Parse(File.ReadAllBytes(path).AsMemory().Slice(
            File.ReadAllBytes(path).AsSpan().StartsWith(new byte[]{239,187,191})?3:0),
            new JsonDocumentOptions{AllowTrailingCommas=true,CommentHandling=JsonCommentHandling.Skip});
        var zh=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(var pair in data.RootElement.EnumerateObject())zh[pair.Name]=pair.Value.GetString()!;
        var table=new ModTextIndex();
        var time=Stopwatch.StartNew();
        table.Add(SveDialogue.Id,en,zh);
        time.Stop();
        var sve=table.Sve!;
        int paired=0,han=0,entries=0,full=0,partial=0,lines=0,hits=0,actor=0,answers=0,options=0,missing=0;
        string[] Parts(string text,bool variants){
            text=text.Replace("#$b$","#$b#").Replace("#$b##$b#","#$b#");
            return (variants?text.Replace('^','#'):text).Split('#','|');
        }
        string Render(string s,bool chinese){
            s=Regex.Replace(s,@"\$(?:[0-9]+|[hslauk])|\[(?:[0-9 ]+|FlashShifter\.StardewValleyExpandedCP_\w+)\]","");
            s=s.Replace("\u200b","").Replace("%noturn","").Replace("%fork","");
            if(s.Length>1&&s[0]=='%'&&s[1] is not (>= 'a' and <= 'z'))s=s[1..];
            return MenuTranslation.Key(s.Replace("@","June").Replace("%farm","Green Hill").Replace("%year","3")
                .Replace("%pet","Spot").Replace("%kid1","Bo").Replace("%kid2","May").Replace("%time",chinese?"下午3:10":"3:10 pm"));
        }
        foreach(var (key,text) in en){
            if(!zh.TryGetValue(key,out string? meaning))continue;
            paired++;
            if(ModTextIndex.HasHan(meaning))han++;
            if(key.StartsWith("Mail.")||!text.Contains('$')&&!text.Contains('@')&&!sve.IsChoice(key))continue;
            entries++;
            bool variants=!key.StartsWith("String.")&&!key.StartsWith("DarkShrine.")&&text.IndexOf('^')>0&&text.IndexOf('^')==text.LastIndexOf('^');
            var a=Parts(text,variants);var b=Parts(meaning,variants);
            if(a.Length!=b.Length)continue;
            int count=0,ok=0;
            for(int i=0;i<a.Length;i++){
                if(a[i].TrimStart().StartsWith('$'))continue;
                string shown=Render(a[i],false),expected=Render(b[i],true);
                if(!Regex.IsMatch(shown,"[A-Za-z]"))continue;
                string? id=i>0&&a[i-1].StartsWith("$r ")?a[i-1].Split(' ',StringSplitOptions.RemoveEmptyEntries)[3]:null;
                if(key=="Wizard.8hearts.15")id="wizard_event3";
                if(key=="Wizard.8hearts.16")id="wizard_event4";
                if(id!=null)options++;
                lines++;count++;
                string? common=table.Find(shown,null,out bool conflict);
                if(conflict)continue;
                string? match=sve.Find(shown,null,id,Param,common);
                if(match==null){
                    match=sve.Find(shown,key.Split('.')[0],id,Param,common);
                    if(match==null)continue;
                    if(match==expected&&font.CanDisplay(match))actor++;
                }
                if(!font.CanDisplay(match)){missing++;continue;}
                if(match!=expected)continue;
                if(id!=null)answers++;
                hits++;ok++;
            }
            if(count>0&&ok==count)full++;
            else if(ok>0)partial++;
        }
        Console.WriteLine($"Installed SVE: {paired} paired, {han} Han. $ or @ or linked choice excluding Mail: {entries} entries, {full} full, {partial} partial; {hits}/{lines} exact segments ({actor} require simulated actor), {answers}/{options} answers, {missing} glyph failures. Index {time.Elapsed.TotalMilliseconds:F2} ms.");
        Check(hits>0&&missing==0,"installed language or glyph regression");
        if(paired==11317&&han==11205)Check(hits>=12658&&answers==211,"1.15.11 dialogue regression");
    }
}
