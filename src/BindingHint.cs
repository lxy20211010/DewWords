using System;

namespace DewWords;

// A first-run reminder only. No input subscription and no clickable area.
internal sealed class BindingHint
{
    private const string Message="按键冲突？打开家中留声机";
    private const string Path="设置 > 按键设置";
    private readonly string title;
    private int remaining=10;
    internal BindingHint(StudyBindings bindings,bool gamepad)
    {
        string key=StudyControls.Label(bindings,false,StudyAction.Toggle);
        if(gamepad)key+=" / "+StudyControls.Label(bindings,true,StudyAction.Toggle);
        title="谷语  "+key+" 查词";
    }
    internal bool Tick()=>--remaining<=0;
    internal bool Draw(Artwork art,IBlit canvas,int width,int height)
    {
        if(width<310||height<200)return false;
        int s=width>=720&&height>=480?2:1;
        int w=Math.Max(art.Length(title,s),art.Length(Message,s))+36;
        Artwork.Frame(canvas,12,12,w,58*s+28);
        art.Text(canvas,title,30,26,s,0x365a2a);
        art.Text(canvas,Message,30,26+21*s,s);
        art.Text(canvas,Path,30,26+41*s,s);
        return true;
    }
}
