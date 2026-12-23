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
                box.responses=Array.Empty<Response>();
                Require(translator.Resolve(en[i],box)==null,"hidden option");
                responses++;
            }
        }
        Require(gifts>0&&engaged>0&&responses>0&&!ran,"coverage and no dialogue actions");
        Console.WriteLine($"NPC matching: {gifts} gifts, {engaged} engagement lines, {responses} responses and negative cases OK.");
    }
}
