using System;
using StardewModdingAPI;

namespace DewWords;

// Navigation stays fixed even if the player reassigns every study action.
internal sealed class BindingsView
{
    private enum Mode { Browse, Capture, ConfirmReset }
    private readonly Artwork art;
    private readonly SettingsView settings;
    private readonly ModOptions options;
    private readonly (string Caption,string Label,int Width,string Hint)[] keys=new (string,string,int,string)[StudyControls.Actions.Length];
    private Mode mode;
    private bool pad;
    private int selected,scale,top,stride,hintOffset;
    private string message="";
    internal bool Capturing=>mode==Mode.Capture;
    internal Area Bounds {get;private set;}
    internal Area Back {get;private set;}
    internal Area Reset {get;private set;}

    internal BindingsView(Artwork art,SettingsView settings,ModOptions options,bool pad,int width,int height)
    {
        this.art=art;this.settings=settings;this.options=options;
        SelectDevice(pad);
        Resize(width,height);
    }
    private void SelectDevice(bool gamepad)
    {
        pad=gamepad;
        message="";
        hintOffset=0;
        var keysInMenu=pad?StudyControls.MenuPad(settings.Bindings):settings.Bindings;
        for(int i=0;i<keys.Length;i++){
            var action=StudyControls.Actions[i];
            string caption=StudyControls.ActionName(action);
            hintOffset=Math.Max(hintOffset,art.Length(caption,1)+12);
            string key=StudyControls.Label(settings.Bindings,pad,action);
            string hint=action switch{
                StudyAction.Previous when !pad=>"滚轮向上",
                StudyAction.Next when !pad=>"滚轮向下",
                _ when keysInMenu.Gamepad.Get(action)!=settings.Bindings.Gamepad.Get(action)=>
                    "冲突时用 "+StudyControls.Label(keysInMenu,true,action),
                _=>""
            };
            keys[i]=(caption,key,Math.Max(94,art.Length(key,1)+8),hint);
        }
    }
    internal void Resize(int width,int height)
    {
        int w=Math.Clamp(width-16,294,640),h=Math.Clamp(height-8,192,500);
        int x=(width-w)/2,y=(height-h)/2;
        scale=w>=536&&h>=380?2:1;
        Bounds=new(x,y,w,h);
        int rows=keys.Length+3;
        stride=Math.Max(16*scale,(h-36)/rows);
        top=y+(h-rows*stride)/2;
        int foot=top+(rows-1)*stride;
        Reset=new(x+22,foot,w/2-26,Height);
        Back=new(x+w/2+4,foot,Reset.W,Height);
    }
    private int Height=>Math.Max(16*scale,stride-2*scale);
    private Area Tab(bool gamepad)=>new(Bounds.X+Bounds.W-22-(gamepad?52:106)*scale,top,52*scale,Height);

