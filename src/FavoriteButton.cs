using System;

namespace DewWords;

// The same star is used in the native dialogue and the menu reader. Its target
// follows the selected word, or that word's sentence while translation is open.
internal sealed class FavoriteButton
{
    private readonly Favorites store;
    private readonly Favorite item;
    internal int Scale {get;private set;}
    private string add="",saved="";
    private bool selected;
    private string? error;
    internal Area Bounds {get;private set;}

    internal FavoriteButton(Favorites store,Favorite item)
    {
        this.store=store;this.item=item;
        selected=store.Contains(item);
    }
    internal static FavoriteButton? Word(Favorites? store,int day,Entry word,bool male=false,string? speaker=null)=>
        store==null?null:new(store,new Favorite(true,word.Head,word.Meaning,male,day,word.Ipa,speaker));

    internal static FavoriteButton? Sentence(Favorites? store,int day,(string English,string? Chinese) line,
        bool male=false,string? speaker=null)=>store==null||line.English.Length==0?null:
        new(store,new Favorite(false,line.English,line.Chinese,male,day,Speaker:speaker));

    internal void Toggle(string? context=null)
    {
        string message=store.Toggle(!selected&&context is {Length:>0 and <=ListeningDay.TextLimit}
            ?item with{Context=context}:item);
        bool now=store.Contains(item);
        error=now==selected?message:null;
        selected=now;
    }

    // Measure only when the word, input device or viewport changes. The filled
    // and empty states share a hit area, including on very narrow windows.
    internal int Layout(Artwork art,string key,int limit,int maxScale=2,int adjacent=0)
    {
        add=key+(item.IsWord?" 收藏词":" 收藏句");
        saved=key+" 已收藏";
        int width=24+Math.Max(art.Length(add,1),art.Length(saved,1));
        if(width+adjacent>limit){
            add=item.IsWord?"收藏词":"收藏句";
            saved="已收藏";
            width=24+art.Length(saved,1);
            if(width+adjacent>limit){add=saved="";width=21;}
        }
        // Adjacent buttons share their scale and shrink as a group.
        Scale=(width+adjacent)*2<=limit?maxScale:1;
        Bounds=new(0,0,width*Scale,StudyBar.ButtonHeight(Scale));
        return Bounds.W;
    }
    internal void Place(int x,int centerY)=>Bounds=Bounds with{X=x,Y=centerY-Bounds.H/2};
    internal void Draw(IBlit b,Artwork art,bool hover=false)
    {
        StudyBar.DrawFace(b,Bounds,hover);
        int scale=Scale;
        int x=Bounds.X+4*scale,y=Bounds.Y+(Bounds.H-16*scale)/2;
        if(error!=null){
            // Keep even the failure message inside the original hit area.
            int width=art.Length(error,1)+4,room=Bounds.W-8*scale;
            int size=width*scale<=room?scale:1;
            art.Text(b,width<=room?error:"!",x,y+8*(scale-size),size,0x973e24);
            return;
        }
        b.Draw(selected?48:32,16,13,13,x,y+scale,13*scale,13*scale,0xffffff);
        if(add.Length>0)
            art.Text(b,selected?saved:add,x+16*scale,y,scale,hover?0x532C1C:selected?0x8b4721:0x365a2a);
    }
}
