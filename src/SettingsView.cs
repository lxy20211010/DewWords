using System;
using StardewModdingAPI;

namespace DewWords;

// Keep an edit buffer only while the page is open. Returning commits all changes once.
internal sealed class SettingsView
{
    private static readonly string[] Rows={"朗读音量","朗读语速","拾取中文","查词提示","更新提醒"};
    private readonly Artwork art;
    private readonly bool speech;
    private int scale,selected,top,rowHeight,controlHeight;
    private string volumeLabel="",rateLabel="";
    internal int Volume {get;private set;}
    internal int Rate {get;private set;}
    internal bool Pickups {get;private set;}
    internal bool LookupHint {get;private set;}
    internal bool UpdateHint {get;private set;}
    internal StudyBindings Bindings {get;set;}
    internal bool AudioError,SaveFailed;
    internal Area Bounds {get;private set;}
    internal Area EditKeys {get;private set;}
    internal Area Preview {get;private set;}
    internal Area Back {get;private set;}

    internal SettingsView(Artwork art,ModOptions options,int width,int height)
    {
        this.art=art;
        speech=options.VoiceEnabled;
        Volume=Voice.ClampVolume(options.SpeechVolume);
        Rate=Voice.ClampRate(options.SpeechRate);
        Pickups=options.PickupNames;
        LookupHint=options.LookupHint;
        UpdateHint=options.UpdateHint;
        Bindings=options.Bindings;
        Labels();
        Resize(width,height);
    }
    internal bool Changed(ModOptions options)=>Volume!=options.SpeechVolume||Rate!=options.SpeechRate||
        Pickups!=options.PickupNames||LookupHint!=options.LookupHint||UpdateHint!=options.UpdateHint||Bindings!=options.Bindings;
    internal void ApplyTo(ModOptions options)
    {
        options.PendingBindingHint=false;
        options.SpeechVolume=Volume;
        options.SpeechRate=Rate;
        options.PickupNames=Pickups;
        options.LookupHint=LookupHint;
        options.UpdateHint=UpdateHint;
        options.Bindings=Bindings;
    }
    private void Labels()
    {
        volumeLabel=Volume+"%";
        rateLabel=Rate>0?"+"+Rate:Rate.ToString();
    }
    internal void Resize(int width,int height)
    {
        int w=Math.Clamp(width-16,294,600),h=Math.Clamp(height-8,192,400);
        int x=(width-w)/2,y=(height-h)/2;
        scale=w>=532&&h>=340?2:1;
        Bounds=new(x,y,w,h);
        EditKeys=new(x+w-22-80*scale,y+18,80*scale,20*scale);
        top=y+22+22*scale;
        int barY=y+h-18-42*scale;
        rowHeight=(barY-top)/Rows.Length;
        controlHeight=Math.Max(16*scale,rowHeight-2*scale);
        Preview=new(x+22,barY,w/2-26,22*scale);
        Back=new(x+w/2+4,barY,Preview.W,Preview.H);
    }
    internal void Move(SButton button)
    {
        switch(button){
            case SButton.Up:case SButton.DPadUp:selected=(selected+Rows.Length-1)%Rows.Length;break;
            case SButton.Down:case SButton.DPadDown:case SButton.Tab:selected=(selected+1)%Rows.Length;break;
            case SButton.Left:case SButton.DPadLeft:Adjust(-1);break;
            case SButton.Right:case SButton.DPadRight:Adjust(1);break;
        }
    }
    private void Adjust(int step)
    {
        if(selected==0)Volume=Voice.ClampVolume(Volume+5*step);
        else if(selected==1)Rate=Voice.ClampRate(Rate+step);
        else if(selected==2)Pickups=step>0;
        else if(selected==3)LookupHint=step>0;
        else UpdateHint=step>0;
        SaveFailed=false;
        if(selected<2)Labels();
    }
    private Area Control(int row,bool plus)=>new(Bounds.X+Bounds.W-22-(plus?30:104)*scale,
        top+row*rowHeight,30*scale,controlHeight);
    internal void Click(int x,int y)
    {
        if(y<top||y>=top+rowHeight*Rows.Length||x<Bounds.X+22||x>=Bounds.X+Bounds.W-22)return;
        if((y-top)%rowHeight>=controlHeight)return;
        selected=(y-top)/rowHeight;
        if(Control(selected,false).Hit(x,y))Adjust(-1);
        else if(Control(selected,true).Hit(x,y))Adjust(1);
        else if(selected>=2)Adjust(Enabled(selected)?-1:1);
    }
    private bool Enabled(int row)=>row switch{2=>Pickups,3=>LookupHint,_=>UpdateHint};
    internal void Button(IBlit b,Area area,string label,bool active=false,int size=0)
    {
        if(size==0)size=scale;
        Artwork.Bar(b,area.X,area.Y,area.W,area.H,active?0x486332:0xf3ad53);
        art.Text(b,label,area.X+(area.W-art.Length(label,size))/2,area.Y+area.H/2-8*size,size,active?0xffeda7:0x69301d);
    }
    internal void Draw(IBlit b,bool pad)
    {
        int x=Bounds.X,y=Bounds.Y,w=Bounds.W,s=scale;
        Artwork.Frame(b,x,y,w,Bounds.H);
        b.Draw(48,0,9,9,x+25,y+18+5*s,9*s,9*s,0xffffff);
        art.Text(b,"谷语设置",x+25+14*s,y+17,s+1);
        Button(b,EditKeys,pad?"X 按键设置":"O 按键设置");
        for(int i=0;i<Rows.Length;i++){
            var minus=Control(i,false);
            var plus=Control(i,true);
            int line=minus.Y+minus.H/2-8*s;
            Artwork.Bar(b,x+22,minus.Y,w-44,minus.H,i==selected?0xfff0b2:0xffdc95);
            if(i==selected)Artwork.Bar(b,x+22,minus.Y,3*s,minus.H,0x9d412a);
            art.Text(b,Rows[i],x+22+10*s,line,s);
            if(i>=2){
                Button(b,minus,"关",!Enabled(i));
                Button(b,plus,"开",Enabled(i));
                continue;
            }
            Button(b,minus,"-");
            Button(b,plus,"+");
            string value=i==0?volumeLabel:rateLabel;
            art.Text(b,value,plus.X-(44*s+art.Length(value,s))/2,line,s);
            int start=x+22+68*s,total=minus.X-start-10*s;
            int filled=i==0?total*Volume/Voice.MaxVolume:total*(Rate-Voice.MinRate)/(Voice.MaxRate-Voice.MinRate);
            Artwork.Bar(b,start,line+6*s,total,5*s,0xd68d42);
            Artwork.Bar(b,start,line+6*s,filled,5*s,0x577635);
        }
        Button(b,Preview,!speech?"语音已关":Volume==0?"静音":pad?"A 试听":"Enter 试听");
        Button(b,Back,SaveFailed?(pad?"B 放弃":"Esc 放弃"):(pad?"B 保存返回":"Esc 保存返回"),true);
        string guide=SaveFailed?"保存失败，再按返回放弃":AudioError?"语音不可用":"上下选择  左右调节";
        art.Text(b,guide,x+(w-art.Length(guide,s))/2,Back.Y+25*s,s,SaveFailed||AudioError?0x9d412a:0x365a2a);
    }
}
