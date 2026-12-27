using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.Json;
using DewWords;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

sealed partial class Check
{
    private static void ToolbarTests(Artwork art,Lexicon lex,MenuTranslation tr)
    {
        const BindingFlags fields=BindingFlags.NonPublic|BindingFlags.Static;
        static T Empty<T>()=>(T)FormatterServices.GetUninitializedObject(typeof(T));
        static T Hook<T>(string name) where T:Delegate=>typeof(MenuCapture).GetMethod(name,fields)!.CreateDelegate<T>();
        var enter=Hook<Action<SpriteBatch,Item?>>("EnterTip");
        var exit=Hook<Action<SpriteBatch,int>>("ExitTip");
        var draw=Hook<Action<SpriteBatch,SpriteFont,object,Vector2,Color>>("PlainText");
        var batch=Empty<SpriteBatch>();
        var font=Empty<SpriteFont>();
        font.LineSpacing=24;
        var canvas=new Check();
        var lookup=new ToolbarLookup();
        var bar=Empty<Toolbar>();
        var fruit=new StardewValley.Object{ItemId="414",Quality=2,Stack=1};
        var wood=new StardewValley.Object{ItemId="388",Stack=3};
        var player=typeof(Game1).GetField("_player",fields)!;
        var active=typeof(Game1).GetField("_activeClickableMenu",fields)!;
        var oldMenu=Game1.activeClickableMenu;
        var oldPlayer=player.GetValue(null);
        var oldOptions=Game1.options;
        bool visible=Game1.wasMouseVisibleThisFrame;
        var settings=new ModOptions();
        var input=InputFor(Activator.CreateInstance(typeof(Mod).Assembly.GetType("StardewModdingAPI.Framework.Input.SInputState")!)!);
        var farmer=Empty<Farmer>();
        typeof(Farmer).GetField("netItems")!.SetValue(farmer,
            new Netcode.NetRef<StardewValley.Inventories.Inventory>(new(){fruit,wood}));
        string[] lines={"Crystal Fruit","Fruit","A delicate fruit that\npops up from the snow.","+113 Energy","+50 Health","225g"};
        void Draw(string s,int y=100)=>draw(batch,font,s,new(665,y),Color.White);
        void Hover(Point mouse)=>lookup.Hover(bar,mouse,batch,false);
        MenuCapture? Hit(Point mouse,SButton key)=>lookup.Target(mouse,key,settings,settings.Bindings,input);
        try{
            Game1.options=Empty<Options>();
            Game1.options.setControlsToDefault();
            Game1.wasMouseVisibleThisFrame=true;
            player.SetValue(null,farmer);
            Game1.uiViewport=new(0,0,1280,720);
            var slot=new Rectangle(570,640,64,64);
            var other=new Rectangle(634,640,64,64);
            bar.buttons=new(){new(slot,"0"),new(other,"1")};
            bar.hoverItem=fruit;
            Hover(slot.Center);
            Draw("Wed. 3");
            enter(batch,wood);Draw("Other tooltip");exit(batch,-1);
            enter(batch,fruit);
            for(int i=0;i<lines.Length-1;i++){Draw(lines[i],128+i*56);Draw(lines[i],130+i*56);}
            Draw("225",460);
            exit(batch,225);
            Draw("Farm");
            bar.hoverItem=null;
            lookup.End(art,canvas,"Q");
            lookup.FinishFrame();
            var tip=Hit(slot.Center,SButton.Q)!;
            CheckThat(tip!=null&&tip.Lines.Select(f=>f.Text).SequenceEqual(lines)&&
                tip.Lines.All(f=>f.Section is {Title:"物品说明",IsTip:true}),"only visible toolbar item, stats and price");
            CheckThat(Hit(slot.Center,SButton.RightStick)==tip&&Hit(slot.Center,SButton.LeftTrigger)==null&&
                Hit(slot.Center,SButton.MouseLeft)==null&&Hit(slot.Center,SButton.MouseRight)==null&&
                Hit(other.Center,SButton.Q)==null,"native slot clicks, trigger and stale item pass through");
            var custom=settings with{Bindings=settings.Bindings.With(true,
                settings.Bindings.Gamepad.Bind(StudyAction.Toggle,SButton.LeftTrigger))};
            Game1.options.cancelButton=new[]{new InputButton(Microsoft.Xna.Framework.Input.Keys.Q)};
            var effective=StudyControls.ForMenu(custom,null);
            MenuCapture? Key(SButton key)=>lookup.Target(slot.Center,key,custom,effective,input);
            CheckThat(Key(SButton.Q)==null&&Key(SButton.F10)==tip&&Key(SButton.LeftTrigger)==null&&
                Key(SButton.RightStick)==tip&&effective.Gamepad.Slow==SButton.LeftTrigger,"toolbar fallback and slow key");
            Game1.options.setControlsToDefault();
            var cmd=canvas.Cmd.Single();
            var sign=new Point(cmd[4]+cmd[6]/2,cmd[5]+cmd[7]/2);
            void Travel(Rectangle from,Point to){
                int steps=Math.Abs(from.Center.Y-to.Y);
                for(int i=1;i<=steps;i++){
                    var p=new Point(from.Center.X+(to.X-from.Center.X)*i/steps,
                        from.Center.Y+(to.Y-from.Center.Y)*i/steps);
                    bar.hoverItem=from.Contains(p)?fruit:null;
                    Hover(p);
                    CheckThat(lookup.Pending,"direct path crossed a neighboring slot "+p);
                }
                CheckThat(Hit(to,SButton.MouseLeft)!=null,"sign click after diagonal handoff");
            }
            Travel(slot,sign);
            var bridge=new Point(slot.Center.X-4,slot.Y-3);
            Hover(bridge);
            CheckThat(lookup.Pending&&Hit(bridge,SButton.MouseLeft)==null,"pointer path does not consume clicks");
            Hover(sign);
            CheckThat(Hit(sign,SButton.MouseLeft)==tip,"reachable sign after vanilla clears hover");
            var day=new ListeningDay(1);
            var reader=new ReadingMenu(new ModEntry(),art,lex,new Voice(),settings,tr,day,tip!,false);
            active.SetValue(null,reader);
            CheckThat(MenuLookup.Active==reader&&!MenuLookup.Supports(reader),"standalone reader handles input without nesting");
            reader.Command(StudyAction.Translate,false);
            canvas.Cmd.Clear();
            reader.DrawContent(canvas);
            File.WriteAllText("art/toolbar.json",JsonSerializer.Serialize(new{Bounds=new Area(0,0,1280,720),canvas.Cmd}));
            CheckThat(day.Finish()!.Lines.Single().Chinese=="水晶果\n水果\n一种在冬天出现的美味水果。\n+113 能量\n+50 生命值\n225 金","standalone item translation");
            active.SetValue(null,null);
            // Inspect slot 0 while holding slot 1. Pointer actions on the preview are inert.
            typeof(Farmer).GetField("currentToolIndex",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(farmer,new Netcode.NetInt(1));
            var preview=lookup.Preview();
            var study=new ReadingMenu(new ModEntry(),art,lex,new Voice(),settings,tr,null,tip!,false,toolbar:preview);
            foreach(var (w,h) in new[]{(310,200),(310,262),(480,320),(640,480),(800,600),(1280,720),(2560,1440)}){
                Game1.uiViewport=new(0,0,w,h);
                study.gameWindowSizeChanged(default,new Rectangle(0,0,w,h));
                var frame=preview.Bounds;
                if(h==200){CheckThat(frame.W==0,"tiny window prioritizes text");continue;}
                CheckThat(frame.X>=0&&frame.X+frame.W<=w&&frame.Y+frame.H<h&&
                    preview.Slot(11).X+preview.Slot(11).W==frame.X+frame.W-16,"whole row fits");
                canvas.Cmd.Clear();
                preview.Highlight(canvas);
                var target=preview.Slot(0);
                CheckThat(canvas.Cmd.Count>0&&canvas.Cmd.All(c=>c[4]>=target.X&&c[4]+c[6]<=target.X+target.W&&
                    c[5]>=frame.Y&&c[5]+c[7]<=frame.Y+frame.H),"highlight follows hovered slot, not equipped slot");
                foreach(bool pad in new[]{false,true}){
                    study.Command(StudyAction.Translate,pad);
                    canvas.Cmd.Clear();
                    study.DrawContent(canvas);
                    CheckThat(canvas.Cmd.All(c=>c[5]>=0&&c[5]+c[7]<=frame.Y),"toolbar covers reader "+w+" "+pad);
                    study.Pointer(SButton.MouseRight,StudyAction.Translate,target.X+2,target.Y+2);
                    study.Pointer(SButton.MouseLeft,StudyAction.Back,preview.Slot(1).X+2,target.Y+2);
                    var after=new Check();
                    study.DrawContent(after);
                    CheckThat(after.Cmd.Count==canvas.Cmd.Count&&after.Cmd.Zip(canvas.Cmd).All(p=>p.First.SequenceEqual(p.Second)),
                        "preview changed the translation");
                    study.Command(StudyAction.Back,pad);
                    canvas.Cmd.Clear();
                    study.DrawContent(canvas);
                    CheckThat(canvas.Cmd.All(c=>c[5]>=0&&c[5]+c[7]<=frame.Y),"toolbar covers word "+w+" "+pad);
                }
            }
            Game1.uiViewport=new(0,0,1280,720);
            CheckThat(farmer.CurrentToolIndex==1&&farmer.Items[0]==fruit&&farmer.Items[1]==wood&&fruit.Stack==1&&wood.Stack==3,"preview changed inventory");
            var same=new ToolbarPreview(farmer.Items,1,1);
            same.Resize(1280,720);
            canvas.Cmd.Clear();
            same.Highlight(canvas);
            CheckThat(canvas.Cmd[0][4]>same.Slot(1).X,"leave equipped border visible on hovered slot");
            bar.hoverItem=fruit;
            var sink=new Count();
            for(int i=0;i<200;i++)preview.Highlight(sink);
            long markerStart=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<20000;i++)preview.Highlight(sink);
            CheckThat(GC.GetAllocatedBytesForCurrentThread()==markerStart,"preview marker allocation");
            Console.WriteLine("Read-only toolbar: viewport changes, pointer isolation, pad and mouse, 20k highlights 0 B.");
            void Frame(){Hover(slot.Center);lookup.End(art,sink,"Q");lookup.FinishFrame();}
            for(int i=0;i<200;i++)Frame();
            long start=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<20000;i++)Frame();
            long bytes=GC.GetAllocatedBytesForCurrentThread()-start;
            CheckThat(bytes==0&&Hit(slot.Center,SButton.Q)==tip,"steady toolbar allocation or recapture "+bytes);
            lookup.End(null,sink,"Q");
            CheckThat(Hit(sign,SButton.MouseLeft)==null&&Hit(slot.Center,SButton.Q)==tip,"hidden sign has no hit target");
            fruit.Quality=1;
            CheckThat(Hit(slot.Center,SButton.Q)==null,"quality changed before input");
            bar.hoverItem=wood;
            Hover(other.Center);
            enter(batch,wood);Draw("Wood");Draw("999");exit(batch,-1);
            lookup.End(art,sink,"Q");
            CheckThat(Hit(other.Center,SButton.Q)?.Lines.Single().Text=="Wood","fresh slot and no hidden price");
            farmer.Items[1]=fruit;
            CheckThat(Hit(other.Center,SButton.Q)==null,"inventory rotated before input");
            bar.hoverItem=null;
            Hover(Point.Zero);
            CheckThat(!lookup.Pending,"leave hover");
            // A tooltip clamped against the right edge leaves less horizontal room.
            foreach(int y in new[]{16,640}){
                var last=new Rectangle(960,y,64,64);
                bar.buttons[0].bounds=last;
                bar.hoverItem=fruit;
                Hover(last.Center);
                enter(batch,fruit);draw(batch,font,"Crystal Fruit",new(892,100),Color.White);exit(batch,-1);
                canvas.Cmd.Clear();
                lookup.End(art,canvas,"Q");
                var c=canvas.Cmd.Single();
                CheckThat(c[4]+c[6]<892,"right-edge tooltip clearance");
                Travel(last,new(c[4]+c[6]/2,c[5]+c[7]/2));
                lookup.Clear();
            }
            bar.buttons[0].bounds=slot;
            bar.hoverItem=fruit;
            lookup.Hover(bar,slot.Center,batch,true);
            enter(batch,fruit);Draw("水晶果");exit(batch,-1);
            canvas.Cmd.Clear();
            lookup.End(art,canvas,"Q");
            lookup.FinishFrame();
            CheckThat(canvas.Cmd.Count==0&&Hit(slot.Center,SButton.Q)==null,"no lookup on Chinese-only tooltip");
            start=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<20000;i++){
                lookup.Hover(bar,slot.Center,batch,true);
                enter(batch,fruit);Draw("水晶果");exit(batch,-1);
                lookup.End(art,sink,"Q");lookup.FinishFrame();
            }
            CheckThat(lookup.Pending&&GC.GetAllocatedBytesForCurrentThread()==start,"negative tooltip was not cached");
            lookup.FinishFrame();
            CheckThat(!lookup.Pending,"no stale sign when the HUD is skipped");
            foreach(var (w,h) in new[]{(310,200),(640,480),(1280,720),(2560,1440)})
            foreach(int top in new[]{4,h-68}){
                var button=art.Hint(sink,w,h,"Q",new(w-72,top,64,64),w-6);
                CheckThat(button.W>0&&button.X>=0&&button.X+button.W<=w&&button.Y>=0&&button.Y+button.H<=h&&
                    (top==4?button.Y>=top+64:button.Y+button.H<=top),"toolbar position "+w+" "+top);
            }
            Console.WriteLine("Toolbar: six fields, standalone reader, fallback keys, diagonal handoff, invalidation, 20k each EN/ZH hovers 0 B.");
        }finally{
            lookup.Clear();
            active.SetValue(null,oldMenu);
            player.SetValue(null,oldPlayer);
            Game1.wasMouseVisibleThisFrame=visible;
            Game1.options=oldOptions;
        }
    }
}
