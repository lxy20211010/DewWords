using System;
using System.IO;
using System.Runtime.Serialization;
using DewWords;
using StardewValley;
using StardewValley.Menus;

internal static class NpcTranslationTests
{
    private sealed class EmptyServices:IServiceProvider{public object? GetService(Type type)=>null;}
    private static T Empty<T>()=>(T)FormatterServices.GetUninitializedObject(typeof(T));

    public static void Run(string gameDir)
    {
        var previous=Game1.content;
        using var content=new LocalizedContentManager(new EmptyServices(),Path.GetFullPath(Path.Combine(gameDir,"Content")));
        try{
            Game1.content=content;
            Check();
        }finally{Game1.content=previous;}
    }

    private static void Check()
    {
        var translator=new MenuTranslation();
        var box=Empty<DialogueBox>();
        var d=Empty<Dialogue>();
        var npc=Empty<NPC>();
        box.characterDialogue=d;
        d.speaker=npc;
        bool ran=false;
        void SetKey(string? source)=>typeof(Dialogue).GetField("TranslationKey")!.SetValue(d,source);
        void Speaker(string name)=>typeof(Character).GetField("name")!.SetValue(npc,new Netcode.NetString(name));
        void Line(string text)=>d.dialogues=new(){new DialogueLine(text,()=>ran=true)};
        void Require(bool ok,string name){if(!ok)throw new Exception("NPC translation: "+name);}
        static bool Plain(string text)=>text.Length>8&&text.IndexOfAny("@$%{}[]^¦#|".ToCharArray())<0;

        // Choose unmarked text from the installed files, without copying NPC speech into the tests.
        int gifts=0,engaged=0,responses=0;
        var pair=new OfficialText("Data/NPCGiftTastes");
        foreach(var (name,value) in pair.English){
            if(name.StartsWith("Universal_",StringComparison.Ordinal))continue;
            var en=value.Split('/');var zh=pair.Chinese[name].Split('/');
            for(int i=0;i<=8;i+=2){
                string text=en[i].Trim();
                if(!Plain(text)||!Plain(zh[i])||translator.Resolve(text,null)!=null)continue;
                Speaker(name);
                Line(text);
                Require(translator.Resolve(text,box)==zh[i].Trim(),"gift "+name);
                Line(text+"!");
                Require(translator.Resolve(text,box)==null,"not current line");
                Line(text);
                Speaker("UnknownNpc");
                Require(translator.Resolve(text,box)==null,"other speaker");
                Speaker(name);
                SetKey("Characters/Dialogue/Abigail:Missing");
                Require(translator.Resolve(text,box)==null,"explicit unrelated key");
                SetKey(null);
                gifts++;
                break;
            }
        }
        pair=new OfficialText("Data/EngagementDialogue");
        foreach(var (id,value) in pair.English){
            var en=value.Split('#','|');var zh=pair.Chinese[id].Split('#','|');
            for(int i=0;i<en.Length;i++){
                if(!Plain(en[i])||!Plain(zh[i]))continue;
                SetKey(@"Data\EngagementDialogue:"+id);
                Line(en[i]);
                Require(translator.Resolve(en[i],box)==zh[i].Trim(),"engagement "+id);
                engaged++;
                break;
            }
        }
        // Recreate visible, already substituted messages from the installed files.
        // Robin uses lower-case display names and slot 1 for upgrade targets.
        int buildings=0;
        pair=new OfficialText("Data/ExtraDialogue");
        var names=new OfficialText("Strings/Buildings");
        static string Display(string s)=>s.Replace("$h","").Trim();
        Speaker("Robin");
        foreach(var (id,pattern) in pair.English){
            if(!pattern.Contains('{')||!id.StartsWith("Robin_",StringComparison.Ordinal)&&
                !id.StartsWith("Farm_RobinWorking",StringComparison.Ordinal))continue;
            SetKey(@"Data\ExtraDialogue:"+id);
            foreach(var (field,name) in names.English){
                if(!field.EndsWith("_Name",StringComparison.Ordinal))continue;
                string en=name.ToLowerInvariant(),zh=names.Chinese[field];
                bool upgrade=id.StartsWith("Robin_Upgrade",StringComparison.Ordinal);
                string line=Display(string.Format(pattern,en,upgrade?en:"3"));
                string expected=Display(string.Format(pair.Chinese[id],zh,upgrade?zh:"3"));
                Line(line.Replace(' ','\n'));
                Require(translator.Resolve(line,box)==expected,"building "+id+" "+field);
                buildings++;
            }
        }
        Require(buildings>0,"construction coverage");
        SetKey("Data/ExtraDialogue:Robin_Instant");
        string cabin=Display(pair.English["Robin_Instant"]);
        foreach(string unknown in new[]{"Unlisted building","{0}","$h"}){
            Line(string.Format(cabin,unknown));
            Require(translator.Dialogue.Resolve(box)==null,"unknown building");
        }
        Line(string.Format(cabin,"cabin")+"!");
        Require(translator.Dialogue.Resolve(box)==null,"edited construction message");
        var tools=new OfficialText("Strings/Tools");
        SetKey("Data/ExtraDialogue:Clint_StillWorking");
        Line(string.Format(pair.English["Clint_StillWorking"],tools.English["Axe_Copper_Name"]));
        Require(translator.Dialogue.Resolve(box)==string.Format(pair.Chinese["Clint_StillWorking"],tools.Chinese["Axe_Copper_Name"]),"tool argument");
        static string? Fill(string pattern,string zh,string line)=>Translation.Fill(pattern,zh,line,"test",(_,_,arg)=>arg);
        Require(Fill("{1} of {0}","{0} 的 {1}","2 of 3")=="3 的 2","reordered placeholders");
        Require(Fill("{1} / {1}","{1}","3 / 3")=="3","repeated argument");
        Require(Fill("{1} / {1}","{1}","2 / 3")==null,"inconsistent argument");
        Require(Fill("Hello {0}","你好{1}","Hello Sky")==null,"missing argument");
        Require(Fill("Hello {0}","你好{0}","Hello @")==null,"unresolved player token");
        Require(Fill("Hello {0}{1}","你好{0}{1}","Hello Sky")==null,"ambiguous boundary");

        // The two pages on a $y prompt use context-specific answers. The
        // subsequent NPC dialogue has no resource key, even in vanilla.
        const string jas="Characters/Dialogue/Jas",fairy="cropMatured_595";
        pair=new OfficialText(jas);
        static string[] Fields(string text)=>text[4..^1].Split('_');
        var question=Fields(pair.English[fairy]);var answers=Fields(pair.Chinese[fairy]);
        Speaker("Jas");
        SetKey(jas+":"+fairy);
        box.isQuestion=true;
        Line(question[0]);
        box.responses=new[]{new Response("quickResponse1","\n"+question[1]+" "),new Response("quickResponse3",question[3])};
        Require(translator.Resolve(question[0].Replace(' ','\n'),box)==answers[0],"quick question");
        Require(translator.Resolve(question[1],box)==answers[1]&&translator.Resolve(question[3],box)==answers[3],"localized choices");
        Require(translator.Resolve(Display(question[2]),box)==null,"hidden reply");
        Line(question[0]+"!");
        Require(translator.Resolve(question[1],box)!=answers[1],"changed question");
        Line(question[0]);
        Array.Reverse(box.responses);
        Require(translator.Resolve(question[1],box)!=answers[1],"changed response order");
        SetKey(null);
        box.isQuestion=false;
        for(int i=2;i<question.Length;i+=2){
            string reply=Display(question[i]).Replace("$s","");
            Line(reply);
            Require(translator.Resolve(reply,box)==Display(answers[i]).Replace("$s",""),"selected quick reply");
            Speaker("Abigail");
            Require(translator.Resolve(reply,box)==null,"wrong quick reply speaker");
            Speaker("Jas");
        }

        // The selected answer's key is gone. Several branches can share the same reply.
        const string repeated="$y 'Ready?_A_Later._B_Ready now._C_Ready now._D_Tomorrow.'";
        const string agreed="$y '准备好了吗？_甲_等会儿。_乙_准备好了。_丙_准备好了。_丁_明天。'";
        Line("Ready now.");
        Require(MenuTranslation.QuickText(repeated,agreed,"Ready now.",box)=="准备好了。","matching duplicate replies");
        Require(MenuTranslation.QuickText(repeated,agreed.Replace("丙_准备好了","丙_现在出发"),"Ready now.",box)==null,
            "conflicting duplicate replies");

        const string asset="Characters/Dialogue/Abigail";
        pair=new OfficialText(asset);
        box.isQuestion=true;
        Line("[question]");
        foreach(var (id,value) in pair.English){
            if(!value.Contains("$r ",StringComparison.Ordinal))continue;
            var en=value.Split('#','|');var zh=pair.Chinese[id].Split('#','|');
            for(int i=1;i<en.Length;i++){
                if(!en[i-1].StartsWith("$r ",StringComparison.Ordinal)||!Plain(en[i])||translator.Resolve(en[i],null)!=null)continue;
                string response=en[i-1].Split(' ',StringSplitOptions.RemoveEmptyEntries)[3];
                SetKey(asset+":"+id);
                box.responses=new[]{new Response(response,en[i])};
                Require(translator.Resolve(en[i],box)==zh[i].Trim(),"answer "+id);
                box.responses=new[]{new Response("not-this-option",en[i])};
                Require(translator.Resolve(en[i],box)==null,"wrong response key");
                box.responses=new[]{new Response("not-this-option",en[i]),new Response(response,en[i])};
                Require(translator.Resolve(en[i],box)==null,"first visible key for duplicate choices");
                box.responses=Array.Empty<Response>();
                Require(translator.Resolve(en[i],box)==null,"hidden option");
                responses++;
            }
        }
        Require(gifts>0&&engaged>0&&responses>0&&!ran,"coverage and no dialogue actions");
        Console.WriteLine($"NPC matching: {gifts} gifts, {engaged} engagement lines, {responses} responses, {buildings} building combinations and negative cases OK.");
    }
}
