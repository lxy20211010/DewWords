using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework.Input;
using System.Diagnostics;
using System.Text.Json;
using StardewModdingAPI;
using DewWords;

sealed partial class Check
{
    static void RecordTests()
    {
        var art=new Artwork("src/assets/type.bin",out _);
        var page=new Sample(art,new Lexicon("src/assets/lex.bin"),924,486).Sheet;
        var d=new ListeningDay(111);
        d.Observe(page,0,1000,true);
        d.Focus(2,1000);d.Observe(page,2,1599,true);d.Observe(page,1,1650,true);
        d.Focus(2,1800);d.NewPage();d.Observe(page,2,4000,true);
        CheckThat(d.Finish()==null,"auto focus, glide or old page");
        d.Focus(2,5000);d.Observe(page,2,5600,true);
        CheckThat(d.Finish()!.Words.Single().English=="drop off","dwell phrase");
        d.Word(page.Lookup(2),true);
        d.Word(new Entry("DROP OFF","v.","顺路送到",1),true);
        const string line="Can you drop off the seeds?";
        d.Line(line,null,true);d.Line(line,"你能顺路把种子送来吗？",true);
        var one=d.Finish()!;
        CheckThat(one.Words.Single().Count==1&&one.Lines.Single().Count==1&&one.Lines[0].Chinese!=null,"repeat merge");
        for(int i=0;i<4;i++){
            d.NewPage();
            d.Word(page.Lookup(2),true);d.Line(line,"你能顺路把种子送来吗？",true);
            if(i<3){
                d.Word(new Entry("company","n.","陪伴，作伴",0),false);
                d.Line("I could use some company today.","今天真想有人陪陪我。",false);
            }
            if(i<2){
                d.Word(new Entry("get used to","v.","逐渐习惯",0),true);
                d.Line("You'll get used to the early mornings.","你会慢慢习惯早起的。",true);
            }
            if(i==0){d.Word(page.Lookup(0),false);d.Line("Test",null,false);}
        }
        var data=JsonSerializer.Deserialize<RecordSide>(JsonSerializer.Serialize(d.Finish()))!;
        CheckThat(data.ValidFor(112)&&!data.ValidFor(113)&&!data.ValidFor(111),"date / year boundary");
        CheckThat(!new RecordSide(111,null!,data.Lines).ValidFor(112),"invalid data");
        CheckThat(!new RecordSide(111,new[]{new Track("","",true,1)},data.Lines).ValidFor(112),"empty");
        CheckThat(data.Words.Select(t=>t.Count).SequenceEqual(new[]{5,3,2})&&data.Lines.Select(t=>t.Count).SequenceEqual(new[]{5,3,2}),"top three");
        var view=new RecordView(art,data,true,true);
        view.Resize(1100,720);
        CheckThat(view.Selected!.Male,"male track");
        view.Move(SButton.DPadDown);CheckThat(!view.Selected!.Male&&view.Selected.English=="company","female track");
        view.Move(SButton.DPadRight);CheckThat(view.Selected==data.Lines[0],"tab change");
        view.Move(SButton.DPadUp);CheckThat(view.Selected==data.Lines[2],"wrap");
        view.Move(SButton.DPadDown);
        CheckThat(RecordMenu.Handles(SButton.ControllerA)&&RecordMenu.Handles(SButton.ControllerB)&&RecordMenu.Handles(SButton.RightShoulder),"menu buttons");
        CheckThat(RecordMenu.Handles(SButton.ControllerY)&&RecordMenu.LocalKey(SButton.H),"manual shortcuts");
        CheckThat(RecordMenu.Handles(SButton.ControllerX)&&RecordMenu.LocalKey(SButton.O),"settings shortcuts");
        var album=new RecordMenu(new ModEntry(),art,data,null,new ModOptions{ReadKey=SButton.PageDown},true);
        var screen=(RecordView)typeof(RecordMenu).GetField("view",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(album)!;
        screen.Resize(1100,720);
        album.Command(SButton.DPadDown);
        foreach(var key in new[]{Keys.S,Keys.None,Keys.Down,Keys.Tab,Keys.O})album.receiveKeyPress(key);
        CheckThat(screen.Pad&&screen.Selected==data.Words[1],"stick key echoes must not switch prompts, move or open settings");
        album.Command(SButton.Up);
        CheckThat(!screen.Pad&&screen.Selected==data.Words[0],"real arrow uses keyboard prompts");
        album.Command(SButton.Tab);
        CheckThat(!screen.Pad&&screen.Selected==data.Lines[0],"real Tab switches once");
        album.Command(SButton.DPadLeft);
        CheckThat(screen.Pad&&screen.Selected==data.Words[0],"back to controller");
        album.Command(SButton.RightShoulder);CheckThat(screen.Selected==data.Lines[0],"album next");
        album.Command(SButton.PageUp);CheckThat(screen.Selected==data.Words[0]&&!screen.Pad,"album previous");
        album.Command(SButton.PageDown);
        CheckThat(screen.Selected==data.Lines[0],"remapped speech cannot steal album navigation");
        foreach(var key in new[]{SButton.RightStick,SButton.ControllerStart,SButton.ControllerBack,SButton.RightTrigger,SButton.MouseLeft})
            CheckThat(!RecordMenu.Handles(key),"unrelated button "+key);
        var pic=new Check();
        var letters=ReadGlyphs();
        view.Draw(pic);
        string footer=new(pic.Cmd.Where(c=>c[1]>=32&&c[8]==0x365a2a).Select(c=>letters[(c[0],c[1])]).ToArray());
        CheckThat(footer.Contains("十字键左右切换词句上下选择"),"explicit D-pad directions");
        File.WriteAllText("art/gramophone.json",JsonSerializer.Serialize(new{view.Bounds,pic.Cmd}));
        CheckThat(!view.Click(430,370)&&view.Selected==data.Lines[1],"mouse selects without speaking");
        CheckThat(view.Click(view.ReadButton.X+2,view.ReadButton.Y+2)&&view.Click(view.SlowButton.X+2,view.SlowButton.Y+2),
            "explicit voice targets");
        CheckThat(!view.Click(5,5)&&!view.Click(view.Close.X,view.Close.Y),"click outside");
        var huge=new Track(new string('a',1024),new string('春',1024),true,2000);
        int layouts=0;
        foreach(var sample in new RecordSide?[]{null,data,new(111,Array.Empty<Track>(),new[]{huge})})
        foreach(bool pad in new[]{true,false})
        foreach(bool audio in new[]{true,false})
        foreach(var size in new[]{(310,200),(320,228),(375,600),(600,440),(800,600),(1920,1080)}){
            var v=new RecordView(art,sample,audio,pad);
            v.Resize(size.Item1,size.Item2);
            CheckThat(v.Settings.X>v.Bounds.X+110&&v.Settings.X+v.Settings.W<v.Book.X,"settings hit area");
            CheckThat(v.Book.X+v.Book.W<v.Close.X&&v.Book.Y+v.Book.H<=v.Bounds.Y+24+(size.Item1<592?22:44),"book hit area");
            for(int i=0;i<6;i++){
                pic.Cmd.Clear();
                v.Draw(pic);
                foreach(var c in pic.Cmd)
                    CheckThat(c[4]>=0&&c[5]>=0&&c[4]+c[6]<=size.Item1&&c[5]+c[7]<=size.Item2,"record overflow");
                CheckThat(pic.Cmd.Where(c=>c[8]==0x365a2a).All(c=>c[4]+c[6]<=v.Bounds.X+v.Bounds.W-18),"footer inset");
                if(i==2)v.Move(SButton.DPadLeft);else v.Move(SButton.DPadDown);
                layouts++;
            }
        }
        var sink=new Count();
        for(int i=0;i<4000;i++)view.Draw(sink);
        long before=GC.GetAllocatedBytesForCurrentThread(),start=Stopwatch.GetTimestamp();
        for(int i=0;i<20000;i++){
            view.Move(SButton.DPadDown);
            view.Draw(sink);
        }
        long elapsed=Stopwatch.GetTimestamp()-start,alloc=GC.GetAllocatedBytesForCurrentThread()-before;
        Console.WriteLine($"Record top 3/3, date, repeat, input, {layouts} layouts OK. 20k selected/drawn {elapsed*1000d/Stopwatch.Frequency:F2} ms {alloc} B.");
        CheckThat(alloc==0,"record draw allocated");
        SettingsTests(art);
        UpdateTests(art,data);
        BindingViewTests(art);
        ManualTests(art);
    }
    static void SettingsTests(Artwork art)
    {
        CheckThat(new ModOptions().SpeechVolume==150,"new install volume");
        var welcome=new BindingHint(new ModOptions().Bindings,true);
        for(int second=1;second<=10;second++)CheckThat(welcome.Tick()==(second==10),"first-run hint duration");
        var voice=new Voice();
        voice.Configure(new ModOptions{SpeechVolume=-1});
        CheckThat(voice.Volume==0,"volume floor");
        voice.Configure(new ModOptions{SpeechVolume=210});
        CheckThat(voice.Volume==200,"volume cap");
        var options=new ModOptions{SpeechVolume=85,SpeechRate=-1,PickupNames=true};
        var view=new SettingsView(art,options,1100,720);
        CheckThat(!view.Changed(options)&&view.LookupHint&&view.UpdateHint,"settings load with both hints");
        var disabled=new ModOptions{LookupHint=false,UpdateHint=false};
        var restored=new SettingsView(art,disabled,310,200);
        CheckThat(!restored.LookupHint&&!restored.UpdateHint&&!restored.Changed(disabled),"load disabled hints");
        view.Move(SButton.DPadUp);view.Move(SButton.DPadLeft);
        CheckThat(!view.UpdateHint&&view.LookupHint&&options.UpdateHint&&view.Changed(options),"update-only draft");
        var copy=options with {PendingBindingHint=true};
        view.ApplyTo(copy);
        CheckThat(copy==options with {UpdateHint=false}&&options.UpdateHint,"commit update setting independently");
        view.Move(SButton.DPadRight);
        CheckThat(!view.Changed(options),"restore update hint");
        view.Move(SButton.DPadUp);view.Move(SButton.DPadLeft);
        CheckThat(!view.LookupHint&&view.UpdateHint&&view.Pickups&&options.LookupHint&&view.Changed(options),"lookup-only draft");
        view.Move(SButton.DPadDown);view.Move(SButton.DPadDown);
        view.Move(SButton.DPadRight);
        CheckThat(view.Volume==90&&options.SpeechVolume==85&&view.Changed(options),"volume draft");
        for(int i=0;i<30;i++)view.Move(SButton.Left);
        CheckThat(view.Volume==0,"volume floor");
        for(int i=0;i<42;i++)view.Move(SButton.Right);
        CheckThat(view.Volume==200,"volume cap");
        view.Move(SButton.DPadDown);
        for(int i=0;i<12;i++)view.Move(SButton.DPadRight);
        CheckThat(view.Rate==4,"rate cap");
        for(int i=0;i<12;i++)view.Move(SButton.DPadLeft);
        CheckThat(view.Rate==-6,"rate floor");
        view.Move(SButton.Tab);view.Move(SButton.Left);
        CheckThat(!view.Pickups&&options.PickupNames,"pickup draft");
        view.Move(SButton.Tab);view.Move(SButton.Tab);view.Move(SButton.Left);
        CheckThat(!view.UpdateHint&&art.CanDisplay("更新提醒"),"keyboard update hint and glyphs");
        var pic=new Check();
        foreach(var (width,height) in new[]{(310,200),(320,228),(375,600),(548,347),(548,348),(800,600),(1920,1080)}){
            pic.Cmd.Clear();
            CheckThat(welcome.Draw(art,pic,width,height)&&pic.Cmd.Count>0,"first-run hint");
            foreach(var c in pic.Cmd)
                CheckThat(c[4]>=0&&c[5]>=0&&c[4]+c[6]<=width&&c[5]+c[7]<=height,"first-run hint overflow");
            view.Resize(width,height);
            CheckThat(view.Volume==200&&view.Rate==-6&&!view.Pickups&&!view.LookupHint&&!view.UpdateHint,"resize preserves settings");
            CheckThat(view.Preview.X+view.Preview.W<view.Back.X,"separate buttons");
            CheckThat(view.EditKeys.Y+view.EditKeys.H<view.Preview.Y&&view.EditKeys.X>view.Bounds.X+view.Bounds.W/2,
                "key editor button in settings header");
            pic.Cmd.Clear();view.Draw(pic,false);
            var rows=pic.Cmd.Where(c=>c[8] is 0xfff0b2 or 0xffdc95).ToArray();
            CheckThat(rows.Length==5&&rows.All(c=>c[7]>=16*(view.EditKeys.H/20))&&
                rows[^1][5]+rows[^1][7]<view.Preview.Y,"five full-height rows above preview");
            int plus=view.Back.X+view.Back.W-3;
            view.Click(plus,rows[^2][5]+rows[^2][7]);
            CheckThat(!view.LookupHint&&!view.UpdateHint,"gap between switches is inactive");
            view.Click(plus,rows[^1][5]+rows[^1][7]/2);
            CheckThat(view.UpdateHint&&!view.LookupHint&&!view.Pickups,"enable updates only");
            view.Move(SButton.Left);
            view.Click(plus,rows[^2][5]+rows[^2][7]/2);
            CheckThat(view.LookupHint&&!view.Pickups&&!view.UpdateHint,"enable hint without pickups or updates");
            view.Move(SButton.Left);view.Move(SButton.Up);view.Move(SButton.Right);
            CheckThat(view.Pickups&&!view.LookupHint,"enable pickups without hint");
            view.Move(SButton.Left);
            foreach(var pad in new[]{true,false}){
                view.SaveFailed=pad;
                pic.Cmd.Clear();
                view.Draw(pic,pad);
                foreach(var c in pic.Cmd)
                    CheckThat(c[4]>=0&&c[5]>=0&&c[4]+c[6]<=width&&c[5]+c[7]<=height,"settings overflow");
            }
        }
        var sink=new Count();
        for(int i=0;i<1000;i++)view.Draw(sink,true);
        welcome.Draw(art,sink,800,600);
        long before=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<20000;i++){view.Draw(sink,true);welcome.Draw(art,sink,800,600);}
        CheckThat(GC.GetAllocatedBytesForCurrentThread()==before,"settings draw allocated");
        Console.WriteLine("Settings: keyboard, controller, mouse, drafts, limits, resize and 20k draws OK");
    }
}
