using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.Json;
using System.Threading;
using DewWords;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

sealed partial class Check
{
    private sealed class ReaderSpeech:ISpeechEngine
    {
        internal (string Text,int Rate) Last;
        public bool Play(string text,bool male,int volume,int rate,Func<bool> cancelled,Action started)
        {
            Last=(text,rate);
            return true;
        }
        public void Dispose(){}
    }

    private static void MouseReaderTests(Artwork art,Lexicon lex,MenuTranslation tr)
    {
        var focus=new Selection();
        focus.Set(1);
        long now=Environment.TickCount64;
        focus.Point(2,now);
        focus.Point(-1,now+30);
        CheckThat(focus.Hovered<0&&focus.Index==1,"crossing another word on the way to buttons");
        focus.Point(2,now-200);
        CheckThat(focus.Hovered==2,"deliberate hover");
        focus.Set(3);
        CheckThat(focus.Hovered<0,"cancel pending hover after changing words");
        var engine=new ReaderSpeech();
        var voice=new Voice(()=>engine);
        int requests=0;
        voice.Requested+=()=>requests++;
        var capture=new MenuCapture();
        string[] fields={"Bait","Tool","+30 Energy","+13 Health"};
        foreach(string text in fields)capture.Lines.Add(new(text,new MenuSection(Tip:1)));
        var glyphs=ReadGlyphs();
        var picture=new Check();
        foreach(var (w,h) in new[]{(310,200),(640,480),(1280,720),(2560,1440)}){
            Game1.uiViewport=new(0,0,w,h);
            var dock=new StudyBar(art,StudyBindings.Default,true,w,w>=640?2:1);
            int top=h/2+40;
            var entry=new Entry("extraordinarily","adv.","格外，非常，极其",0,"超出常规地，异常地","用来强调程度",Ipa:"/ˌɛkstrəˈɔrdəˌnɛrəli/");
            var anchor=new Area(w/2,top,50,24);
            var bubble=art.Place(entry,anchor,w,h,top,"左键",dock:dock);
            dock.Attach(bubble.Bounds);
            CheckThat(StudyBar.Click(bubble.Speaker.X+3,bubble.Speaker.Y+3,dock,bubble,null,null)==StudyAction.Word,"speaker action");
            picture.Cmd.Clear();
            art.Bubble(picture,entry,bubble);
            dock.Draw(picture,art,-1,-1);
            CheckThat(picture.Cmd.All(c=>c[4]>=0&&c[5]>=0&&c[4]+c[6]<=w&&c[5]+c[7]<=h),"native bubble and buttons "+w);
            CheckThat(Enumerable.Range(0,w).All(x=>dock.Hit(x,dock.Y)==StudyAction.None||
                StudyBar.Click(x,dock.Y,dock,bubble,null,null)==dock.Hit(x,dock.Y)),"native button occlusion");
            var quiet=new StudyBar(art,StudyBindings.Default,false,w,1);
            quiet.Footer(10);
            CheckThat(Enumerable.Range(0,w).All(x=>quiet.Hit(x,quiet.Y) is StudyAction.None or StudyAction.Translate or StudyAction.Back),
                "disabled speech must not have any targets");
            {
                picture.Cmd.Clear();
                var sample=new Sample(art,lex,w,h);
                sample.Show(picture,"Q 退出查词  F6 关闭");
                var sheet=sample.Sheet;
                var phrase=sheet.Lookup(sample.DefaultIndex);
                for(int i=sample.DefaultIndex;i<=phrase.Last;i++)Artwork.Underline(picture,sheet.Marks[i].Box);
                var mark=sheet.Anchor(sample.DefaultIndex);
                var card=art.Place(phrase,mark,w,h,sample.Y,"左键",dock:dock);
                art.Bubble(picture,phrase,card);
                dock.Attach(card.Bounds);
                dock.Draw(picture,art,w/2,dock.Y+10);
                CheckThat(picture.Cmd.All(c=>c[4]>=0&&c[5]>=0&&c[4]+c[6]<=w&&c[5]+c[7]<=h),"sample and native buttons "+w);
                if(w==1280)File.WriteAllText("art/mouse-dialogue.json",JsonSerializer.Serialize(new{Bounds=new Area(0,0,w,h),picture.Cmd}));
                void CheckBar(Area frame,TranslationPanel? translation){
                    var actions=Enumerable.Range(0,w).Where(x=>dock.Hit(x,dock.Y)!=StudyAction.None).ToArray();
                    CheckThat(actions.All(x=>frame.Hit(x,dock.Y)&&frame.Hit(x,dock.Y+(w>=640?37:23))&&
                        StudyBar.Click(x,dock.Y,dock,card,null,translation)==dock.Hit(x,dock.Y)),"embedded bar "+w);
                    CheckThat(actions.Select(x=>dock.Hit(x,dock.Y)).Distinct().SequenceEqual(new[]{
                        StudyAction.Word,StudyAction.Page,StudyAction.Slow,StudyAction.Translate,StudyAction.Back}),"bar actions");
                }
                CheckBar(card.Bounds,null);
                var translated=new TranslationPanel(art,TranslationPanel.Example,w,h,sample.Y,false,"右键",true,dock:dock,anchor:mark);
                picture.Cmd.Clear();
                translated.Draw(picture,art,true);
                dock.Attach(translated.Bounds);
                dock.Draw(picture,art,-1,-1);
                CheckBar(translated.Bounds,translated);
                CheckThat(picture.Cmd.All(c=>c[4]>=0&&c[5]>=0&&c[4]+c[6]<=w&&c[5]+c[7]<=h),"sample translation bounds "+w);
                CheckThat(StudyBar.Click(translated.Navigation.X,translated.Navigation.Y,dock,card,null,translated)==StudyAction.Translate,
                    "translation progress button");
                if(w>=640)CheckThat(card.Y+card.H==translated.Bounds.Y+translated.Bounds.H,
                    $"aligned card footers {w}x{h} word {card.Bounds} tag {card.TagY} note {card.NoteScale} translation {translated.Bounds}");
                if(w==1280){
                    var sink=new Count();
                    void Render(){
                        translated.Draw(sink,art,true);
                        dock.Attach(translated.Bounds);
                        dock.Draw(sink,art,w/2,dock.Y+4);
                    }
                    for(int i=0;i<500;i++)Render();
                    long start=GC.GetAllocatedBytesForCurrentThread();
                    for(int i=0;i<20000;i++)Render();
                    CheckThat(start==GC.GetAllocatedBytesForCurrentThread(),"idle native translation and embedded buttons allocated");
                }
            }
            var options=new ModOptions();
            if(w==640)options.Bindings=options.Bindings.With(false,options.Bindings.Keyboard.Bind(StudyAction.Favorite,SButton.MouseLeft));
            var binding=StudyControls.Resolve(SButton.MouseLeft,options);
            var reader=new ReadingMenu(new ModEntry(),art,lex,voice,options,tr,null,capture,false);
            var chest=(ItemGrabMenu)FormatterServices.GetUninitializedObject(typeof(ItemGrabMenu));
            chest.SetChildMenu(reader);
            // Hit the drawn glyph, without consulting the hit-test layout under test.
            string Draw(){
                picture.Cmd.Clear();
                reader.DrawContent(picture);
                CheckThat(picture.Cmd.All(c=>c[4]>=0&&c[5]>=0&&c[4]+c[6]<=w&&c[5]+c[7]<=h),"mouse reader bounds "+w);
                return new string(picture.Cmd.Where(c=>c[1]>=32).Select(c=>glyphs[(c[0],c[1])]).ToArray());
            }
            (int X,int Y) Button(string label){
                int offset=Draw().IndexOf(label,StringComparison.Ordinal);
                CheckThat(offset>=0,"missing mouse control "+label+" at "+w);
                var glyph=picture.Cmd.Where(c=>c[1]>=32).ElementAt(offset);
                return (glyph[4]+4,glyph[5]+4);
            }
            void Click(string label,string? speech=null,bool slow=false){
                var (x,y)=Button(label);
                int before=requests;
                reader.performHoverAction(x,y);
                reader.Pointer(SButton.MouseLeft,binding,x,y);
                CheckThat(requests-before==(speech==null?0:1),"unexpected speech count "+label);
                if(speech!=null)CheckThat(SpinWait.SpinUntil(()=>voice.State==Voice.Playback.Idle,3000)&&
                    engine.Last==(speech,voice.Rate(slow)),"wrong speech target or rate "+label+" at "+w);
            }
            string page=string.Join(' ',fields);
            Click("读词","Bait");
            Click("朗读整页",page);
            Click("慢读",page,true);
            reader.Command(StudyAction.Right,false);
            Click("慢读","Tool",true);
            Click("整段翻译");
            if(w==310)CheckThat(Draw().Contains("下一页"),"expected a paged translation");
            if(Draw().Contains("下一页"))Click("下一页");
            CheckThat(Draw().Contains("生命值"),"translation page lost item stats");
            Click("返回查词");
            CheckThat(!Draw().Contains("返回查词"),"translation navigation did not close");
            if(w==1280){
                var sink=new Count();
                for(int i=0;i<500;i++)reader.DrawContent(sink);
                long start=GC.GetAllocatedBytesForCurrentThread();
                for(int i=0;i<20000;i++)reader.DrawContent(sink);
                CheckThat(GC.GetAllocatedBytesForCurrentThread()==start,"idle mouse controls allocated");
                var old=Button("朗读整页");
                reader.Command(StudyAction.Left,true);
                int before=requests;
                reader.Pointer(SButton.MouseLeft,StudyAction.Block,old.X,old.Y);
                CheckThat(requests==before&&Draw().Contains("十字键"),"hidden mouse controls after switching to pad");
                reader.Command(StudyAction.Right,false);
            }
            string original=Draw();
            Click("整段翻译");
            Click("返回");
            CheckThat(chest.GetChildMenu()==reader&&Draw()==original,"first back should only dismiss translation");
            Click("返回");
            CheckThat(chest.GetChildMenu()==null,"second back should only dismiss reader");
        }
        Console.WriteLine("Mouse reader: word, page, slow, remap, translation, layered back, 4 viewports, native and reader 20k draws 0 B.");
    }
}
