using System;
using System.Collections.Generic;
using StardewModdingAPI;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.Json;
using DewWords;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using StardewValley.SpecialOrders;

sealed partial class Check
{
    // Replay the native text API calls, including shadows, the shared shop hover
    // helper, interleaved columns and the buttons drawn after the two notices.
    static void SectionTests(Artwork art,Lexicon lex,MenuTranslation tr)
    {
        static T Empty<T>()=>(T)FormatterServices.GetUninitializedObject(typeof(T));
        static T Hook<T>(string name) where T:Delegate=>typeof(MenuCapture)
            .GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static)!.CreateDelegate<T>();
        var pixel=Hook<Action<SpriteBatch,string,int,int,int,float,bool,Color?>>("PixelText");
        var plain=Hook<Action<SpriteBatch,SpriteFont,object,Vector2,Color>>("PlainText");
        var start=Hook<Action<SpriteBatch,Item?>>("EnterTip");
        var finish=Hook<Action<SpriteBatch,int>>("ExitTip");
        var batch=Empty<SpriteBatch>();
        var font=Empty<SpriteFont>();
        font.LineSpacing=24;
        var capture=new MenuCapture();
        const int w=1280,h=720;
        void Begin(IClickableMenu menu)=>capture.Begin(batch,w,h,menu);
        void Text(string value,int x=100,int y=200){
            plain(batch,font,value,new(x+2,y+2),Color.Black);
            plain(batch,font,value,new(x,y),Color.White);
        }
        void Tip(params string[] values){
            start(batch,null);
            foreach(string value in values)Text(value);
            finish(batch,-1);
        }
        void Expect(params string[] labels){
            capture.End();
            CheckThat(capture.Lines.Select(f=>f.Section.Title).SequenceEqual(labels),"fields "+string.Join("|",labels));
        }
        var canvas=new Check();
        var glyphs=ReadGlyphs();
        void Pages(IClickableMenu menu,string id,params (string title,string[] lines)[] pages){
            capture.End();
            Game1.uiViewport=new(0,0,w,h);
            var day=new ListeningDay(1);
            var reader=new ReadingMenu(new ModEntry(),art,lex,new Voice(),new ModOptions(),tr,day,capture,true);
            menu.SetChildMenu(reader);
            capture.Clear();
            for(int i=0;i<pages.Length;i++){
                var (title,lines)=pages[i];
                string label=title+(pages.Length>1?$"{i+1}/{pages.Length}":"");
                foreach(int size in new[]{310,640,w}){
                    Game1.uiViewport=new(0,0,size,size==310?200:size==640?480:h);
                    reader.gameWindowSizeChanged(default,default);
                    canvas.Cmd.Clear();
                    reader.DrawContent(canvas);
                    string shown=new(canvas.Cmd.Where(c=>c[1]>=32).Select(c=>glyphs.GetValueOrDefault((c[0],c[1]))).ToArray());
                    CheckThat(shown.Contains(label),"stable group "+label+" "+size+" "+shown);
                }
                reader.Command(StudyAction.Translate,true);
                canvas.Cmd.Clear();
                reader.DrawContent(canvas);
                File.WriteAllText($"art/{id}-{i+1}.json",JsonSerializer.Serialize(new{Bounds=new Area(0,0,w,h),canvas.Cmd}));
                var track=day.Finish()!.Lines.Single(t=>t.English==string.Join('\n',lines));
                CheckThat(track.Chinese==string.Join('\n',lines.Select(line=>tr.Resolve(line,menu,title=="物品说明"))),
                    "no untranslated or unrelated fields in "+label);
                CheckThat(track.Chinese!=null&&!track.Chinese.Contains("Days")&&
                    track.Chinese.Split('\n').Length>=lines.Length&&
                    (menu is not SpecialOrdersBoard||track.Chinese.EndsWith("7 天\n接受任务")),"translated group "+label);
                reader.Command(StudyAction.Next,true);
            }
            reader.Command(StudyAction.Toggle,true);
            CheckThat(menu.GetChildMenu()==null,"native menu restored");
        }