    // Back cancels the current prompt first. Edits stay in the outer settings draft.
    internal bool Cancel()
    {
        if(mode==Mode.Browse)return false;
        mode=Mode.Browse;
        message="";
        return true;
    }
    internal void Command(SButton button)
    {
        if(Capturing){
            var action=StudyControls.Actions[selected];
            if(!pad&&action==StudyAction.Slow&&button is SButton.LeftShift or SButton.RightShift)return;
            message=StudyControls.Assign(options,settings.Bindings,pad,action,button,out var result);
            if(!ReferenceEquals(result,settings.Bindings))Apply(result,message);
            return;
        }
        if(button is SButton.ControllerA or SButton.Enter or SButton.Space){Confirm();return;}
        if(mode!=Mode.Browse)return;
        message="";
        switch(button){
            case SButton.DPadLeft:case SButton.Left:case SButton.DPadRight:case SButton.Right:
            case SButton.LeftShoulder:case SButton.RightShoulder:case SButton.Tab:
                SelectDevice(!pad);break;
            case SButton.DPadUp:case SButton.Up:selected=selected==0?keys.Length:selected-1;break;
            case SButton.DPadDown:case SButton.Down:selected=(selected+1)%(keys.Length+1);break;
        }
    }
    internal void Click(int x,int y)
    {
        if(Capturing)return;
        if(Reset.Hit(x,y)){selected=keys.Length;Confirm();return;}
        if(mode!=Mode.Browse)return;
        if(Tab(true).Hit(x,y))SelectDevice(true);
        else if(Tab(false).Hit(x,y))SelectDevice(false);
        else if(y>=top+stride&&y<top+(keys.Length+1)*stride&&x>=Bounds.X+22&&x<Bounds.X+Bounds.W-22){
            selected=(y-top)/stride-1;
            Confirm();
        }
    }
    private void Confirm()
    {
        message="";
        if(mode==Mode.ConfirmReset)
            Apply(settings.Bindings.Reset(pad),pad?"已恢复手柄默认按键":"已恢复键鼠默认按键");
        else mode=selected==keys.Length?Mode.ConfirmReset:Mode.Capture;
    }
    private void Apply(StudyBindings result,string feedback)
    {
        settings.Bindings=result;
        settings.SaveFailed=false;
        mode=Mode.Browse;
        SelectDevice(pad);
        message=feedback;
    }
    private string Guide(bool fromPad)
    {
        if(message.Length>0)return message;
        if(Capturing)return StudyControls.Actions[selected] switch{
            StudyAction.Toggle when pad=>"按下摇杆、肩键或扳机",
            StudyAction.Slow when !pad=>"按新键或 Shift+整页键",
            _=>"按下新按键"
        };
        if(mode==Mode.ConfirmReset)return pad?"确定恢复手柄默认按键吗？":"确定恢复键鼠默认按键吗？";
        if(selected==keys.Length)return fromPad?"A 恢复默认":"Enter 恢复默认";
        return fromPad?"十字键左右切换设备  上下选择  A 改键":"左右切换设备  上下选择  Enter 改键";
    }
    internal void Draw(IBlit b,bool fromPad)
    {
        int x=Bounds.X,y=Bounds.Y,w=Bounds.W,s=scale;
        Artwork.Frame(b,x,y,w,Bounds.H);
        int title=Height>=16*(s+1)?s+1:s;
        art.Text(b,"按键设置",x+24,top+Height/2-8*title,title);
        settings.Button(b,Tab(false),"键鼠",!pad,s);
        settings.Button(b,Tab(true),"手柄",pad,s);
        int rowX=x+22+7*s;
        for(int i=0;i<keys.Length;i++){
            int line=top+(i+1)*stride;
            bool focus=i==selected;
            Artwork.Bar(b,x+22,line,w-44,Height,focus?0xfff0b2:0xffdc95);
            if(focus)Artwork.Bar(b,x+22,line,3*s,Height,0x9d412a);
            int rowY=line+Height/2-8*s;
            art.Text(b,keys[i].Caption,rowX,rowY,s);
            if(!Capturing&&keys[i].Hint.Length>0)art.Text(b,keys[i].Hint,rowX+hintOffset*s,rowY,s,0x365a2a);
            string key=focus&&Capturing?"等待按键":keys[i].Label;
            int capWidth=keys[i].Width*s;
            settings.Button(b,new(x+w-22-capWidth,line,capWidth,Height),key,focus,s);
        }
        string guide=Guide(fromPad);
        int length=art.Length(guide,1);
        int size=length*s<=w-44?s:1;
        art.Text(b,guide,x+(w-length*size)/2,Reset.Y-stride+Height/2-8*size,size,
            mode==Mode.Browse?0x365a2a:0x9d412a);
        if(!Capturing)settings.Button(b,Reset,mode==Mode.ConfirmReset?(fromPad?"A 确认":"Enter 确认"):"恢复默认",selected==keys.Length,s);
        settings.Button(b,Back,mode==Mode.Browse?(fromPad?"B 返回":"Esc 返回"):(fromPad?"B 取消":"Esc 取消"),false,s);
    }
}
