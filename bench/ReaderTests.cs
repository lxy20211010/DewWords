using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Diagnostics;
using System.Runtime.Serialization;
using DewWords;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;

sealed partial class Check
{
    internal static void ReaderTests()
    {
        static T Empty<T>()=>(T)FormatterServices.GetUninitializedObject(typeof(T));
        var letter=Empty<LetterViewerMenu>();
        var quests=Empty<QuestLog>();
        var chest=Empty<ItemGrabMenu>();
        chest.context=Empty<Chest>();
        var menus=Empty<MenuLookup>();
        CheckThat(Game1.activeClickableMenu==null&&!menus.TryOpen(SButton.RightStick)&&!menus.TryOpen(SButton.Q)&&!menus.TryOpen(SButton.F10),"world lookup buttons pass through");
        CheckThat(!MenuLookup.Supports(null)&&MenuLookup.Supports(chest)&&MenuLookup.Supports(quests),"no generic HUD probe, retain menu access");
        var tr=new MenuTranslation();
        var clock=Stopwatch.StartNew();
        var mail=new OfficialText("Data/mail");
        string original=mail.English["fall_19_1"].Split("%item")[0].Replace("@","Sky").Replace('^','\n');
        string? reply=tr.Resolve(original,letter);
        CheckThat(reply!=null&&reply.StartsWith("Sky")&&reply.Contains("南瓜灯")&&reply.Contains("\n   —卡洛琳")&&!reply.Contains('%'),"quest letter layout and command removal");
        var collection=Empty<CollectionsPage>();
        collection.letterviewerSubMenu=letter;
        var archive=Empty<GameMenu>();
        archive.pages=new(){collection};
        CheckThat(tr.Resolve(original,archive)==reply,"same letter in the collections tab");
        string Body(string id)=>mail.English[id].Split("[#]")[0].Split("%item")[0].Replace("@","Sky").Replace('^','\n');
        foreach(string id in new[]{"passedOut1_Billed_Male","passedOut1_Billed_Female","passedOut3_Billed"}){
            string bill=Body(id);
            CheckThat(tr.Resolve(bill.Replace("{0}","543"),letter)?.Contains("543 金")==true&&
                tr.Resolve(bill.Replace("{0}","-5"),letter)==null,"keep only the billed amount "+id);
        }
        CheckThat(tr.Resolve(Body("skullCave"),letter)?.Contains("金币")==true,"letter with coin symbol");
        string winter=Body("winter_24");
        CheckThat(tr.Resolve(winter.Replace("%secretsanta","Robin"),letter)?.Contains("罗宾")==true&&
            tr.Resolve(winter.Replace("%secretsanta","???"),letter)?.Contains("???")==true&&
            tr.Resolve(winter.Replace("%secretsanta","Unknown"),letter)==null,"only the displayed gift recipient");
        string invitation=Body("winter_18").Replace("%secretsanta","Robin");
        int mark=invitation.IndexOf("Robin",StringComparison.Ordinal);
        letter.mailMessage=new(){invitation[..mark],invitation[mark..]};
        CheckThat(tr.Resolve(letter.mailMessage[0],archive)?.Contains("罗宾")==true,"multi-page Winter Star letter");
        letter.mailMessage.Clear();
        CheckThat(MenuTranslation.MatchLayout("A\n\n  B","甲\n乙")=="甲\n\n  乙","blank lines");
        CheckThat(MenuTranslation.MatchLayout("one\nwrapped line","原文")=="原文","soft wrap");
        var questData=new OfficialText("Data/Quests");
        var titles=new[]{"Carving Pumpkins","Blackberry Basket","Cow's Delight","To The Bottom?","Pam Is Thirsty","Mayor's \"Shorts\""};
        foreach(string title in titles){
            var pair=questData.English.Single(p=>p.Value.Split('/')[1]==title);
            CheckThat(tr.Resolve(title,quests)==questData.Chinese[pair.Key].Split('/')[1],"journal "+title);
            foreach(int col in new[]{2,3}){
                string source=pair.Value.Split('/')[col];
                CheckThat(tr.Resolve(source,quests)==questData.Chinese[pair.Key].Split('/')[col],"quest text "+title+" "+col);
            }
        }
        string bait=new OfficialText("Strings/Objects").English["Bait_Description"];
        string water=new OfficialText("Strings/Tools").English["WateringCan_Description"];
        CheckThat(tr.Resolve("Bait",chest,true)=="鱼饵"&&tr.Resolve(bait.Replace("bite ","bite\n"),chest,true)?.Contains("上钩")==true,"bait");
        CheckThat(tr.Resolve("Watering Can",chest,true)=="喷壶"&&tr.Resolve(water,chest,true)?.Contains("灌溉")==true,"watering can");
        CheckThat(tr.Resolve("Tool",chest,true)=="工具"&&tr.Resolve("Cowboy Hat",chest,true)=="牛仔帽"&&
            tr.Resolve("Sneakers",chest,true)=="运动鞋","equipment and category");
        foreach(var (source,expected) in new[]{
            ("+30 Energy","+30 能量"),("+13 Health","+13 生命值"),("-20 Energy","-20 能量"),("+2 Fishing","+2 钓鱼"),
            ("+1 Max Energy","+1 最大能量"),("-0.5 Speed","-0.5 速度"),("+2 Defense","+2 防御"),("+4 Immunity","+4 免疫"),
            ("8-15 Damage","8-15 伤害"),("+3 Crit. Power","+3 暴击力量"),("2 Weight","2 重量")}){
            CheckThat(tr.Resolve(source,chest,true)==expected,"tooltip "+source);
        }
        CheckThat(tr.Resolve("+30 Energy drink",chest,true)==null&&tr.Resolve("+13 Health",letter)==null&&
            tr.Resolve("+3 Farm",chest,true)==null&&tr.Resolve("3-7 Health",chest,true)==null,"do not guess signed item attributes");
        var book=Empty<GameMenu>();
        var farm=new[]{"Hill Farm","Current Funds: 10,771g","Total Earnings: 32,084g","Day 21 of Fall, Year 1"};
        var chineseFarm=new[]{"Hill农场","目前持有现金：10,771金","总收入：32,084 金","第 1 年秋季 21 日"};
        for(int i=0;i<farm.Length;i++)CheckThat(tr.Resolve(farm[i],book)==chineseFarm[i],"inventory translation "+i);
        CheckThat(tr.Resolve("Your Funds: 9,999g",book)=="你的资金：9,999 金"&&
            tr.Resolve("Farm Earnings: 123g",book)=="农场收入：123 金"&&tr.Resolve("Your Funds: 2,5g",book)==null,"separate wallets");
        CheckThat(tr.Resolve("Level 3\nGreenhorn",book,true)=="等级 3\n新手"&&
            tr.Resolve("Level 12\nRancher",book,true)=="等级 12\n牧场主"&&
            tr.Resolve("Level 12\nLevel 3",book,true)==null&&tr.Resolve("Level 3\nGreenhorn",book)==null,"portrait uses farmer ranks");
        CheckThat(tr.Resolve("Day 32 of Fall, Year 1",book)==null&&tr.Resolve("Current Funds: 2g extra",book)==null&&
            tr.Resolve(farm[1],book,true)==null&&tr.Resolve(farm[1],chest)==null,"reject unrelated inventory templates");
        CheckThat(tr.Resolve("Greenhorn (15k)",book)?.StartsWith("新手")==true,"achievement");
        var note=Game1.content.Load<System.Collections.Generic.Dictionary<int,string>>("Data/SecretNotes")[1].Split('%')[0];
        CheckThat(tr.Resolve(note.Replace('^','\n'),letter) is string translated&&translated.Contains("\n\n")&&!translated.Contains('%'),"secret notes");
        CheckThat(tr.Resolve("Journal",quests)=="日志"&&tr.Resolve("Accept Quest",letter)=="接受任务","controls");
        CheckThat(tr.Resolve(original+"!",letter)==null,"edited mail must not be matched");
        Console.WriteLine($"Reader local data, including explicit test asset loads and cold miss: {clock.Elapsed.TotalMilliseconds:F2} ms");
        var saved=Game1.uiViewport;
        var art=new Artwork("src/assets/type.bin",out _);
        var lex=new Lexicon("src/assets/lex.bin");
        var settings=new ModOptions();
        var capture=new MenuCapture();
        void AddLines(IEnumerable<string> lines,bool tip=false){
            var section=new MenuSection(Tip:tip?1:0);
            foreach(string value in lines)capture.Lines.Add(new(value,section));
        }
        var test=new Check();
        var letters=ReadGlyphs();
        string ReadText()=>new(test.Cmd.Where(c=>c[1]>=32).Select(c=>letters.GetValueOrDefault((c[0],c[1]))).ToArray());
        // IPA uses slashes too. Only the page counter belongs to the title.
        static bool SinglePage(string text)=>!System.Text.RegularExpressions.Regex.IsMatch(text,@"谷语\d+/\d+");
        static void CheckWordHint(string text,bool controller){
            const string hint="十字键切换单词";
            int first=text.IndexOf(hint,StringComparison.Ordinal);
            CheckThat(controller?first>=0&&first==text.LastIndexOf(hint,StringComparison.Ordinal):first<0,"word hint for active input");
        }
        int line=0;
        foreach(bool pad in new[]{true,false}){
            var badge=art.Hint(test,1280,720,pad?"R3":"Q");
            CheckThat(test.Cmd.Count==line+1&&badge.X==12&&badge.H==64&&badge.W<240,"single sprite lookup hint");
            test.Cmd[^1][5]+=line*76;
            line++;
        }
        CheckThat(test.Cmd.Select(c=>c[0]).Distinct().Count()==2,"two distinct sign layouts");
        File.WriteAllText("art/hints.json",JsonSerializer.Serialize(new{Bounds=new Area(0,0,240,152),test.Cmd}));
        test.Cmd.Clear();
        var small=art.Hint(test,310,200,"Q");
        CheckThat(small.H==32&&small.W<=100&&small.Hit(small.X+4,small.Y+5)&&!small.Hit(2,3),"small hint bounds");
        foreach(var key in new[]{"中键","Z","F11","OemSomething"}){
            test.Cmd.Clear();
            var hint=art.Hint(test,310,200,key);
            CheckThat(hint.W<300&&test.Cmd.All(c=>c[6]>0&&c[7]>0),"custom sign "+key);
        }
        try{
            SectionTests(art,lex,tr);
            ToolbarTests(art,lex,tr);
            FavoriteReaderTests(art,lex,tr);
            MouseReaderTests(art,lex,tr);
            foreach(var (w,h) in new[]{(310,200),(480,300),(640,480),(800,600),(1280,720),(1920,1080)}){
                Game1.uiViewport=new(0,0,w,h);
                capture.Lines.Clear();AddLines(new[]{original,"Accept Quest"});
                var reader=new ReadingMenu(new ModEntry(),art,lex,new Voice(),settings,tr,null,capture,true);
                letter.SetChildMenu(reader);
                CheckThat(!MenuLookup.Supports(letter),"do not nest a second reader");
                void Press(SButton button)=>reader.Command(StudyControls.Resolve(button,settings),button.TryGetController(out _));
                void Output(string file,bool controller=true){
                    test.Cmd.Clear();
                    reader.DrawContent(test);
                    CheckWordHint(ReadText(),controller);
                    foreach(var c in test.Cmd)
                        CheckThat(c[4]>=0&&c[5]>=0&&c[4]+c[6]<=w&&c[5]+c[7]<=h,"reader frame "+w+" "+file);
                    if(w==1280)File.WriteAllText($"art/{file}.json",JsonSerializer.Serialize(new{Bounds=new Area(0,0,w,h),test.Cmd}));
                }
                Output("reader");
                var originalDraw=test.Cmd.ToArray();
                reader.receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.S);
                reader.receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.Right);
                test.Cmd.Clear();
                reader.DrawContent(test);
                CheckThat(originalDraw.Length==test.Cmd.Count&&originalDraw.Zip(test.Cmd).All(p=>p.First.SequenceEqual(p.Second)),"reader stick echoes");
                Press(SButton.RightTrigger);Output("translation");
                Press(SButton.Escape);
                CheckThat(letter.GetChildMenu()==reader,"keyboard return after controller translation");
                Press(SButton.Left);
                int x=reader.xPositionOnScreen+26,y=reader.yPositionOnScreen+22+(w>=640?40:20)+6;
                reader.performHoverAction(x,y);
                Press(SButton.Right);
                test.Cmd.Clear();reader.DrawContent(test);var moved=test.Cmd.ToArray();
                reader.performHoverAction(x,y);
                test.Cmd.Clear();reader.DrawContent(test);
                CheckThat(test.Cmd.Count==moved.Length&&moved.Zip(test.Cmd).All(p=>p.First.SequenceEqual(p.Second)),"stationary cursor must not undo arrows");
                for(int i=0;i<20;i++)Press(SButton.DPadRight);
                Output("selected");
                Press(SButton.RightShoulder);Output("button");
                Press(SButton.LeftShoulder);
                Press(SButton.ControllerB);
                CheckThat(letter.GetChildMenu()==null,"child exit");
                capture.Lines.Clear();
                var labels=new[]{"Choose One","Tools","Shop","Today","Tomorrow","Help","Done"};
                if(w>=800){
                    // Seven short draw calls fit on one page, regardless of parent menu.
                    foreach(var menu in new IClickableMenu[]{book,quests,letter,chest,Empty<ShopMenu>(),Empty<SpecialOrdersBoard>()}){
                        AddLines(labels);
                        reader=new ReadingMenu(new ModEntry(),art,lex,new Voice(),settings,tr,null,capture,true);
                        menu.SetChildMenu(reader);
                        capture.Clear();
                        Press(SButton.RightShoulder);Output("short");
                        string text=ReadText();
                        CheckThat(text.Contains("ChooseOneToolsShopTodayTomorrowHelpDone")&&SinglePage(text)&&!text.Contains("LB"),"group labels "+menu.GetType().Name);
                        if(w==1280&&menu==book){
                            for(int row=0;row<6;row++)Press(SButton.DPadDown);
                            Game1.uiViewport=new(0,0,w,480);
                            reader.gameWindowSizeChanged(default,default);
                            Output("shrunk");
                            CheckThat(ReadText().Contains("谷语2/2")&&ReadText().Split("Done").Length==3,"keep selected label after split");
                            Game1.uiViewport=new(0,0,w,h);
                            reader.gameWindowSizeChanged(default,default);
                            Output("expanded");
                            CheckThat(SinglePage(ReadText())&&ReadText().Split("Done").Length==3,"keep selected label after merge");
                        }
                        Press(SButton.ControllerB);
                    }
                }
                if(w>=480){
                    foreach(bool tooltip in new[]{false,true}){
                        var day=new ListeningDay(1);
                        if(tooltip){
                            AddLines(new[]{"Fedora"},true);
                        }
                        AddLines(farm);
                        reader=new ReadingMenu(new ModEntry(),art,lex,new Voice(),settings,tr,day,capture,true);
                        book.SetChildMenu(reader);
                        capture.Clear();
                        if(tooltip){
                            Output("hat");
                            CheckThat(ReadText().Contains("Fedora")&&!ReadText().Contains("CurrentFunds"),"isolate tooltip");
                            Press(SButton.RightShoulder);
                        }
                        Press(SButton.DPadDown);Output(tooltip?"farm-after-hat":"farm");
                        string text=ReadText();
                        CheckThat((tooltip?text.Contains("谷语2/2"):SinglePage(text))&&text.Contains("HillFarmCurrentFunds:10,771gTotalEarnings:32,084gDay21ofFall,Year1")&&
                            text.Contains("当前资金")&&!text.Contains("Fedora"),"one inventory summary "+w);
                        Press(SButton.RightTrigger);Output("farm-zh");
                        var track=day.Finish()!.Lines.Single();
                        CheckThat(track.English==string.Join('\n',farm)&&track.Chinese==string.Join('\n',chineseFarm),"one bilingual track with original breaks");
                        Press(SButton.DPadRight);Output("farm-earnings");
                        CheckThat(ReadText().Contains("总收入"),"next phrase closes translation");
                        Press(SButton.ControllerB);
                    }
                }
                // Deliberately exceed the viewport for navigation and wraparound checks.
                AddLines(labels.Select(label=>string.Join('\n',Enumerable.Repeat(label,22))));
                reader=new ReadingMenu(new ModEntry(),art,lex,new Voice{Volume=0},settings,tr,null,capture,true);
                letter.SetChildMenu(reader);
                void CheckBlock(int expected,bool controller=true){
                    test.Cmd.Clear();
                    reader.DrawContent(test);
                    string shown=ReadText();
                    CheckWordHint(shown,controller);
                    CheckThat(shown.Contains($"谷语{expected}/7")&&letter.GetChildMenu()==reader,"reader navigation "+expected);
                    if(controller)CheckThat((shown.Contains("LB上一页RB下一页")||shown.Contains("LB<>RB"))&&shown.Contains("B返回"),"reader direction labels "+w);
                    else CheckThat(shown.Contains("PgUp")&&shown.Contains("PgDn"),"keyboard direction labels "+w);
                    if(w==1280&&expected==1&&controller)
                        File.WriteAllText("art/seven.json",JsonSerializer.Serialize(new{Bounds=new Area(0,0,w,h),test.Cmd}));
                }
                for(int i=1;i<=7;i++){
                    if(i==1)Press(SButton.LeftTrigger);
                    reader.receiveKeyPress(Microsoft.Xna.Framework.Input.Keys.None);
                    CheckBlock(i);
                    Press(SButton.ControllerA);CheckBlock(i);
                    Press(SButton.RightShoulder);
                }
                CheckBlock(1);
                Press(SButton.LeftShoulder);CheckBlock(7);
                Press(SButton.PageDown);CheckBlock(1,false);
                Press(SButton.PageUp);CheckBlock(7,false);
                Press(SButton.RightShoulder);CheckBlock(1);
                reader.receiveScrollWheelAction(-1);CheckBlock(1);
                reader.receiveScrollWheelAction(1);CheckBlock(1);
                reader.receiveScrollWheelAction(-120);CheckBlock(2,false);
                reader.receiveScrollWheelAction(120);CheckBlock(1,false);
                Press(SButton.F10);
                CheckThat(letter.GetChildMenu()==null,"F10 closes and keeps parent");
                if(w==310){
                    var custom=new ModOptions{ReadKey=SButton.OemOpenBrackets,TranslationKey=SButton.OemCloseBrackets};
                    reader=new ReadingMenu(new ModEntry(),art,lex,new Voice(),custom,tr,null,capture,false);
                    Output("long binding",false);
                }
                capture.Lines.Clear();AddLines(new[]{"Watering Can","Tool",water},true);
                reader=new ReadingMenu(new ModEntry(),art,lex,new Voice(),settings,tr,null,capture,true);
                chest.SetChildMenu(reader);
                int pointerX=reader.xPositionOnScreen+26,pointerY=reader.yPositionOnScreen+26+(w>=640?40:20);
                reader.Pointer(SButton.MouseRight,StudyAction.Translate,pointerX,pointerY);
                Output("mouse-translation",false);
                CheckThat(ReadText().Contains("右键")&&ReadText().Contains("喷壶"),"right click on chest");
                Press(SButton.Escape);
                reader.Pointer(SButton.MouseLeft,StudyAction.Word,pointerX-80,pointerY);
                CheckThat(chest.GetChildMenu()==reader,"outside click cannot close reader or move item");
                Press(SButton.DPadRight);Output("chest");
                if(w==1280){
                    var sink=new Count();
                    for(int i=0;i<500;i++)reader.DrawContent(sink);
                    long bytes=GC.GetAllocatedBytesForCurrentThread();
                    for(int i=0;i<20000;i++)reader.DrawContent(sink);
                    long allocated=GC.GetAllocatedBytesForCurrentThread()-bytes;
                    Console.WriteLine($"Reader software draw, 20k unchanged: {allocated} B");
                    CheckThat(allocated==0&&sink.N!=0,"reader steady allocations");
                }
                Press(SButton.RightTrigger);Output("chest-zh");
                Press(SButton.RightStick);
                CheckThat(chest.GetChildMenu()==null,"return to chest");
                capture.Clear();
                if(w==1280){
                    var day=new ListeningDay(1);
                    string plant=new OfficialText("Strings/Objects").English["Artichoke_Description"];
                    AddLines(new[]{"Artichoke","Vegetable",plant,"+30 Energy","+13 Health"},true);
                    AddLines(new[]{"Hill Farm"});
                    reader=new ReadingMenu(new ModEntry(),art,lex,new Voice(),settings,tr,day,capture,true);
                    book.SetChildMenu(reader);
                    capture.Clear();
                    Press(SButton.RightTrigger);Output("artichoke");
                    var lineZh=day.Finish()!.Lines.Single().Chinese!;
                    CheckThat(lineZh.StartsWith("洋蓟\n蔬菜\n")&&lineZh.EndsWith("\n+30 能量\n+13 生命值")&&
                        !ReadText().Contains("部分文字"),"artichoke tooltip fully translated");
                    Press(SButton.RightStick);
                }
                var panel=new TranslationPanel(art,TranslationPanel.Example,w,h,h/2,true,"RT",showWordHint:true);
                do{
                    test.Cmd.Clear();
                    panel.Draw(test,art);
                    CheckWordHint(ReadText(),true);
                }while(panel.Next());
            }
            var changed=settings with{Bindings=settings.Bindings.With(true,settings.Bindings.Gamepad.Bind(StudyAction.Translate,SButton.ControllerY))};
            var customGuide=art.PadGuide(700,true,true,changed.Bindings);
            CheckThat(customGuide.Contains("Y 整段翻译")&&customGuide.Contains("RT 朗读整页"),"remapped labels");
            var guide=art.Place(new Entry("Need","v.","需要",0),new Area(360,380,65,40),1280,720,380,"X",true);
            CheckThat(guide.Guide.Contains("Y 朗读整页")&&guide.Guide.Contains("RT 整段翻译"),"pad labels");
            var screen=new SettingsView(art,settings,1280,720);
            test.Cmd.Clear();screen.Draw(test,true);
            File.WriteAllText("art/settings.json",JsonSerializer.Serialize(new{screen.Bounds,test.Cmd}));
        }finally{Game1.uiViewport=saved;tr.Clear();}
        Console.WriteLine("Reader: letter, six quest titles + details, bait, watering can, official labels, pad navigation, translation and child close OK");
    }
}
