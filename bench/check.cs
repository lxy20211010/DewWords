using System;
using System.Reflection;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using System.Text.Json;
using System.Runtime.Loader;
using System.Runtime.InteropServices;
using DewWords;

sealed partial class Check : IBlit
{
    public List<int[]> Cmd=new();
    public void Draw(int sx,int sy,int sw,int sh,int x,int y,int w,int h,int rgb)=>Cmd.Add(new[]{sx,sy,sw,sh,x,y,w,h,rgb});
    sealed class Count:IBlit{
      public long N;public void Draw(int sx,int sy,int sw,int sh,int x,int y,int w,int h,int rgb){N+=w+rgb;}
    }
    static void CheckThat(bool valid,string why){if(!valid)throw new Exception(why);}
    static void Main(string[] args){
        string g=args[0];
        AssemblyLoadContext.Default.Resolving+=(c,id)=>{
            foreach(string dir in new[]{g,Path.Combine(g,"smapi-internal"),@"sdk",@"sdk\smapi-internal",@"src"}){
                var loc=Path.GetFullPath(Path.Combine(dir,id.Name+".dll"));
                if(File.Exists(loc))return c.LoadFromAssemblyPath(loc);
            }
            return null;
        };
        if(args.Contains("macvoice")){MacVoiceTests.Listen();return;}
        if(args.Contains("voice")){Record();return;}
        Run();
        ContextTests.Run(args.Length>1?args[1]:null);
        try{TestGame(g);}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}
    }
    static void TestGame(string g){
        var mod=Assembly.LoadFrom(Path.GetFullPath("src/DewWords.dll")).GetType("DewWords.ModEntry")!;
        Console.WriteLine("DLL base: "+mod.BaseType);
        var metric=new EnglishMetrics(StardewValley.BellsAndWhistles.SpriteText.FontPixelZoom);
        Console.WriteLine("Game font step A "+metric.Step("Ax",0)+" height "+metric.Height);
        var lex=new Lexicon("src/assets/lex.bin");
        int n=0;
        foreach(int width in new[]{420,740,1100,1300}){
            var page=new Page(Sample.Practice,142,200,width,metric,lex);
            foreach(var m in page.Marks){
                CheckThat(page.Hit(m.Box.X+3,m.Box.Y+12,int.MaxValue)>=0,"native hit");n++;
            }
            Console.WriteLine("native "+width+" marks "+page.Marks.Count+" rows "+page.Marks.Select(m=>m.Box.Y).Distinct().Count());
        }
        Console.WriteLine("game metric hit tests: "+n);
        Integration(g);
        TestSMAPI();
        StudyBindingTests();
        LexTests.Run();
        ModTextTests.Run();
        ModTranslationTests.Run();
        LookupTemplateTests.Run();
        SveDialogueTests.Run();
        PronunciationTests.Run();
        TranslationTests.Run(g);
        MenuTimeTests.Run(g);
        LevelTranslationTests.Run(g);
        ItemTranslationTests.Run(g);
        TaskTranslationTests.Run(g);
        NpcTranslationTests.Run(g);
        EventTranslationTests.Run(g);
        PickupTests.Run(g);
        V3Tests.Run();
        BubbleTests.Run();
        RecordTests();
        FavoritesTests.Run();
        FavoriteSentenceTests.Run();
        FavoriteViewTests.Run(new Artwork("src/assets/type.bin",out _));
        UpgradeTests();
        SpeechGainTests();
        BackgroundMixTests(g);
        SpeechStateTests();
        MacVoiceTests.Run();
        MacSayTests.Run();
        PlacementTests();
        CaptureTests();
        QuestTranslationTests.Run(g);
    }
    static void Integration(string game)
    {
        // Create in-memory objects from the installed game's real types, without opening a save.
        static T Empty<T>() => (T)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(T));
        StardewValley.Game1.game1=Empty<StardewValley.Game1>();
        StardewValley.Game1.options=Empty<StardewValley.Options>();
        StardewValley.Game1.options.showPortraits=true;
        var box=Empty<StardewValley.Menus.DialogueBox>();
        CheckThat(ModEntry.PlainDialogue(box,box)&&!ModEntry.PlainDialogue(null,box),"plain menu guard");
        CheckThat(!ModEntry.PlainDialogue(Empty<StardewValley.Menus.ShopMenu>(),box),"shop guard");
        CheckThat(!ModEntry.PlainDialogue(Empty<StardewValley.Menus.GameMenu>(),box),"inventory guard");
        box.transitioning=true;CheckThat(!ModEntry.PlainDialogue(box,box),"transition guard");box.transitioning=false;
        box.questionFinishPauseTimer=100;CheckThat(!ModEntry.PlainDialogue(box,box),"question answer guard");box.questionFinishPauseTimer=0;
        box.x=80;box.y=500;box.width=1100;box.height=220;
        box.dialogues=new() {Sample.Lines};box.characterIndexInDialogue=Sample.Lines.Length;
        var dllType=Assembly.LoadFrom(Path.GetFullPath("src/DewWords.dll")).GetType("DewWords.ModEntry")!;
        var plugin=Activator.CreateInstance(dllType)!;
        const BindingFlags f=BindingFlags.NonPublic|BindingFlags.Instance;
        Type cls(string name)=>dllType.Assembly.GetType("DewWords."+name)!;
        dllType.GetField("lex",f)!.SetValue(plugin,Activator.CreateInstance(cls("Lexicon"),"src/assets/lex.bin",null,null));
        dllType.GetField("voice",f)!.SetValue(plugin,Activator.CreateInstance(cls("Voice")));
        var map=dllType.GetMethod("MapPage",f)!.CreateDelegate<Action<StardewValley.Menus.DialogueBox>>(plugin);
        object read()=>dllType.GetField("page",f)!.GetValue(plugin)!;
        map(box);
        object original=read();
        CheckThat(original!=null,"page not set");
        for(int j=0;j<60000;j++)map(box);
        long before=GC.GetAllocatedBytesForCurrentThread();
        long start=Stopwatch.GetTimestamp();
        for(int j=0;j<200000;j++)map(box);
        long ticks=Stopwatch.GetTimestamp()-start;
        long alloc=GC.GetAllocatedBytesForCurrentThread()-before;
        Console.WriteLine($"MapPage 200k unchanged {ticks*1000d/Stopwatch.Frequency:F3}ms, {alloc} allocated");
        CheckThat(alloc==0&&ReferenceEquals(original,read()),"unchanged page");
        var selection=dllType.GetField("selection",f)!.GetValue(plugin)!;
        void Arm()=>selection.GetType().GetMethod("Set",f)!.Invoke(selection,new object[]{0});
        bool Held()=>(bool)selection.GetType().GetProperty("Active",f)!.GetValue(selection)!;
        Arm();map(box);CheckThat(Held(),"lost selection on unchanged page");
        box.dialogues[0]="Can you feed the chickens?";map(box);CheckThat(!Held(),"stale selection on next page");
        CheckThat(!ReferenceEquals(original,read()),"not refreshed");
        object next=read();Arm();box.width=720;map(box);CheckThat(!Held(),"stale selection on resized page");
        CheckThat(!ReferenceEquals(next,read()),"resize");
        next=read();box.isQuestion=true;box.heightForQuestions=310;map(box);
        CheckThat(!ReferenceEquals(next,read())&&!ModEntry.PlainDialogue(box,box),"question");
        box.isQuestion=false;
        box.characterDialogue=Empty<StardewValley.Dialogue>();
        box.characterDialoguesBrokenUp=new();
        box.characterDialoguesBrokenUp.Push("Is this your watering can?");
        map(box);next=read();Arm();box.characterDialoguesBrokenUp.Push("These crops are ready.");map(box);
        CheckThat(!Held(),"NPC selection cancel");
        CheckThat(!ReferenceEquals(next,read()),"NPC next page");
        using var loader=new Microsoft.Xna.Framework.Content.ContentManager(
            new Microsoft.Xna.Framework.GameServiceContainer(),Path.Combine(game,"Content"));
        const string asset=@"Characters\Dialogue\Elliott";
        string speech=loader.Load<Dictionary<string,string>>(asset)["summer_Sun4"].Split('$')[0];
        var key=typeof(StardewValley.Dialogue).GetField("TranslationKey")!;
        key.SetValue(box.characterDialogue,asset+":summer_Sun4");
        box.characterDialogue.dialogues=new(){new StardewValley.DialogueLine(speech,()=>throw new Exception("side effect"))};
        box.characterDialoguesBrokenUp.Clear();
        box.characterDialoguesBrokenUp.Push(speech[speech.IndexOf("company",StringComparison.Ordinal)..]);
        string? FirstTip(){
            var first=cls("Page").GetMethod("Lookup")!.Invoke(read(),new object[]{0})!;
            return (string?)first.GetType().GetProperty("Note")!.GetValue(first);
        }
        map(box);
        CheckThat(FirstTip()?.Contains("陪")==true,"compiled mod: exact NPC meaning on a wrapped page");
        next=read();
        before=GC.GetAllocatedBytesForCurrentThread();
        for(int j=0;j<200000;j++)map(box);
        alloc=GC.GetAllocatedBytesForCurrentThread()-before;
        CheckThat(ReferenceEquals(next,read())&&alloc==0,"steady NPC page allocation");
        key.SetValue(box.characterDialogue,asset+":unrelated");
        map(box);
        CheckThat(FirstTip()==null&&!ReferenceEquals(next,read()),"reused UI with changed dialogue key");
        Console.WriteLine($"NPC context integration, page split and key change, unchanged 200k: {alloc} bytes");
        Console.WriteLine("real Game1/DialogueBox + compiled DLL offline integration passed.");
    }
    static void Run(){
        var lex=new Lexicon("src/assets/lex.bin");
        var art=new Artwork("src/assets/type.bin",out uint[] pixels);
        int w=924,h=486;
        var s=new Sample(art,lex,w,h);
        string label="Q 查词  F6 关闭";
        Check c=new();
        s.Show(c,label);
        var main=c.Cmd.ToArray();
        c.Cmd.Clear();
        s.Show(c,"R3 退出查词    F6 关闭");
        var padMain=c.Cmd.ToArray();
        c.Cmd.Clear();
        new TranslationPanel(art,TranslationPanel.Example,w,h,s.Y,true,"RT").Draw(c,art);
        var chinese=c.Cmd.ToArray();
        c.Cmd.Clear();
        new TranslationPanel(art,TranslationPanel.Example,w,h,s.Y,false,"右键").Draw(c,art);
        var chineseKey=c.Cmd.ToArray();
        Directory.CreateDirectory("art");
        File.WriteAllBytes("art/pixels.raw",MemoryMarshal.AsBytes(pixels.AsSpan()).ToArray());
        var sheet=s.Sheet;
        var all=new List<object>();
        for(int i=0;i<sheet.Marks.Count;i++){
            var pos=sheet.Marks[i].Box;
            int active=sheet.Hit(pos.X+1,pos.Y+1,999);
            var entry=sheet.Lookup(active);
            c.Cmd.Clear();
            for(int j=active;j<=entry.Last;j++)Artwork.Underline(c,sheet.Marks[j].Box);
            art.Bubble(c,entry,art.Place(entry,sheet.Anchor(active),w,h,s.Y,"左键"));
            var draw=c.Cmd.ToArray();
            c.Cmd.Clear();
            for(int j=active;j<=entry.Last;j++)Artwork.Underline(c,sheet.Marks[j].Box);
            art.Bubble(c,entry,art.Place(entry,sheet.Anchor(active),w,h,s.Y,"X",true));
            var col=int.MinValue;
            var step=new[]{sheet.StepWord(active,-1,999),sheet.StepWord(active,1,999),
                sheet.StepLine(active,-1,999,ref col,out _),sheet.StepLine(active,1,999,ref col,out _)};
            all.Add(new {pos,entry,active,draw,padDraw=c.Cmd.ToArray(),step});
            CheckThat(!entry.Meaning.Contains("暂未收录"),"missing "+entry.Head);
            foreach(var cmd in c.Cmd.Concat(draw)) CheckThat(cmd[4]>=0&&cmd[4]+cmd[6]<=w&&cmd[5]>=0&&cmd[5]+cmd[7]<=h,"clip");
        }
        File.WriteAllText("art/render.json",JsonSerializer.Serialize(new{w,h,main,padMain,chinese,chineseKey,all,selected=s.DefaultIndex,tw=Artwork.Width,th=art.Height}));
        PadTests(art,s,lex);
        CheckThat(sheet.Hit(0,0,int.MaxValue)==-1,"outside");
        CheckThat(sheet.Hit(sheet.Marks[2].Box.X,sheet.Marks[2].Box.Y,13)==-1,"typewriter");
        CheckThat(sheet.Lookup(2).Head=="drop off","phrase");
        CheckThat(sheet.Hit(sheet.Marks[3].Box.X-3,sheet.Marks[2].Box.Y+4,999)==2,"phrase space");
        CheckThat(sheet.Hit(sheet.Marks[4].Box.X-3,sheet.Marks[4].Box.Y+4,999)==-1,"external gap");
        CheckThat(sheet.Lookup(6).Tag=="abbr.","abbreviation");
        foreach(var test in new[]{("I saw the river.","saw","看见"),("A saw","saw","锯子"),("I’ll help","I’ll","will"),("My pen is mine.","mine","我的"),("Can you go?","Can","能"),("I'll drop it off.","drop it off","送到"),("The watering can","watering can","洒水壶"),("a zoovark","zoovark","暂未收录")}){
            var page=new Page(test.Item1,0,0,920,s,lex);
            int n=page.Marks.FindIndex(m=>m.Start==page.Text.IndexOf(test.Item2,StringComparison.Ordinal));
            CheckThat(n>=0&&page.Lookup(n).Meaning.Contains(test.Item3),test.Item1);
        }
        Console.WriteLine($"Lexicon {lex.Count} entries, atlas {pixels.Length*4} bytes");
        if(File.Exists("formcounts.tsv")){
            int total=0,matched=0;
            foreach(var line in File.ReadLines("formcounts.tsv")){
                total++;
                string term=line.Split('\t')[0];int id=lex.Find(term);
                if(id<0)continue;
                CheckThat(lex.ReadTerms(id).Meaning.Length>0,term);matched++;
            }
            Console.WriteLine($"Local dialogue forms matched {matched} / {total}");
        }
        var l=art.Place(sheet.Lookup(2),sheet.Marks[2].Box,w,h,s.Y,"F7");
        var noop=new Count();long sum=0;
        const int N=200000;
        for(int round=0;round<2;round++){
            var before=GC.GetAllocatedBytesForCurrentThread();long time=Stopwatch.GetTimestamp();
            for(int t=0;t<N;t++){
                sum+=sheet.Hit(t%w,s.Y+60,999);
                art.Bubble(noop,sheet.Lookup(2),l);
            }
            var ms=(Stopwatch.GetTimestamp()-time)*1000d/Stopwatch.Frequency;
            var bytes=GC.GetAllocatedBytesForCurrentThread()-before;
            Console.WriteLine($"Hit + issue draw to dummy {N} iterations ms {ms:F2} bytes {bytes}, sum {sum} checksum {noop.N}");
            if(round==1)CheckThat(bytes==0,"allocated");
        }
        for(int width=320;width<=1340;width+=10) {
            var demo=new Sample(art,lex,width,594);
            foreach(var m in demo.Sheet.Marks)CheckThat(m.Box.X+m.Box.W<=demo.X+demo.W-18,"sample text clip at "+width);
        }
        Console.WriteLine("sample and panel geometry verified.");
    }
    static void Record(){
        var voice=new Voice{Speed=-1,Volume=Voice.DefaultVolume};
        var lex=new Lexicon("src/assets/lex.bin");
        var s=new Sample(new Artwork("src/assets/type.bin",out _),lex,924,486);
        using var speech=new WindowsVoice();
        var engine=speech.Player;
        var terms=s.Sheet.Marks.Select((m,i)=>s.Sheet.Hit(m.Box.X+1,m.Box.Y+1,999)).Distinct().ToArray();
        Directory.CreateDirectory("sound");
        foreach(bool male in new[]{false,true})
        foreach(int index in terms.Append(-1))
        foreach(bool slow in new[]{false,true}){
            string phrase=index<0?s.Sheet.VoiceText:s.Sheet.Lookup(index).Head;
            var stream=Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpFileStream",true)!)!;
            string path=Path.GetFullPath("sound/"+(male?"male":"")+(slow?"slow":"")+index+".wav");
            stream.GetType().InvokeMember("Open",BindingFlags.InvokeMethod,null,stream,new object[]{path,3,false});
            engine.GetType().InvokeMember("AudioOutputStream",BindingFlags.SetProperty,null,engine,new object[]{stream});
            CheckThat(speech.Play(phrase,male,voice.Volume,voice.Rate(slow),()=>false,()=>{}),"speech export");
            stream.GetType().InvokeMember("Close",BindingFlags.InvokeMethod,null,stream,null);
            Console.WriteLine(index+" "+phrase+" "+new FileInfo(path).Length);
            Marshal.FinalReleaseComObject(stream);
        }
        VerifyVoiceOutput(speech);
    }
}
