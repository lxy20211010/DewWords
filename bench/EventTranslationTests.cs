using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using DewWords;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;

// Supply only the state visible to the translator. Never construct or run an Event.
internal static class EventTranslationTests
{
    private sealed class Services:IServiceProvider { public object? GetService(Type type)=>null; }
    private static T Empty<T>()=>(T)FormatterServices.GetUninitializedObject(typeof(T));

    public static void Run(string gameDir)
    {
        using var content=new LocalizedContentManager(new Services(),Path.GetFullPath(Path.Combine(gameDir,"Content")));
        var previous=Game1.content;
        var oldGame=Game1.game1;
        try{
            Game1.content=content;
            Game1.game1=Empty<Game1>();
            Check();
        }finally{Game1.game1=oldGame;Game1.content=previous;}
    }

    private static void Check()
    {
        var tr=new MenuTranslation();
        var map=Game1.game1.instanceGameLocation=Empty<GameLocation>();
        var box=Empty<DialogueBox>();
        var scene=map.currentEvent=Empty<Event>();
        int count=0;
        bool invoked=false;
        string Plain(string s)=>Regex.Replace(s.Trim(),@"\$(?:[hslauk]|\d+)$","").Trim();
        void Expect(string en,string? zh,string? name=null,string? reference=null)
        {
            en=Plain(en);
            int position=scene.CurrentCommand;
            box.characterDialogue=null;
            if(name!=null){
                var d=box.characterDialogue=Empty<Dialogue>();
                d.speaker=Empty<NPC>();
                typeof(Character).GetField("name")!.SetValue(d.speaker,new Netcode.NetString(name));
                typeof(Dialogue).GetField("TranslationKey")!.SetValue(d,reference);
                d.dialogues=new(){new DialogueLine(en,()=>invoked=true)};
            }
            if(tr.Resolve(en.Replace(' ','\n'),box)!=(zh==null?null:Plain(zh))||invoked||position!=scene.CurrentCommand)
                throw new Exception("Event translation case "+(count+1));
            count++;
        }
        void Script(string location,string id,int command,int choice=0)
        {
            scene.fromAssetName=@"Data\Events\"+location;
            var pair=new OfficialText("Data/Events/"+location);
            string field=pair.English.ContainsKey(id)?id:pair.English.Keys.First(k=>k.StartsWith(id+"/",StringComparison.Ordinal));
            scene.id=id.Split('/')[0];
            scene.CurrentCommand=command-1;
            static string[] Commands(string script)=>ArgUtility.SplitQuoteAware(script,'/',
                StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries,true);
            scene.eventCommands=Commands(pair.English[field]);
            var a=ArgUtility.SplitBySpaceQuoteAware(scene.GetCurrentCommand());
            var b=ArgUtility.SplitBySpaceQuoteAware(Commands(pair.Chinese[field])[command-1]);
            if(a[0]=="message")Expect(a[1],b[1]);
            else Expect(a[2].Split('~')[choice],b[2].Split('~')[choice],a[1]);
        }
        Script("Beach","13",37);
        Script("Beach","733330",41);
        Script("Beach","733330",61,1);
        Script("AnimalShop","92",35);
        Script("Farm","992559/t 600 1130/n clothFound/o Emily",15);
        Script("Town","611173/Hn pamHouseUpgrade",17);
        Script("Town","611173/Hn pamHouseUpgrade/o Penny",17);
        tr.Clear();
        var festival=new OfficialText("Data/Festivals/fall16");
        scene.isFestival=true;scene.id="festival_fall16";
        const string refKey=@"Data\Festivals\fall16:Abigail_spouse";
        string line=festival.English["Abigail_spouse"],target=festival.Chinese["Abigail_spouse"];
        Expect(line,target,"Abigail",refKey);
        Expect(line,target,"Abigail");
        scene.id="festival_fall27";
        Expect(line,null,"Abigail",refKey);
        var eve=new OfficialText("Data/Festivals/fall27");
        var lex=new Lexicon("src/assets/lex.bin");
        var font=new EnglishMetrics(StardewValley.BellsAndWhistles.SpriteText.FontPixelZoom);
        foreach(string actor in new[]{"Clint","Emily","Penny"}){
            string source=eve.English[actor];
            Expect(source,eve.Chinese[actor],actor,"Data/Festivals/fall27:"+actor);
            var page=new Page(Plain(source),0,0,720,font,lex);
            for(int i=0;i<page.Marks.Count;){
                var entry=page.Lookup(i);
                if(entry.Meaning=="暂未收录")throw new Exception($"Missing festival word for {actor}: {entry.Head}");
                i=entry.Last+1;
            }
        }
        scene=map.currentEvent=Empty<Event>();
        scene.id="MovieTheaterScreening";
        var film=new OfficialText("Strings/Movies");
        const string shot="BraveLittleSapling_Scene1";
        Expect(film.English[shot],film.Chinese[shot]);
        map.currentEvent=null;
        Expect(film.English[shot],null);
        var reaction=new OfficialText("Strings/MovieReactions");
        const string before="Penny_*_BeforeMovie";
        Game1.game1.instanceGameLocation=Empty<MovieTheater>();
        Expect(reaction.English[before],reaction.Chinese[before],"Penny");
        Expect(reaction.English[before],null,"Clint");
        Expect(reaction.English["Linus_dislike_BeforeMovie"],null,"Linus");
        Console.WriteLine($"Event commands, festival keys and movie dialogue: {count} OK.");
    }
}
