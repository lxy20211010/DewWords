using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework.Content;
using StardewValley;
using StardewValley.Menus;
using DewWords;

// Isolated console harness. No game save, event handling or shipping dialogue data.
internal static class TranslationTests
{
    private sealed class EmptyServices : IServiceProvider { public object? GetService(Type type)=>null; }
    private static T Empty<T>()=>(T)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(T));
    private static void Require(bool ok,string test){if(!ok)throw new Exception("Translation: "+test);}

    public static void Run(string gameDir)
    {
        using var content=new LocalizedContentManager(new EmptyServices(),Path.GetFullPath(Path.Combine(gameDir,"Content")));
        var previous=Game1.content;
        var previousGame=Game1.game1;
        var player=typeof(Game1).GetField("_player",BindingFlags.Static|BindingFlags.NonPublic)!;
        var oldPlayer=player.GetValue(null);
        var oldLanguage=LocalizedContentManager.CurrentLanguageCode;
        var farmer=Empty<Farmer>();
        typeof(Farmer).GetField("netGender")!.SetValue(farmer,new Netcode.NetEnum<Gender>(Gender.Male));
        typeof(Character).GetField("name")!.SetValue(farmer,new Netcode.NetString("Sky"));
        try{
            Game1.content=content;
            Game1.game1=Empty<Game1>();
            player.SetValue(null,farmer);
            Check.ReaderTests();
            var d=Empty<Dialogue>();
            void SetKey(string key)=>typeof(Dialogue).GetField("TranslationKey")!.SetValue(d,key);
            var box=Empty<DialogueBox>();
            box.characterDialogue=d;
            var resolver=new Translation();
            Require(resolver.Resolve(box)==null,"no key");
            string? Match(string src,string dest,string line)=>Translation.Match(src,dest,line,d);
            Require(Match("Good morning!$h#$e#Try fishing.","早上好！$h#$e#试试钓鱼。","Good morning!{")=="早上好！","emotion and end");
            Require(Match("Line one.#$b#Line two.","第一段。#$b#第二段。","Line two.")=="第二段。","next line");
            Require(Match("$c 0.5#East.|West.","$c 0.5#东边。|西边。","West.")=="西边。","branch");
            Require(Match("Summer.||Fall.","夏天。||秋天。","Fall.")=="秋天。","weekly");
            Require(Match("Hi, @!","你好，@！","Hi, Sky!")=="你好，Sky！","player");
            Require(Match("Sir.^Ma'am.","先生。^女士。","Sir.")=="先生。","male");
            farmer.Gender=Gender.Female;
            Require(Match("Sir.^Ma'am.","先生。^女士。","Ma'am.")=="女士。","female");
            Require(Match("Here.[123]$12","给你。[123]$12","Here.")=="给你。","gift and portrait are text only");
            Require(Match("Same.|Same.","甲。|乙。","Same.")==null,"ambiguous");
            Require(Match("Both.","甲。|乙。","Both.")==null,"different structure");
            Require(Match("Given.","给你{0}。","Given.")==null,"unresolved substitution");
            Require(Match("Town.","镇上。","Farm.")==null,"changed line");
            Require(Match("$r 1 0 yes#Yes.","$r 1 0 yes#是。","Yes.")==null,"answer");
            // Pick actual unmarked lines from the local dictionaries, without saving any text.
            using var loader=new ContentManager(content.ServiceProvider,content.RootDirectory);
            int tested=0;bool sideEffect=false;
            // Compare both fallback and character-specific reactions against the installed files.
            void Reaction(string asset,string id){
                string Read(string path){
                    string line=loader.Load<Dictionary<string,string>>(path)[id];
                    return line[..line.LastIndexOf('$')].Trim();
                }
                string english=Read(asset);
                string chinese=Read(asset+".zh-CN");
                SetKey(asset+":"+id);
                d.dialogues=new(){new DialogueLine(english,()=>sideEffect=true)};
                Require(resolver.Resolve(box)==chinese,"trash reaction "+id);
                d.dialogues=new(){new DialogueLine(english+"!",()=>sideEffect=true)};
                Require(resolver.Resolve(box)==null,"reject edited reaction "+id);
            }
            foreach(var id in new[]{"Town_DumpsterDiveComment_Adult","Town_DumpsterDiveComment_Teen","Town_DumpsterDiveComment_Child","JoshHouse_Alex_Trash","SamHouse_Sam_Trash"})
                Reaction(@"Data\ExtraDialogue",id);
            Reaction(@"Characters\Dialogue\Linus","DumpsterDiveComment");
            const string museum="Gunther_NothingToDonate";
            SetKey(@"Data\ExtraDialogue:"+museum);
            var prompt=loader.Load<Dictionary<string,string>>(@"Data\ExtraDialogue")[museum];
            var reply=loader.Load<Dictionary<string,string>>(@"Data\ExtraDialogue.zh-CN")[museum];
            d.dialogues=new(){new DialogueLine(prompt.Replace(" ","\n"),()=>sideEffect=true)};
            Require(resolver.Resolve(box)==reply.Trim(),"museum wrapped prompt");
            foreach(var path in new[]{@"Characters\Dialogue\Pierre",@"Characters\Dialogue\Abigail",@"Data\ExtraDialogue",@"Characters\Dialogue\Pierre"}){
                var en=loader.Load<Dictionary<string,string>>(path);
                var zh=loader.Load<Dictionary<string,string>>(path+".zh-CN");
                foreach(var (key,line) in en){
                    const string controls="^¦#$%@[]{}|";
                    if(line.Length<8||line.Any(controls.Contains)||!zh.TryGetValue(key,out var target)||
                       target.Any(controls.Contains)||!target.Any(ch=>ch>='\u3400'&&ch<='\u9fff'))continue;
                    SetKey(path+":"+key);
                    d.dialogues=new(){new DialogueLine(line,()=>sideEffect=true)};
                    box.characterDialoguesBrokenUp=new();box.characterDialoguesBrokenUp.Push(line[..4]);
                    Require(resolver.Resolve(box)==target.Trim(),"real dialogue pair "+path);
                    Require(resolver.Resolve(box)==target.Trim(),"cached pair");
                    tested++;
                }
            }
            Require(tested>5&&!sideEffect&&d.currentDialogueIndex==0,"read-only lookup");
            long before=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<20000;i++)resolver.Resolve(box);
            long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
            Require(allocated==0,$"cache allocated {allocated} bytes across 20000 reads");
            resolver.Clear();
            Require(resolver.Resolve(box)!=null,"reload after clear");
            SetKey(@"Characters\Dialogue\..\outside:test");
            Require(resolver.Resolve(box)==null,"unsafe asset path");
            SetKey(@"Characters\Dialogue\Nonexistent-DewWords:test");
            Require(resolver.Resolve(box)==null,"missing file");
            Require(LocalizedContentManager.CurrentLanguageCode==oldLanguage,"game language");
            Console.WriteLine($"Translation: {tested} unmarked local lines, branch and placeholder checks, 20k cached reads {allocated} bytes.");
        }
        finally{
            Game1.content=previous;
            Game1.game1=previousGame;
            player.SetValue(null,oldPlayer);
        }
    }
}
