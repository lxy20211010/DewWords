using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using DewWords;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;

sealed partial class Check
{
    static void BindingViewTests(Artwork art)
    {
        var options=new ModOptions{SpeechVolume=75,LookupHint=false};
        var album=new RecordMenu(new ModEntry(),art,null,null,options,true);
        foreach(var (open,confirm,back) in new[]{(SButton.ControllerX,SButton.ControllerA,SButton.ControllerB),
            (SButton.O,SButton.Enter,SButton.Escape)}){
            album.Command(open);album.Command(open);album.Command(confirm);
            album.receiveKeyPress(Keys.Enter);album.receiveScrollWheelAction(-1);
            CheckThat(album.Capturing,"physical capture ignores emulated keys and scrolling");
            album.Command(back);
            CheckThat(!album.Capturing,"back cancels capture");
            album.Command(back);album.Command(back);
        }
        var draft=new SettingsView(art,options,1280,720);
        var view=new BindingsView(art,draft,options,true,1280,720);
        var pic=new Check();
        var glyphs=ReadGlyphs();
        string Draw(bool pad,string? preview=null)
        {
            pic.Cmd.Clear();
            view.Draw(pic,pad);
            var a=view.Bounds;
            foreach(var c in pic.Cmd)
                CheckThat(c[4]>=a.X&&c[5]>=a.Y&&c[4]+c[6]<=a.X+a.W&&c[5]+c[7]<=a.Y+a.H+4,"key editor layout");
            string text=new(pic.Cmd.Where(c=>c[1]>=32).Select(c=>glyphs[(c[0],c[1])]).ToArray());
            CheckThat(!text.Contains('?'),"missing key editor glyph: "+text);
            if(preview!=null)File.WriteAllText("art/"+preview+".json",JsonSerializer.Serialize(new{view.Bounds,pic.Cmd}));
            return text;
        }
        CheckThat(Draw(true,"bindings").Contains("查词开关R3"),"default gamepad keys");
        view.Command(SButton.ControllerA);view.Command(SButton.ControllerStart);
        CheckThat(view.Capturing&&!draft.Changed(options),"reserved key cannot overwrite");
        view.Command(SButton.LeftTrigger);
        CheckThat(!view.Capturing&&draft.Bindings.Gamepad.Toggle==SButton.LeftTrigger&&
            draft.Bindings.Gamepad.Slow==SButton.RightStick&&options.Bindings.Gamepad.Toggle==SButton.RightStick,
            "LT/R3 swap in draft only");
        string trigger=Draw(true,"bindings-trigger");
        CheckThat(trigger.Contains("查词开关冲突时用R3LT")&&trigger.Contains("慢读冲突时用LTR3"),"both halves of the LT / R3 swap");
        var triggerKeys=draft.Bindings;
        draft.Bindings=triggerKeys.With(true,triggerKeys.Gamepad.Bind(StudyAction.Translate,SButton.RightStick));
        foreach(var (w,h) in new[]{(310,200),(552,396),(1280,720)}){
            view=new BindingsView(art,draft,options,true,w,h);
            string swapped=Draw(true);
            CheckThat(swapped.Contains("整段翻译冲突时用LTR3")&&swapped.Contains("慢读RT"),"R3 assigned to translation");
            foreach(var hint in pic.Cmd.Where(c=>c[1]>=32&&c[8]==0x365a2a)){
                var cap=pic.Cmd.FirstOrDefault(c=>c[2]==1&&c[4]>hint[4]&&c[5]<=hint[5]&&c[5]+c[7]>hint[5]);
                if(cap!=null)CheckThat(hint[4]+hint[6]<=cap[4],"fallback hint overlaps button");
            }
        }
        draft.Bindings=triggerKeys.With(true,triggerKeys.Gamepad.Bind(StudyAction.Slow,SButton.LeftStick));
        view=new BindingsView(art,draft,options,true,1280,720);
        string available=Draw(true);
        CheckThat(available.Contains("查词开关冲突时用R3LT")&&available.Contains("慢读L3")&&available.Contains("收藏词句A")&&available.Split("冲突时").Length==2,
            "no fake second change when R3 is unbound");
        draft.Bindings=triggerKeys;
        view=new BindingsView(art,draft,options,true,1280,720);
        view.Command(SButton.DPadRight);
        CheckThat(Draw(false,"bindings-keys").Contains("慢读Shift+Space"),"keyboard layout");
        var word=pic.Cmd.Where(c=>c[2]==1&&c[8] is 0xfff0b2 or 0xffdc95).ElementAt(1);
        view.Click(word[4]+3,word[5]+3);
        view.Command(SButton.MouseRight);
        CheckThat(draft.Bindings.Keyboard.Word==SButton.MouseRight&&draft.Bindings.Keyboard.Translate==SButton.MouseLeft,
            "mouse assignment and swap");
        view.Click(view.Reset.X,view.Reset.Y);
        CheckThat(view.Cancel()&&draft.Bindings.Keyboard.Word==SButton.MouseRight,"cancel restore");
        view.Click(view.Reset.X,view.Reset.Y);view.Click(view.Reset.X,view.Reset.Y);
        CheckThat(draft.Bindings.Keyboard==options.Bindings.Keyboard&&draft.Bindings.Gamepad.Toggle==SButton.LeftTrigger,
            "restore only current device");
        view.Command(SButton.DPadLeft);
        view.Command(SButton.ControllerA);view.Command(SButton.ControllerA);
        CheckThat(!draft.Changed(options)&&!draft.LookupHint&&draft.Volume==75,"restore preserves unrelated settings");
        view.Command(SButton.Down);
        foreach(var (w,h) in new[]{(310,200),(375,600),(550,396),(552,396),(640,480),(1920,1080)}){
            view.Resize(w,h);
            foreach(bool pad in new[]{true,false}){
                Draw(pad,pad&&w==310?"bindings-tiny":null);
                for(int i=0;i<=StudyControls.Actions.Length;i++){
                    view.Command(SButton.Enter);Draw(pad);
                    CheckThat(view.Cancel(),"assignment and restore cancellable");
                    view.Command(SButton.Down);
                }
                view.Command(SButton.Right);
            }
        }
        draft.Bindings=triggerKeys;
        view=new BindingsView(art,draft,options,true,1280,720);
        var sink=new Count();
        for(int i=0;i<1000;i++)view.Draw(sink,true);
        long start=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<20000;i++)view.Draw(sink,true);
        CheckThat(GC.GetAllocatedBytesForCurrentThread()==start,"binding editor draw allocated");
        Console.WriteLine("Binding editor: physical presses, cancel, swap, fallback, restore, 12 layouts, 20k draws OK");
    }
}
