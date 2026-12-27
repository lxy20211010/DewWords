using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.Json;
using DewWords;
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
                    Press(SButton.F);
                }
                Press(SButton.RightStick);
                CheckThat(chest.GetChildMenu()==null&&saved.Items.Count==2,"favorite input never advances game menu");
            }
            Console.WriteLine("Favorites: menu source, phrase, sentence, keyboard, click, controller, 5 viewports, 20k caption draws 0 B.");
        }finally{Directory.Delete(dir,true);}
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
            box.characterDialoguesBrokenUp.Push("Thank you!");
            CheckThat(!press(SButton.ControllerA,page,input)&&saved.Items.Count==2,"old selection invalid on a new page");
            Console.WriteLine("Favorites: native dialogue A/F passthrough, locked suppression, split page and stale input OK.");
        }finally{menu.SetValue(null,old);Game1.options=options;}
    }
}
