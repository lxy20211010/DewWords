using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.Json;
using DewWords;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

sealed partial class Check
{
    private static void FavoriteReaderTests(Artwork art,Lexicon lex,MenuTranslation translation)
    {
        string dir=Path.Combine(Path.GetTempPath(),"DewWords-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir,"global"));
        try{
            var data=new TestData(dir);
            FavoriteDialogue(art,lex,new Favorites(data,12,8,message=>throw new Exception(message)));
            var picture=new Check();
            var glyphs=ReadGlyphs();
            var name=new Entry("Vincent","name","文森特",0);
            var mark=FavoriteButton.Word(new Favorites(data,11,9,message=>throw new Exception(message)),111,name)!;
            var keys=StudyBindings.Default;
            keys=keys.With(true,keys.Gamepad.Bind(StudyAction.Slow,SButton.RightStick));
            foreach(bool pad in new[]{true,false}){
                var dock=pad?null:new StudyBar(art,keys,true,1280,2);
                var card=art.Place(name,new Area(600,420,80,32),1280,720,420,StudyControls.Label(keys,pad,StudyAction.Word),pad,
                    keys,mark,StudyControls.Label(keys,pad,StudyAction.Favorite),dock);
                picture.Cmd.Clear();
                art.Bubble(picture,name,card,mark);
                var read=card.Speaker;
                var star=mark.Bounds;
                CheckThat(read.Y==star.Y&&read.H==38&&star.H==38&&star.X-read.X-read.W==8,"word header button geometry");
                CheckThat(picture.Cmd.Count(c=>c[8]==0xf8bb65)==2,"two separate framed actions");
                string labels=new(picture.Cmd.Where(c=>c[1]>=32).Select(c=>glyphs[(c[0],c[1])]).ToArray());
                CheckThat(labels.Contains(pad?"X读词":"左键读词")&&labels.Contains(pad?"A收藏词":"F收藏词"),"word header labels");
                StudyAction Hit(int x)=>StudyBar.Click(x,star.Y+3,null,card,mark,null);
                CheckThat(Hit(read.X)==StudyAction.Word&&Hit(read.X+read.W)==StudyAction.Block&&Hit(star.X)==StudyAction.Favorite,
                    "only the visible button is clickable");
                if(pad)CheckThat(labels.Contains("R3慢读"),"pad guide follows the player's bindings");
                dock?.Attach(card.Bounds);
                dock?.Draw(picture,art,-1,-1);
                string file=pad?"word-actions":"word-actions-mouse";
                File.WriteAllText("art/"+file+".json",JsonSerializer.Serialize(new{card.Bounds,picture.Cmd}));
                picture.Cmd.Clear();
                art.Bubble(picture,name,card,mark,star.X+4,star.Y+4);
                CheckThat(picture.Cmd.Count(c=>c[8]==0xfff3bc)==1,"only hovered action is highlighted");
            }
            var small=art.Place(name,new Area(45,155,42,18),310,200,150,"中键",favorite:mark,favoriteKey:"侧键1");
            var button=mark.Bounds;
            CheckThat(small.Speaker.H==24&&button.H==24&&button.X-small.Speaker.X-small.Speaker.W==4,
                "compact header scales both buttons together");
            StudyAction Rebound(SButton key,StudyAction action,Area target)=>
                StudyBar.Click(key,action,target.X+3,target.Y+3,null,small,mark,null);
            CheckThat(Rebound(SButton.MouseMiddle,StudyAction.Word,small.Speaker)==StudyAction.Word&&
                Rebound(SButton.MouseX1,StudyAction.Favorite,button)==StudyAction.Favorite&&
                Rebound(SButton.MouseX1,StudyAction.Favorite,small.Speaker)==StudyAction.Block&&
                Rebound(SButton.MouseRight,StudyAction.Translate,small.Speaker)==StudyAction.None,"mapped buttons respect visible actions");
            var capture=new MenuCapture();
            var option=new ModOptions{VoiceEnabled=false};
            var section=new MenuSection("物品说明",Tip:1,Rewrap:true);
            const string first="Could you drop off two eggs?";
            const string second="I'll water the crops.";
            capture.Lines.Add(new("Artichoke",section));
            capture.Lines.Add(new("Vegetable",section));
            capture.Lines.Add(new(first+"\n"+second,section));
            foreach(var (w,h) in new[]{(310,200),(450,320),(640,480),(930,616),(1280,720)}){
                Game1.uiViewport=new(0,0,w,h);
                var saved=new Favorites(data,10,w,message=>throw new Exception(message));
                var longWord=new Entry("extraordinarily","adv.","格外，非常，极其",0,"超出常规地，异常地","用来强调程度",Ipa:"/ˌɛkstrəˈɔrdəˌnɛrəli/");
                var favorite=FavoriteButton.Word(saved,111,longWord)!;
                foreach(bool pad in new[]{false,true}){
                    var dock=pad?null:new StudyBar(art,StudyBindings.Default,true,w,w>=640?2:1);
                    foreach(int edge in new[]{0,w-26}){
                        var card=art.Place(longWord,new Area(edge,h/2,26,26),w,h,h/2,pad?"RT":"OemOpenBrackets",
                            pad,favorite:favorite,favoriteKey:pad?"LT":"MouseMiddle",dock:dock);
                        picture.Cmd.Clear();
                        art.Bubble(picture,longWord,card,favorite);
                        if(dock!=null){
                            dock.Attach(card.Bounds);
                            dock.Draw(picture,art,-1,-1);
                        }
                        CheckThat(picture.Cmd.All(c=>c[4]>=0&&c[5]>=0&&c[4]+c[6]<=w&&c[5]+c[7]<=h),
                            $"long word, buttons and star {w} {pad} {edge}");
                        CheckThat(card.Speaker.X+card.Speaker.W<favorite.Bounds.X&&card.Speaker.W>0,"independent star and speaker");
                    }
                }
                var day=new ListeningDay(111);
                var reader=new ReadingMenu(new ModEntry(),art,lex,new Voice(),option,translation,day,capture,true,saved);
                var chest=(ItemGrabMenu)FormatterServices.GetUninitializedObject(typeof(ItemGrabMenu));
                chest.SetChildMenu(reader);
                string Draw(string name){
                    picture.Cmd.Clear();
                    reader.DrawContent(picture);
                    CheckThat(picture.Cmd.All(c=>c[4]>=0&&c[5]>=0&&c[4]+c[6]<=w&&c[5]+c[7]<=h),"favorite outside viewport "+name+w);
                    if(w is 310 or 1280)File.WriteAllText($"art/favorite-{name}-{w}.json",JsonSerializer.Serialize(new{w,h,picture.Cmd}));
                    return new string(picture.Cmd.Where(c=>c[1]>=32).Select(c=>glyphs[(c[0],c[1])]).ToArray());
                }
                void Press(SButton key)=>reader.Command(StudyControls.Resolve(key,option),StudyControls.Pad(key));
                void ClickStar(){
                    var star=picture.Cmd.Single(c=>c[1]==16&&c[2]==13);
                    reader.Pointer(SButton.MouseLeft,StudyAction.Word,star[4]+1,star[5]+1);
                }
                CheckThat(Draw("word").Contains("A收藏词")&&saved.Items.Count==0,"no automatic favorite");
                Press(SButton.RightTrigger);
                CheckThat(Draw("translation").Contains("A收藏句"),"sentence action");
                ClickStar();
                CheckThat(saved.Items.Single() is {IsWord:false,English:"Artichoke",Chinese:"洋蓟"},"one field, no whole tooltip");
                CheckThat(Draw("saved").Contains("F已收藏"),"device switch, saved state");
                Press(SButton.Escape);
                for(int i=0;i<4;i++)Press(SButton.DPadRight);
                Press(SButton.ControllerA);
                CheckThat(saved.Items[0] is {IsWord:true,English:"drop off",Context:first,Day:111},"wrapped phrase and original context");
                Draw("phrase");
                ClickStar();
                CheckThat(saved.Items.Count==1&&saved.CanUndo,"click on word star removes only word");
                for(int i=0;i<4;i++)Press(SButton.Right);
                Press(SButton.MouseRight);
                Press(SButton.F);
                CheckThat(saved.Items[0] is {IsWord:false,English:second,Chinese:null},"save selected sentence, no glossary or adjacent field");
                int writes=data.Writes;
                var sink=new Count();
                for(int i=0;i<500;i++)reader.DrawContent(sink);
                long start=GC.GetAllocatedBytesForCurrentThread();
                for(int i=0;i<20000;i++)reader.DrawContent(sink);
                CheckThat(start==GC.GetAllocatedBytesForCurrentThread()&&data.Writes==writes,"favorite caption idle cost");
                Press(SButton.Escape);
                if(w==1280){
                    Press(SButton.DPadLeft);
                    var page=(Page)typeof(ReadingMenu).GetField("page",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(reader)!;
                    var point=page.Marks[1].Box;
                    reader.Pointer(SButton.MouseLeft,StudyAction.Favorite,point.X+2,point.Y+2);
                    CheckThat(saved.Items[0] is {IsWord:true,English:"Vegetable"},"rebound click must follow the cursor after using the pad");
                    reader.Pointer(SButton.MouseLeft,StudyAction.Favorite,0,0);
                    CheckThat(saved.Items.Count==3,"click outside must not favorite a stale selection");
                    Draw("remap");
                    var icon=picture.Cmd.Single(c=>c[1]==16&&c[2]==13);
                    reader.Pointer(SButton.MouseX1,StudyAction.Favorite,icon[4]+1,icon[5]+1);
                    CheckThat(saved.Items.Count==2,"side button on the favorite must use the selected word");
                }
                Press(SButton.RightStick);
                CheckThat(chest.GetChildMenu()==null&&saved.Items.Count==2,"favorite input never advances game menu");
            }
            Console.WriteLine("Favorites: menu source, phrase, sentence, keyboard, click, controller, 5 viewports, 20k caption draws 0 B.");
        }finally{Directory.Delete(dir,true);}
    }
    private sealed class ReaderPointer:InputState
    {
        internal MouseState State;
        public override MouseState GetMouseState()=>State;
    }
    private static void FavoriteDialogue(Artwork art,Lexicon lex,Favorites saved)
    {
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        static T Empty<T>()=>(T)FormatterServices.GetUninitializedObject(typeof(T));
        var mod=new ModEntry();
        var album=Empty<Gramophone>();
        typeof(Gramophone).GetProperty("Today",flags)!.SetValue(album,new ListeningDay(11));
        var box=Empty<DialogueBox>();
        box.x=50;box.y=400;box.width=1000;box.height=230;box.characterIndexInDialogue=60;
        box.characterDialogue=Empty<Dialogue>();
        const string text="Ready? Could you drop off two eggs? Thank you!";
        box.characterDialogue.dialogues=new(){new DialogueLine(text,()=>throw new Exception("advanced dialogue"))};
        box.characterDialoguesBrokenUp=new();
        box.characterDialoguesBrokenUp.Push("drop off two eggs?");
        var input=InputFor(Activator.CreateInstance(typeof(Mod).Assembly.GetType("StardewModdingAPI.Framework.Input.SInputState")!)!);
        void Set(string name,object value)=>typeof(ModEntry).GetField(name,flags)!.SetValue(mod,value);
        T Get<T>(string name)=>(T)typeof(ModEntry).GetField(name,flags)!.GetValue(mod)!;
        Set("config",new ModOptions());Set("gramophone",album);Set("menus",Empty<MenuLookup>());
        Set("lex",lex);Set("art",art);Set("favorites",saved);Set("voice",new Voice());
        // The public setter calls Farmer.Halt, which requires a live player sprite.
        var menu=typeof(Game1).GetField("_activeClickableMenu",BindingFlags.NonPublic|BindingFlags.Static)!;
        var old=Game1.activeClickableMenu;
        var options=Game1.options;
        var mouse=Game1.input;
        float zoom=Game1.game1.zoomModifier;
        try{
            Game1.options=Empty<Options>();
            Game1.options.setControlsToDefault();
            Game1.options.showPortraits=true;
            Game1.uiViewport=new(0,0,1280,720);
            menu.SetValue(null,box);
            Set("sw",1280);Set("sh",720);
            typeof(ModEntry).GetMethod("MapPage",flags)!.Invoke(mod,new object[]{box});
            var page=Get<Page>("page");
            var press=typeof(ModEntry).GetMethod("NativeInput",flags)!.CreateDelegate<Func<SButton,Page,IInputHelper,bool>>(mod);
            CheckThat(!press(SButton.ControllerA,page,input)&&!press(SButton.F,page,input)&&
                !input.IsSuppressed(SButton.ControllerA)&&saved.Items.Count==0,"passive hover must not intercept game input");
            Get<Selection>("selection").Set(0);
            CheckThat(press(SButton.ControllerA,page,input)&&input.IsSuppressed(SButton.ControllerA)&&
                saved.Items.Single() is {English:"drop off",IsWord:true,Context:"Could you drop off two eggs?"},"dialogue phrase spans screens");
            CheckThat(press(SButton.RightTrigger,page,input)&&press(SButton.F,page,input)&&
                saved.Items[0] is {English:"Could you drop off two eggs?",IsWord:false},"favorite full sentence, not next dialogue");
            // Physical mouse coordinates pass through the game's own UI scale conversion.
            var pointer=new ReaderPointer();
            Game1.input=pointer;
            Game1.game1.zoomModifier=1;
            Game1.options.baseUIScale=1.5f;
            void Click(int x,int y){
                pointer.State=new((int)Math.Ceiling(x*1.5),(int)Math.Ceiling(y*1.5),0,0,0,0,0,0);
                CheckThat(press(SButton.MouseLeft,page,input)&&input.IsSuppressed(SButton.MouseLeft),"suppress native click");
            }
            var caption=Get<TranslationPanel>("caption");
            var nav=caption.Navigation;
            Click(nav.X+4,nav.Y+4);
            CheckThat(Get<TranslationPanel?>("caption")==null,"click to return to native word");
            var bar=Get<StudyBar>("bar");
            var star=Get<FavoriteButton>("wordStar");
            var panel=art.Place(page.Lookup(0),page.Anchor(0),1280,720,box.y,"左键",favorite:star,favoriteKey:"F",dock:bar);
            Set("panel",panel);
            CheckThat(star.Bounds.X>=panel.Speaker.X+panel.Speaker.W&&star.Bounds.X+star.Bounds.W<=panel.X+panel.W,
                "word favorite to the right of the speaker");
            void ClickBar(StudyAction action){
                bar.Attach(Get<TranslationPanel?>("caption")?.Bounds??panel.Bounds);
                CheckThat(bar.Y>0&&bar.Y<720,"visible native buttons");
                Click(Enumerable.Range(0,1280).First(x=>bar.Hit(x,bar.Y+4)==action),bar.Y+4);
            }
            var voice=Get<Voice>("voice");
            voice.Volume=0;
            ClickBar(StudyAction.Page);
            CheckThat(Get<Selection>("selection").SpeechIndex(StudyAction.Slow)==-1,"native page request");
            ClickBar(StudyAction.Word);
            CheckThat(Get<Selection>("selection").SpeechIndex(StudyAction.Slow)==0,"native word request");
            ClickBar(StudyAction.Translate);
            CheckThat(Get<TranslationPanel?>("caption")!=null,"native translate button");
            ClickBar(StudyAction.Page);
            ClickBar(StudyAction.Slow);
            CheckThat(Get<TranslationPanel?>("caption")!=null&&Get<Selection>("selection").SpeechIndex(StudyAction.Slow)==-1,
                "native translated page and slow replay preserve the caption");
            ClickBar(StudyAction.Back);
            CheckThat(Get<Selection>("selection").Active&&Get<TranslationPanel?>("caption")==null,"native layered back");
            ClickBar(StudyAction.Back);
            CheckThat(!Get<Selection>("selection").Active&&!press(SButton.MouseLeft,page,input),"passive mouse passthrough");
            Get<Selection>("selection").Set(0);
            box.characterDialoguesBrokenUp.Push("Thank you!");
            CheckThat(!press(SButton.ControllerA,page,input)&&saved.Items.Count==2,"old selection invalid on a new page");
            Console.WriteLine("Favorites: native dialogue A/F passthrough, locked suppression, split page and stale input OK.");
        }finally{menu.SetValue(null,old);Game1.options=options;Game1.input=mouse;Game1.game1.zoomModifier=zoom;}
    }
}
