using System;
using System.Diagnostics;
using System.Linq;
using System.Linq.Expressions;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using DewWords;

sealed partial class Check
{
    static void PadTests(Artwork art,Sample demo,Lexicon lex)
    {
        var scroll=new MenuScroll();
        CheckThat(!scroll.StartsGesture(1,0)&&!scroll.StartsGesture(0,1)&&!scroll.StartsGesture(-1,2),"ignore stick tilt");
        CheckThat(scroll.StartsGesture(-240,10),"first trackpad movement");
        for(int t=20;t<=450;t+=10)CheckThat(!scroll.StartsGesture(-120,t),"coalesce momentum");
        CheckThat(scroll.StartsGesture(120,455)&&!scroll.StartsGesture(240,500),"reverse immediately");
        CheckThat(scroll.StartsGesture(120,700)&&new MenuScroll().StartsGesture(120,701),"separate gestures and menus");
        if(!OperatingSystem.IsMacOS())CheckThat(scroll.Accept(120)&&scroll.Accept(120),"unfiltered mouse wheel");
        var pad=new Selection();
        var p=demo.Sheet;
        var options=new ModOptions();
        StudyAction Key(SButton b)=>StudyControls.Resolve(b,options);
        foreach(var (button,key,action) in new[]{
            (SButton.RightStick,SButton.F10,StudyAction.Toggle),
            (SButton.ControllerB,SButton.Escape,StudyAction.Back),
            (SButton.LeftShoulder,SButton.PageUp,StudyAction.Previous),
            (SButton.RightShoulder,SButton.PageDown,StudyAction.Next),
            (SButton.DPadUp,SButton.Up,StudyAction.Up),
            (SButton.DPadDown,SButton.Down,StudyAction.Down),
            (SButton.DPadLeft,SButton.Left,StudyAction.Left),
            (SButton.DPadRight,SButton.Right,StudyAction.Right),
            (SButton.ControllerX,SButton.F7,StudyAction.Word),
            (SButton.RightTrigger,SButton.F9,StudyAction.Translate)}){
            CheckThat(Key(button)==action&&Key(key)==action,action+" parity");
            options.ControllerEnabled=false;
            CheckThat(Key(button)==StudyAction.None&&Key(key)==action,"controller disabled "+action);
            options.ControllerEnabled=true;
        }
        CheckThat(Key(SButton.LeftTrigger)==StudyAction.Slow&&Key(SButton.ControllerY)==StudyAction.Page,"LT and Y");
        CheckThat(Key(SButton.ControllerA)==StudyAction.Favorite&&Key(SButton.F)==StudyAction.Favorite&&
            Key(SButton.LeftThumbstickDown)==StudyAction.None,"favorite without confirm or stick navigation");
        foreach(var key in new[]{options.ReadKey,options.TranslationKey}){
            var custom=options.Bindings.With(false,options.Bindings.Keyboard.Bind(StudyAction.Favorite,key));
            CheckThat(StudyControls.Resolve(key,options,active:custom)==StudyAction.Favorite&&
                StudyControls.Resolve(key,options,active:custom,passive:true)==Key(key),"passive legacy shortcut survives favorite rebind");
        }
        var albumKeys=options with{ReadKey=SButton.F,ToggleKey=SButton.Z};
        CheckThat(StudyControls.AlbumKey(albumKeys,false)==SButton.G&&StudyControls.AlbumKey(albumKeys,true)==SButton.U,
            "album avoids legacy speech and toggle keys");
        CheckThat(Key(SButton.None)==StudyAction.None,"empty trigger echo");
        options.MenuKey=SButton.F11;
        CheckThat(Key(SButton.F11)==StudyAction.Toggle&&Key(SButton.F10)==StudyAction.None,"remapped opening key");
        pad.Set(0);
        pad.Move(StudyAction.Right,p,8);CheckThat(pad.Index==0,"partial next");
        pad.Move(StudyAction.Right,p,15);CheckThat(pad.Index==1,"next word");
        pad.Move(StudyAction.Right,p,15);CheckThat(pad.Index==1,"partial phrase");
        pad.Set(-1);
        CheckThat(pad.SpeechIndex(StudyAction.Word)==-1&&pad.SpeechIndex(StudyAction.Slow,2)==-1,"no word: repeat page");
        CheckThat(pad.SpeechIndex(StudyAction.Word,2)==2&&pad.SpeechIndex(StudyAction.Slow,2)==2&&!pad.Active,"passive hover");
        pad.Set(2);
        CheckThat(pad.SpeechIndex(StudyAction.Slow,4)==2,"locked word takes priority");
        CheckThat(pad.SpeechIndex(StudyAction.Page)==-1&&pad.SpeechIndex(StudyAction.Slow)==-1,"slow repeats page");
        CheckThat(p.Lookup(pad.Index).Head=="drop off","initial phrase");
        CheckThat(pad.Move(Key(SButton.Right),p,999)&&pad.Index==4&&pad.SpeechIndex(StudyAction.Slow)==4,"skip phrase");
        pad.Move(Key(SButton.DPadLeft),p,999);CheckThat(pad.Index==2,"back phrase");
        pad.Move(Key(SButton.Down),p,999);CheckThat(pad.Index>=6,"next line");
        pad.Move(Key(SButton.DPadUp),p,999);CheckThat(pad.Index==2,"return column");
        pad.Set(0);CheckThat(!pad.Move(StudyAction.Left,p,999),"left bound");
        pad.Set(p.Marks.Count-1);CheckThat(!pad.Move(StudyAction.Right,p,999),"right bound");
        pad.Set(2);
        foreach(int width in new[]{310,360,420,724,924}){
            var sample=new Sample(art,lex,width,480);
            foreach(var m in sample.Sheet.Marks){
                int n=sample.Sheet.Hit(m.Box.X+1,m.Box.Y+1,999);
                foreach(string key in new[]{"","X"}){
                    var l=art.Place(sample.Sheet.Lookup(n),sample.Sheet.Anchor(n),width,480,sample.Y,key,true);
                    CheckThat(l.X>=0&&l.X+l.W<=width&&l.Y>=0&&l.Y+l.H<=480,"outside pad frame");
                    CheckThat(art.Length(l.Guide,l.GuideScale)+52<=l.W,"guide width");
                }
            }
        }
        foreach(int width in new[]{420,740,1100,1300}){
            var wrapped=new Page(Sample.Lines,10,100,width,new EnglishMetrics(3),lex);
            int terms=0;
            for(int n=0;n<wrapped.Marks.Count;){
                int next=wrapped.StepWord(n,1,999);
                CheckThat(wrapped.Visible(n,999),"navigation landed in phrase");
                terms++;
                int col=int.MinValue;
                int down=wrapped.StepLine(n,1,999,ref col,out int focus);
                CheckThat(down==n||wrapped.Anchor(focus).Y>wrapped.Marks[n].Box.Y,"bad row");
                if(width==420&&n==0){
                    CheckThat(down==2&&focus==3,"wrapped phrase, second segment");
                    CheckThat(wrapped.StepLine(focus,-1,999,ref col,out _)==0,"return via wrapped phrase");
                }
                if(next==n)break;
                CheckThat(next>n&&wrapped.StepWord(next,-1,999)==n,"backtrack");
                n=next;
            }
            CheckThat(terms==11,"native layout lost entries");
        }
        var split=new Page("I drop off eggs",10,100,100,new SplitMetrics(),lex);
        CheckThat(split.Marks[1].Box.Y!=split.Marks[2].Box.Y&&split.StepWord(1,1,999)==3&&split.StepWord(3,-1,999)==1,"wrapped phrase");
        var noop=new Count();
        var panel=art.Place(p.Lookup(2),p.Anchor(2),924,486,demo.Y,"X",true);
        for(int run=0;run<2;run++){
            long bytes=GC.GetAllocatedBytesForCurrentThread(),t=Stopwatch.GetTimestamp();
            for(int k=0;k<200000;k++){
                pad.Move(Key((k&1)==0?SButton.DPadDown:SButton.DPadUp),p,999);
                art.Bubble(noop,p.Lookup(2),panel);
            }
            var elapsed=Stopwatch.GetTimestamp()-t;
            long allocated=GC.GetAllocatedBytesForCurrentThread()-bytes;
            if(run>0){
                Console.WriteLine($"Resolve input + move row + draw to dummy 200k: {elapsed*1000d/Stopwatch.Frequency:F2}ms {allocated} bytes checksum {noop.N}");
                CheckThat(allocated==0,"pad allocations");
            }
        }
        Console.WriteLine("input parity, scope, typewriter, phrases, row navigation, speech, geometry OK");
    }
    sealed class SplitMetrics:IMetrics
    {
        public int Height=>20;
        public bool Wrap(string s,int i,int x,int width)=>i==6;
        public float Step(string s,int i)=>8;
    }
    static IInputHelper InputFor(object state)
    {
        var helperType=typeof(Mod).Assembly.GetType("StardewModdingAPI.Framework.ModHelpers.InputHelper")!;
        var input=(IInputHelper)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(helperType);
        var getter=helperType.GetField("CurrentInputState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
        getter.SetValue(input,Expression.Lambda(getter.FieldType,Expression.Constant(state,state.GetType())).Compile());
        return input;
    }
    // Feed synthetic MonoGame input through the installed API's actual override machinery.
    static void TestSMAPI(){
        var type=typeof(Mod).Assembly.GetType("StardewModdingAPI.Framework.Input.SInputState")!;
        var names=new[]{SButton.DPadLeft,SButton.DPadRight,SButton.DPadUp,SButton.DPadDown,SButton.ControllerX,SButton.ControllerY,
            SButton.LeftShoulder,SButton.RightShoulder,SButton.RightTrigger,SButton.ControllerA,SButton.ControllerB,SButton.LeftTrigger,SButton.RightStick,SButton.LeftStick};
        foreach(var key in names)
        foreach(float y in new[]{.35f,-.35f}){
            if(!key.TryGetController(out Buttons button))throw new Exception(key.ToString());
            var state=Activator.CreateInstance(type)!;
            var map=(IDictionary<SButton,SButtonState>)type.GetProperty("ButtonStates")!.GetValue(state)!;
            var prop=type.GetProperty("ControllerState")!;
            var input=InputFor(state);
            var apply=type.GetMethod("ApplyOverrides",Type.EmptyTypes)!.CreateDelegate<Action>(state);
            var tilt=new Vector2(.25f,y);
            GamePadState Sim(params Buttons[] buttons)=>new(Vector2.Zero,tilt,key==SButton.LeftTrigger?1f:0f,key==SButton.RightTrigger?1f:0f,
                buttons.Where(v=>v is not (Buttons.RightTrigger or Buttons.LeftTrigger)).ToArray());
            var config=new ModOptions();
            map[SButton.LeftControl]=SButtonState.Pressed;
            CheckThat(StudyControls.Resolve(config.ReadKey,config,input)==StudyAction.Slow,"Ctrl slow");
            map.Clear();map[SButton.RightShift]=SButtonState.Pressed;
            CheckThat(StudyControls.Resolve(config.ReadKey,config,input)==StudyAction.Page,"Shift page");
            CheckThat(StudyControls.Resolve(SButton.Space,config,input)==StudyAction.Slow,"Shift+Space slow");
            map.Clear();
            if(key==SButton.RightStick){
                var command=y>0?SButton.LeftWindows:SButton.RightWindows;
                map[command]=SButtonState.Pressed;
                CheckThat(StudyControls.CommandHeld(input),"Command pressed");
                map[command]=SButtonState.Held;
                map[SButton.Q]=SButtonState.Pressed;
                CheckThat(StudyControls.CommandHeld(input),"Command+Q");
                map[command]=SButtonState.Released;
                CheckThat(!StudyControls.CommandHeld(input),"plain Q");
                map.Clear();
                var keyboard=type.GetProperty("KeyboardState")!;
                var mouse=type.GetProperty("MouseState")!;
                keyboard.SetValue(state,new KeyboardState(Keys.Q,Keys.Space,Keys.E));
                mouse.SetValue(state,new MouseState(31,42,120,ButtonState.Pressed,ButtonState.Pressed,
                    ButtonState.Pressed,ButtonState.Released,ButtonState.Released));
                foreach(var buttonKey in new[]{SButton.Q,SButton.Space,SButton.MouseLeft,SButton.MouseRight}){
                    map[buttonKey]=SButtonState.Pressed;
                    ModEntry.SuppressMenuButton(input,buttonKey);
                }
                apply();
                CheckThat(!input.IsSuppressed(SButton.RightThumbstickUp)&&!input.IsSuppressed(SButton.RightThumbstickDown),"keyboard and mouse preserve stick");
                var keys=(KeyboardState)keyboard.GetValue(state)!;
                var clicks=(MouseState)mouse.GetValue(state)!;
                CheckThat(keys.IsKeyDown(Keys.E)&&keys.IsKeyUp(Keys.Q)&&keys.IsKeyUp(Keys.Space),"Q and Space suppression");
                CheckThat(clicks.LeftButton==ButtonState.Released&&clicks.RightButton==ButtonState.Released&&
                    clicks.MiddleButton==ButtonState.Pressed&&clicks.ScrollWheelValue==120,"mouse suppression and wheel");
                map.Clear();
            }
            map[key]=SButtonState.Pressed;
            var other=button==Buttons.B?Buttons.A:Buttons.B;
            prop.SetValue(state,Sim(button,Buttons.Start,other));
            ModEntry.SuppressMenuButton(input,key);apply();
            var after=(GamePadState)prop.GetValue(state)!;
            CheckThat(input.IsSuppressed(key)&&after.IsButtonUp(button)&&after.IsButtonDown(Buttons.Start)&&after.IsButtonDown(other),key+" suppression");
            var expected=key==SButton.RightStick?new Vector2(tilt.X,0):tilt;
            CheckThat(after.ThumbSticks.Right==expected,key+" menu scroll protection");
            tilt=Vector2.Zero;
            // The physical command is still held, with Start up. Re-apply the retained override
            // as TrueUpdate does for still-down buttons, with a separate unrelated key.
            var builder=type.GetField("ControllerStateBuilder",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(state)!;
            var bt=builder.GetType();
            other=button==Buttons.A?Buttons.B:Buttons.A;
            bt.GetMethod("Reset")!.Invoke(builder,new object[]{Sim(button,other)});
            map[key]=SButtonState.Held;
            object Field(string name)=>type.GetField(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(state)!;
            var overrides=type.GetMethods(System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Single(m=>m.Name=="ApplyOverrides");
            overrides.Invoke(state,new[]{Field("CustomPressedKeys"),Field("CustomReleasedKeys"),builder,Field("KeyboardStateBuilder"),Field("MouseStateBuilder")});
            after=(GamePadState)bt.GetMethod("GetState")!.Invoke(builder,null)!;
            CheckThat(after.IsButtonUp(button)&&after.IsButtonDown(other)&&after.IsButtonUp(Buttons.Start),key+" release order");
        }
        Console.WriteLine($"SMAPI input overrides {names.Length}/{names.Length}, R3 tilt both directions, held keys suppressed until release, unrelated buttons unaffected");
    }
}
