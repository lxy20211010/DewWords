using System;
using StardewModdingAPI;

namespace DewWords;

// Only visible keyboard controls take precedence over a remapped left click.
// Keep the labels and their hit areas together, independent of the current word.
internal sealed class StudyBar
{
    private readonly record struct Button(StudyAction Action,string Name,string Text,int X,int Width);
    private readonly Button[] buttons;
    private readonly int scale,inset,screenWidth;
    private Area frame;
    private int offset;
    internal int Y {get;private set;}=int.MinValue;
    internal static int ButtonHeight(int size)=>size==2?38:24;
    private int Height=>ButtonHeight(scale);
    internal int Footprint=>Height+14;
    internal static int FrameWidth(int w)=>Math.Min(900,w-16);

    internal StudyBar(Artwork art,StudyBindings keys,bool voice,int screenWidth,int maxScale)
    {
        this.screenWidth=screenWidth;
        buttons=new Button[voice?5:2];
        int count=0;
        if(voice){
            Add(StudyAction.Word,"读词");
            Add(StudyAction.Page,StudyControls.ActionName(StudyAction.Page));
            Add(StudyAction.Slow,StudyControls.ActionName(StudyAction.Slow));
        }
        Add(StudyAction.Translate,StudyControls.ActionName(StudyAction.Translate));
        Add(StudyAction.Back,"返回");

        // Prefer large captions over tiny shortcuts. Even at 310px all actions fit.
        int available=Math.Min(864,screenWidth-56);
        int total=0;
        foreach(var button in buttons)total+=button.Width;
        scale=maxScale==2&&available>=(total+count*12)*2?2:1;
        if(total+count*12>available||scale<maxScale){
            total=0;
            for(int i=0;i<count;i++){
                var button=buttons[i];
                int size=art.Length(button.Name,1);
                buttons[i]=button with{Text=button.Name,Width=size};
                total+=size;
            }
            scale=maxScale==2&&(total+count*12)*2<=available?2:1;
        }
        int gap=4*scale;
        int extra=Math.Min(26*scale,(available-total*scale+gap)/count-gap);
        inset=extra/2;
        int left=(screenWidth-total*scale-count*(extra+gap)+gap)/2;
        for(int i=0;i<count;i++){
            int size=buttons[i].Width*scale+extra;
            buttons[i]=buttons[i] with{X=left,Width=size};
            left+=size+gap;
        }
        void Add(StudyAction action,string name){
            string key=action==StudyAction.Back?"Esc":StudyControls.Label(keys,false,action);
            string text=key+" "+name;
            buttons[count++]=new(action,name,text,0,art.Length(text,1));
        }
    }

    internal void Footer(int top)=>Y=top;
    // Keep both native cards on the same baseline. Shift sideways only when
    // the selected word is outside the centered card (e.g. on an ultrawide screen).
    internal Area Card(Area word,int top,int screenHeight,int height)
    {
        int w=FrameWidth(screenWidth),center=word.X+word.W/2;
        int x=Math.Clamp((screenWidth-w)/2,center-w+32,center-32);
        int y=Math.Min(top,word.Y)-height-17;
        if(y<5&&word.Y+word.H+height+15<=screenHeight)y=word.Y+word.H+9;
        return new(Math.Clamp(x,8,screenWidth-w-8),Math.Clamp(y,5,Math.Max(5,screenHeight-height-6)),w,height);
    }
    internal void Attach(Area bounds)
    {
        if(frame==bounds)return;
        frame=bounds;
        offset=frame.X-(screenWidth-frame.W)/2;
        Footer(frame.Y+frame.H-Height-16);
    }
    // A remapped mouse key over its own button applies to the current selection.
    // Never hit-test words behind a card. Other shortcuts (e.g. translate) keep their meaning.
    internal static StudyAction Click(SButton button,StudyAction binding,int x,int y,StudyBar? bar,
        in Artwork.Layout bubble,FavoriteButton? word,TranslationPanel? caption)
    {
        if(button==SButton.MouseLeft)return Click(x,y,bar,bubble,word,caption);
        if(binding!=StudyAction.Word&&(binding!=StudyAction.Favorite||caption!=null))return StudyAction.None;
        var hit=Click(x,y,bar,bubble,word,caption);
        return hit==binding||hit==StudyAction.None?hit:StudyAction.Block;
    }
    internal static StudyAction Click(int x,int y,StudyBar? bar,in Artwork.Layout bubble,
        FavoriteButton? word,TranslationPanel? caption)
    {
        if(bar!=null&&(bar.frame.W==0||bar.frame==(caption?.Bounds??bubble.Bounds))){
            var action=bar.Hit(x,y);
            if(action!=StudyAction.None)return action;
        }
        if(caption!=null){
            if(caption.Favorite?.Bounds.Hit(x,y)==true)return StudyAction.Favorite;
            if(caption.Navigation.Hit(x,y))return StudyAction.Translate;
            if(caption.Contains(x,y))return StudyAction.Block;
        }else{
            if(word?.Bounds.Hit(x,y)==true)return StudyAction.Favorite;
            if(bubble.Speaker.Hit(x,y))return StudyAction.Word;
            if(bubble.Contains(x,y))return StudyAction.Block;
        }
        return StudyAction.None;
    }
    internal StudyAction Hit(int x,int py)
    {
        if(py<Y||py>=Y+Height)return StudyAction.None;
        x-=offset;
        foreach(var button in buttons)
            if(x>=button.X&&x<button.X+button.Width)return button.Action;
        return StudyAction.None;
    }
    internal void Draw(IBlit b,Artwork art,int mx,int my)
    {
        if(frame.W>0)Artwork.Bar(b,frame.X+22,Y-6,frame.W-44,2,0xC27D38);
        foreach(var button in buttons){
            var bounds=new Area(button.X+offset,Y,button.Width,Height);
            int ink=button.Action==StudyAction.Back?0x8B4721:0x365A2A;
            DrawButton(b,art,button.Text,bounds,inset,scale,ink,bounds.Hit(mx,my));
        }
    }
    internal static void DrawButton(IBlit b,Artwork art,string text,Area bounds,int inset,int size,int ink,bool hover)
    {
        DrawFace(b,bounds,hover);
        art.Text(b,text,bounds.X+inset,bounds.Y+(bounds.H-16*size)/2,size,hover?0x532C1C:ink);
    }
    internal static void DrawFace(IBlit b,Area bounds,bool hover)
    {
        var (x,y,w,h)=bounds;
        Artwork.Bar(b,x,y+2,w,h-2,hover?0x643517:0xAE6328);
        Artwork.Bar(b,x+2,y,w-4,2,hover?0xFFFBD6:0xFFE695);
        Artwork.Bar(b,x+2,y+2,w-4,h-4,hover?0xFFF3BC:0xF8BB65);
    }
}
