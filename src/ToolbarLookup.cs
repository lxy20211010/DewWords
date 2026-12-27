using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace DewWords;

// Toolbar.draw clears hoverItem before RenderedHud. Keep just the visible
// tooltip while the pointer travels from its slot to the lookup sign.
internal sealed class ToolbarLookup
{
    private readonly MenuCapture capture=new();
    private ClickableComponent? slot;
    private Item? item;
    private int index,stack,quality,width,height;
    private Rectangle bounds;
    private Area sign;
    private bool drawn;
    internal bool Pending=>slot!=null;

    // Take the row only when opening the standalone reader, before Clear releases the hovered slot.
    internal ToolbarPreview Preview()=>new(Game1.player.Items,Game1.player.CurrentToolIndex,index);

    internal void Clear()
    {
        capture.Clear();
        slot=null;item=null;sign=default;drawn=false;
    }

    private static bool Available()=>Game1.activeClickableMenu==null&&Game1.IsHudDrawn&&
        !Game1.eventUp&&!Context.IsSplitScreen&&Context.IsPlayerFree&&StudyControls.AcceptsInput(null)&&
        !Game1.player.UsingTool&&!Game1.player.isEating&&Game1.uiViewport.Width>=310&&Game1.uiViewport.Height>=200;

    private bool Current()=>slot is {visible:true}&&slot.bounds==bounds&&item!=null&&
        width==Game1.uiViewport.Width&&height==Game1.uiViewport.Height&&
        (uint)index<(uint)Game1.player.Items.Count&&ReferenceEquals(Game1.player.Items[index],item)&&
        item.Stack==stack&&item.Quality==quality;

    private static bool OnPath(Point p,Rectangle slot,Area sign)
    {
        if(sign.W==0)return false;
        if(sign.Hit(p.X,p.Y))return true;
        // Bridge only the gap above/below this slot. It is never a hit target.
        int top=sign.Y<slot.Top?sign.Y+sign.H:slot.Bottom;
        int bottom=sign.Y<slot.Top?slot.Top:sign.Y;
        if(p.Y<top||p.Y>=bottom)return false;
        int dy=p.Y-slot.Center.Y;
        int dx=sign.X+sign.W/2-slot.Center.X;
        int center=slot.Center.X+dy*dx/(sign.Y+sign.H/2-slot.Center.Y);
        return Math.Abs(p.X-center)<=Math.Max(slot.Width,sign.W)/2;
    }

    internal void Begin(SpriteBatch batch,bool englishOnly)
    {
        var menus=Game1.onScreenMenus;
        for(int i=0;i<menus.Count;i++){
            if(menus[i] is not Toolbar bar)continue;
            if(bar.hoverItem==null&&slot==null)return;
            if(!Available())break;
            Hover(bar,Game1.getMousePosition(true),batch,englishOnly);
            return;
        }
        if(slot!=null)Clear();
    }

    internal void Hover(Toolbar bar,Point mouse,SpriteBatch batch,bool englishOnly)
    {
        if(Current()&&bar.buttons.Contains(slot!)){
            if(ReferenceEquals(item,bar.hoverItem)&&bounds.Contains(mouse))return;
            if(bar.hoverItem==null&&Game1.wasMouseVisibleThisFrame&&OnPath(mouse,bounds,sign))return;
        }
        Clear();
        if(bar.hoverItem==null)return;
        foreach(var button in bar.buttons){
            if(!button.visible||!button.bounds.Contains(mouse)||!int.TryParse(button.name,out index)||
                (uint)index>=(uint)Game1.player.Items.Count||!ReferenceEquals(Game1.player.Items[index],bar.hoverItem))continue;
            slot=button;bounds=button.bounds;item=bar.hoverItem;
            stack=item.Stack;quality=item.Quality;
            width=Game1.uiViewport.Width;height=Game1.uiViewport.Height;
            capture.Begin(batch,width,height,bar,englishOnly);
            return;
        }
    }

    internal void End(Artwork? art,IBlit canvas,string key)
    {
        if(slot==null)return;
        capture.End();
        if(!Current()||!capture.TipDrawn){Clear();return;}
        drawn=true;
        // A fully drawn Chinese-only tip is also a stable result. Do not
        // materialize it every frame just to decide there is no button.
        sign=capture.Lines.Count==0?default:art?.Hint(canvas,width,height,key,
            new(bounds.X,bounds.Y,bounds.Width,bounds.Height),capture.TipLeft)??default;
    }