        var prose=new MenuSection(Rewrap:true);
        CheckThat(prose.DisplayText("Soft\nwrap.\n\nNew\nline.\n-Sam")=="Soft wrap.\n\nNew line.\n-Sam","keep breaks and signature");
        var shop=Empty<ShopMenu>();
        var tools=new OfficialText("Strings/Tools");
        var misc=new OfficialText("Strings/StringsFromCSFiles");
        var stock=new[]{"Training","Fiberglass","Iridium"}.Select(key=>tools.English[$"FishingRod_{key}_Name"])
            .Append(new OfficialText("Strings/Furniture").English["LargeFishTank"]).ToArray();
        string[] details={stock[2],misc.English["Tool.cs.14307"],tools.English["FishingRod_Description"]};
        shop.potraitPersonDialogue=misc.English["ShopMenu.cs.11477"];
        string greeting=shop.potraitPersonDialogue.Replace("fishing ","fishing\n").Replace("? ","?\n");
        Begin(shop);
        Tip(greeting);
        foreach(string value in stock)Text(value);
        Tip(details);
        Pages(shop,"shop",("物品说明",details),("在售商品",stock),("店主对话",new[]{greeting}));
        Begin(shop);
        Text(stock[2]);
        Expect("在售商品");

        var board=Empty<SpecialOrdersBoard>();
        board.width=1000;
        board.xPositionOnScreen=140;
        board.leftOrder=Empty<SpecialOrder>();
        board.rightOrder=Empty<SpecialOrder>();
        var notices=new OfficialText("Strings/SpecialOrderStrings");
        var ui=new OfficialText("Strings/UI");
        string choose=ui.English["ChooseOne"],accept=ui.English["AcceptQuest"];
        string[] Notice(string key)=>new[]{notices.English[key+"_Name"],notices.English[key+"_Text"].Replace(" the "," the\n"),"7 Days",accept};
        var left=Notice("Gunther");
        var right=Notice("Wizard2");
        Begin(board);
        pixel(batch,choose,510,50,int.MaxValue,1,false,null);
        for(int i=0;i<left.Length;i++){
            Text(left[i]);
            Text(right[i],750);
        }
        Pages(board,"orders",("左侧委托",left.Prepend(choose).ToArray()),("右侧委托",right));
        board.leftOrder=null;
        Begin(board);
        pixel(batch,choose,510,50,int.MaxValue,1,false,null);
        Text(right[0],750);
        Expect("右侧委托","右侧委托");

        var level=Empty<LevelUpMenu>();
        level.isProfessionChooser=true;
        level.rightProfession=new ClickableComponent(new Rectangle(640,150,380,350),"right");
        Begin(level);
        Text("Pick one",700,50);Text("Left");Text("Right",720);
        Expect("左侧职业","左侧职业","右侧职业");
        var profile=Empty<ProfileMenu>();
        profile._itemDisplayRect=new Rectangle(640,180,300,300);
        Begin(profile);
        Text("Birthday");Text("Favorites",720);
        Expect("人物资料","礼物记录");
        var question=Empty<DialogueBox>();
        question.isQuestion=true;
        question.responses=new[]{new Response("a","I agree"),new Response("b","No")};
        Begin(question);
        Text("Will you?");Text("I\nagree");Text("No");
        Expect("问题","回答选项","回答选项");
        Begin(Empty<LetterViewerMenu>());
        Text("A letter");Text(accept);
        Expect("信件","信件");
        Begin(Empty<QuestLog>());
        Text("Quest one");Text("Quest two");
        Expect("任务日志","任务日志");
        Begin(Empty<InventoryPage>());
        Text("Hill Farm");Text("Current Funds");Text("Total Earnings");Text("Day");
        Expect("农场信息","农场信息","农场信息","农场信息");
        Begin(Empty<SocialPage>());
        Text("Single");Text("Single",100,264);
        Expect("谷语","谷语");
        var carpenter=Empty<CarpenterMenu>();
        var wood=Empty<StardewValley.Object>();
        var stone=Empty<StardewValley.Object>();
        wood.displayName="Wood";
        stone.displayName="Stone";
        typeof(CarpenterMenu).GetField(nameof(CarpenterMenu.ingredients))!.SetValue(carpenter,new List<Item>{wood,stone});
        Begin(carpenter);
        var coop=new[]{"Coop","Houses 4 coop-dwelling\nanimals.","3 Days"};
        foreach(string field in coop)Text(field);
        Text("Wood");Text("Stone");
        Pages(carpenter,"coop",("建筑说明",coop),("所需材料",new[]{"Wood","Stone"}));