    // Rendering the world can be skipped entirely while a menu or event is up.
    internal void FinishFrame()
    {
        if(slot!=null&&!drawn)Clear();
        drawn=false;
    }

    internal MenuCapture? Request(SButton button,ModOptions options,StudyBindings keys,IInputHelper input)
    {
        if(slot==null||!Available())return null;
        return Target(Game1.getMousePosition(true),button,options,keys,input);
    }

    internal MenuCapture? Target(Point p,SButton button,ModOptions options,StudyBindings keys,IInputHelper input)
    {
        if(!Current()||capture.Lines.Count==0)return null;
        if(button==SButton.MouseLeft)return options.LookupHint&&sign.Hit(p.X,p.Y)?capture:null;
        if(!bounds.Contains(p)||button!=keys.For(StudyControls.Pad(button)).Toggle||
            !StudyControls.Opens(button,options,keys,null))return null;
        if(!StudyControls.Pad(button)&&(StudyControls.GameUses(button)||StudyControls.Shift(input)||
            input.IsDown(SButton.LeftControl)||input.IsDown(SButton.RightControl)||
            input.IsDown(SButton.LeftAlt)||input.IsDown(SButton.RightAlt)))return null;
        return capture;
    }
}

// Toolbar.draw skips active menus. Never reopen the HUD or give it input while studying.
internal sealed class ToolbarPreview
{
    private const int Count=12;
    private readonly Item?[] items=new Item?[Count];
    private readonly int held,inspected;
    private int size;
    internal Area Bounds {get;private set;}

    internal ToolbarPreview(StardewValley.Inventories.Inventory inventory,int held,int inspected)
    {
        this.held=held;
        this.inspected=inspected;
        for(int i=0;i<Count&&i<inventory.Count;i++)items[i]=inventory[i];
    }

    internal int Resize(int width,int height)
    {
        // Keep at least the reader's minimum height for text, the word card and its buttons.
        size=Math.Min(64,Math.Min((width-32)/Count,height-240));
        if(size<22||(uint)inspected>=Count){Bounds=default;return 0;}
        int w=size*Count+32;
        Bounds=new((width-w)/2,height-size-40,w,size+32);
        return size+40;
    }

    internal Area Slot(int i)=>new(Bounds.X+16+i*size,Bounds.Y+16,size,size);
    internal void Draw(SpriteBatch batch,IBlit canvas,IMonitor monitor)
    {
        if(Bounds.W==0)return;
        Artwork.Frame(canvas,Bounds.X,Bounds.Y,Bounds.W,Bounds.H);
        var texture=Game1.menuTexture;
        var normal=Game1.getSourceRectForStandardTileSheet(texture,10);
        var selected=Game1.getSourceRectForStandardTileSheet(texture,56);
        // The game's stack labels and drop shadows use fixed offsets in a 64-pixel slot.
        bool full=size==64;
        for(int i=0;i<Count;i++){
            var a=Slot(i);
            batch.Draw(texture,new Rectangle(a.X,a.Y,size,size),i==held?selected:normal,Color.White);
            if(items[i] is not { } item)continue;
            var origin=new Vector2(a.X+size/2-32,a.Y+size/2-32);
            try{
                item.drawInMenu(batch,origin,(i==held?0.9f:0.8f)*size/64,1f,0.88f,
                    full?StackDrawType.Draw:StackDrawType.Hide,Color.White,full);
            }catch(Exception ex){
                // One custom icon must not break the reader or throw again every frame.
                items[i]=null;
                monitor.LogOnce("Toolbar icon unavailable: "+ex.Message,LogLevel.Warn);
            }
        }
        Highlight(canvas);
    }

    internal void Highlight(IBlit canvas)
    {
        var a=Slot(inspected);
        int edge=Math.Max(2,size/16);
        int inset=inspected==held?edge:0;
        int side=size-2*inset;
        const int green=0x365a2a;
        int x=a.X+inset,y=a.Y+inset;
        Artwork.Bar(canvas,x,y,side,edge,green);
        Artwork.Bar(canvas,x,y+side-edge,side,edge,green);
        Artwork.Bar(canvas,x,y,edge,side,green);
        Artwork.Bar(canvas,x+side-edge,y,edge,side,green);
        for(int i=0;i<4;i++)Artwork.Bar(canvas,a.X+size/2-8+2*i,a.Y-8+i*2,16-4*i,2,green);
    }
}