        var paint=Empty<BuildingPaintMenu>();
        var skin=Empty<BuildingSkinMenu>();
        var enter=Hook<Action<IClickableMenu>>("EnterChild");
        carpenter.SetChildMenu(paint);
        paint.SetChildMenu(skin);
        CheckThat(MenuLookup.Focus(carpenter)==skin,"deepest appearance menu");
        capture.Probe(batch,w,h,skin);
        Text("Coop");enter(paint);Text("Roof");
        CheckThat(!capture.HasText,"parent cannot supply child hint");
        enter(skin);Text("Select an appearance for your Coop.");
        CheckThat(capture.HasText,"appearance hint");
        Begin(skin);
        Text("Coop");enter(paint);Text("Roof");enter(skin);Text("Select an appearance for your Coop.");
        Pages(skin,"appearance",("谷语",new[]{"Select an appearance for your Coop."}));
        CheckThat(MenuLookup.Focus(carpenter)==skin&&paint.GetChildMenu()==skin,"child survives reader close");
        paint.SetChildMenu(null);
        CheckThat(MenuLookup.Focus(carpenter)==paint,"paint menu restored");
        Begin(paint);
        Text("Coop");enter(paint);Text("Roof");
        Pages(paint,"paint",("谷语",new[]{"Roof"}));
        carpenter.SetChildMenu(Empty<LetterViewerMenu>());
        CheckThat(!MenuLookup.Supports(MenuLookup.Focus(carpenter)),"leave unknown child to the game");
        foreach(var menu in new IClickableMenu[]{shop,Empty<ItemGrabMenu>(),Empty<StorageContainer>(),
            Empty<ItemListMenu>(),Empty<TutorialMenu>(),question})
            CheckThat(MenuLookup.Supports(menu,true),"event menu "+menu.GetType().Name);
        CheckThat(!MenuLookup.Supports(Empty<NamingMenu>(),true)&&!MenuLookup.Supports(Empty<StrengthGame>(),true),
            "leave event input and minigames alone");
        var foreign=Empty<DialogueBox>();
        CheckThat(!MenuLookup.Supports(foreign)&&MenuLookup.Supports(foreign,true,true)&&
            !MenuLookup.Supports(null,false,true)&&!MenuLookup.Supports(Empty<StrengthGame>(),true,true),
            "Chinese UI may open a reader on dialogue, never on the HUD or event minigame");
        foreign.transitioning=true;
        CheckThat(!MenuLookup.Supports(foreign,false,true),"skip transitioning dialogue in Chinese UI");
        foreach(var menu in new IClickableMenu[]{Empty<GeodeMenu>(),Empty<ForgeMenu>(),Empty<TailoringMenu>(),
            Empty<CraftingPage>(),Empty<ItemGrabMenu>(),Empty<JunimoNoteMenu>(),Empty<PondQueryMenu>()}){
            Begin(menu);
            Text("Instructions");Tip("Bait","Description");Text("Details");
            capture.End();
            CheckThat(capture.Lines.Count==4&&capture.Lines.Take(2).All(f=>f.Section.IsTip)&&
                capture.Lines.Select(f=>f.Section).Distinct().Count()==2,menu.GetType().Name+" keeps item separate");
        }
        var journal=Empty<QuestLog>();
        Begin(journal);
        for(int i=0;i<6;i++)Text($"Entry {i}",100,100+50*i);
        capture.End();
        Game1.uiViewport=new(0,0,640,480);
        var longPage=new ReadingMenu(new ModEntry(),art,lex,new Voice(),new ModOptions(),tr,null,capture,false);
        journal.SetChildMenu(longPage);
        void Window(int n,string last){
            canvas.Cmd.Clear();
            longPage.DrawContent(canvas);
            string shown=new(canvas.Cmd.Where(c=>c[1]>=32).Select(c=>glyphs.GetValueOrDefault((c[0],c[1]))).ToArray());
            CheckThat(shown.Contains(last)&&!shown.Contains("1/2"),"scroll within list "+last);
            File.WriteAllText($"art/long-{n}.json",JsonSerializer.Serialize(new{Bounds=new Area(0,0,640,480),canvas.Cmd}));
        }
        Window(1,"Entry3");
        int rightEdge=longPage.xPositionOnScreen+longPage.width-84;
        longPage.Pointer(SButton.MouseLeft,StudyAction.Word,rightEdge-24,longPage.yPositionOnScreen+28);
        Window(2,"Entry5");
        longPage.Pointer(SButton.MouseLeft,StudyAction.Word,rightEdge-72,longPage.yPositionOnScreen+28);
        Window(1,"Entry0");
        longPage.Command(StudyAction.Toggle,false);
        Console.WriteLine("Sections: fish shop x3, orders x2, missing cards, same labels, resize, bilingual records and related menus OK");
    }
}
