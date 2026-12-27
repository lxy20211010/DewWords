using System;
using System.Collections.Generic;
using StardewModdingAPI;

namespace DewWords;

// A page remembers its word and sentence cursors independently, for this visit only.
internal sealed class RecordView
{
    private struct Cursor {internal int Index,Part;}
    private readonly Cursor[] positions=new Cursor[4];
    private readonly bool[] sentences=new bool[2];
    private readonly List<Favorite> words=new(),lines=new();
    private IReadOnlyList<Favorite>? snapshot;
    private readonly List<RecordRow> rows=new(3);
    private readonly Artwork art;
    private readonly RecordSide? data;
    private readonly Favorites? favorites;
    private readonly bool voice;
    private UpdateView? update;
    private int main,scale,tabBottom,listTop,rowHeight,extra,perPage,guideSize;
    private string wordLabel="",lineLabel="",page="";
    private int pageWidth,dateWidth,keyX,padX;
    private readonly string date,saveText,removeText,undoText;
    private string status="",keyGuide="",padGuide="";
    private bool failed,compact,shortSlow;
    private int mx,my;
    private long statusUntil,ignoreEditUntil;
    private Area previous,next,wordsTab,linesTab,goYesterday,lastEdit;
    internal Area Bounds {get;private set;}
    internal Area Close {get;private set;}
    internal Area Book {get;private set;}
    internal Area Settings {get;private set;}
    internal Area ReadButton {get;private set;}
    internal Area SlowButton {get;private set;}
    internal Area FavoriteButton {get;private set;}
    internal Area UndoButton {get;private set;}
    internal readonly SButton SaveKey,UndoKey;
    internal bool Pad,BookFailed;
    internal bool HasFavorites=>favorites!=null;
    private bool Notebook=>HasFavorites&&main==0;
    private bool Lines=>sentences[main];
    private ref Cursor Focus=>ref positions[main*2+(Lines?1:0)];
    private int StudyTabs=>HasFavorites?2:1;
    private int TabCount=>StudyTabs+(update==null?0:1);
    internal UpdateView? ActiveUpdate=>update is {Active:true}?update:null;
    internal bool RepeatedBack(int x,int y)=>update?.Repeated(x,y)==true;
    private int ActiveTab=>ActiveUpdate==null?main:StudyTabs;
    private int TabX(int i)=>Bounds.X+22+i*(Bounds.W-44)/TabCount;
    private int WordCount=>Notebook?words.Count:data?.Words.Length??0;
    private int LineCount=>Notebook?lines.Count:data?.Lines.Length??0;
    private int Total=>Lines?LineCount:WordCount;
    private int Pages=>(Total+perPage-1)/perPage;
    private int Index=>Focus.Index%perPage;
    internal Track? Selected=>ActiveUpdate!=null||rows.Count==0?null:rows[Index].Track;

    internal RecordView(Artwork art,RecordSide? data,bool voice,bool pad,Favorites? favorites=null,ModOptions? options=null,UpdateView? update=null)
    {
        this.art=art;this.data=data;this.voice=voice;this.favorites=favorites;this.update=update;
        SaveKey=StudyControls.AlbumKey(options,false);
        UndoKey=StudyControls.AlbumKey(options,true);
        saveText=SaveKey+" 收藏";removeText=SaveKey+" 取消收藏";undoText=UndoKey+" 撤销";
        date=data==null?"":RecordRow.DateLabel(data.Day);
        Pad=pad;
        IndexFavorites();
        if(HasFavorites)sentences[0]=words.Count==0&&lines.Count>0;
        sentences[StudyTabs-1]=data is {Words.Length:0,Lines.Length:>0};
    }
    // Favorites replaces its snapshot only after a successful write. Keep the original
    // order and item references; opening or browsing never rewrites a player file.
    private void IndexFavorites()
    {
        if(favorites==null||ReferenceEquals(snapshot,favorites.Items))return;
        snapshot=favorites.Items;
        words.Clear();lines.Clear();
        for(int i=0;i<snapshot.Count;i++){
            var item=snapshot[i];
            (item.IsWord?words:lines).Add(item);
        }
    }
    internal void SetUpdate(UpdateView? value)
    {
        update=value;
        update?.Resize(Bounds,tabBottom,scale);
    }
    internal void Resize(int width,int height)
    {
        int w=Math.Clamp(width-16,294,792),h=Math.Clamp(height-16,184,636);
        int s=scale=w>=576&&h>=410?2:1;
        int x=(width-w)/2,y=(height-h)/2;
        Bounds=new(x,y,w,h);
        Close=new(x+w-22-18*s,y+19,18*s,18*s);
        Book=new(Close.X-69*s,Close.Y,64*s,18*s);
        Settings=new(Book.X-53*s,Book.Y,48*s,18*s);
        tabBottom=y+24+42*s;
        update?.Resize(Bounds,tabBottom,s);
        listTop=tabBottom+24*s;
        keyGuide="PgUp/PgDn 切换主页  左右切换词句  滚轮选择  Esc 返回";
        padGuide="LB/RB 切换主页  十字键左右切换词句  上下选择  B 返回";
        if(w<390){
            keyGuide="PgUp/Dn 主页  左右词句  滚轮选  Esc 返回";
            padGuide="LB/RB 主页  左右词句  上下选择  B 返回";
        }
        guideSize=Math.Max(art.Length(padGuide,s),art.Length(keyGuide,s))>w-56?1:s;
        keyX=x+(w-art.Length(keyGuide,guideSize))/2;
        padX=x+(w-art.Length(padGuide,guideSize))/2;
        dateWidth=art.Length(date,s);
        int heightLeft=h-(listTop-y)-20-18*guideSize-22*s;
        perPage=Math.Clamp((heightLeft-16*s)/(34*s),1,3);
        rowHeight=(heightLeft-16*s)/perPage;
        extra=heightLeft-rowHeight*perPage;
        Build();
    }
    private void Build()
    {
        IndexFavorites();
        wordLabel="单词 "+WordCount;lineLabel="句子 "+LineCount;
        int s=scale;
        int wordWidth=art.Length(wordLabel,s),lineWidth=art.Length(lineLabel,s);
        wordsTab=new(TabX(0),tabBottom,wordWidth+12*s,21*s);
        linesTab=new(wordsTab.X+wordsTab.W+6*s,tabBottom,lineWidth+12*s,21*s);
        Focus.Index=Math.Clamp(Focus.Index,0,Math.Max(0,Total-1));
        int first=Focus.Index-Index;
        rows.Clear();
        int capacity=(rowHeight+extra-s)/(16*s);
        for(int i=first;i<Math.Min(first+perPage,Total);i++){
            Track track;
            Favorite? item;
            if(Notebook){
                item=(Lines?lines:words)[i];
                track=new(item.English,item.Chinese,item.Male,1);
            }else{
                track=(Lines?data!.Lines:data!.Words)[i];
                item=HasFavorites?new Favorite(!Lines,track.English,track.Chinese,track.Male,data.Day):null;
            }
            rows.Add(new(art,track,item,Notebook||item!=null&&favorites!.Contains(item),Notebook,(Bounds.W-44)/s,capacity));
        }
        Focus.Part=rows.Count==0?0:Math.Min(Focus.Part,rows[Index].LastPart);
        LayoutButtons();
    }
    private void LayoutButtons()
    {
        int s=scale,x=TabX(0),right=TabX(TabCount);
        int y=listTop+rowHeight*perPage+extra+4*s;
        int middle=(listTop+y-4*s)/2;
        goYesterday=Notebook&&Total==0&&y-listTop>=42*s?new((x+right)/2-38*s,middle,76*s,18*s):default;
        page=Pages<=1?"":Pages<10?$"{Focus.Index/perPage+1} / {Pages}":$"{Focus.Index/perPage+1}/{Pages}";
        pageWidth=art.Length(page,s);
        previous=next=default;
        if(Pages>1){
            next=new(right-16*s,y,16*s,18*s);
            previous=new(next.X-pageWidth-24*s,y,16*s,18*s);
            right=previous.X-4*s;
        }
        // Keep the action strip fixed while selecting another track. At narrow widths
        // shorten captions before sacrificing the dedicated slow / undo targets.
        const int gap=4,readWidth=82,slowWidth=104,briefWidth=36,saveWidth=80,undoWidth=52;
        bool canSave=Total>0&&favorites is {ReadOnly:false},canUndo=favorites?.CanUndo==true;
        int room=(right-x)/s-(canUndo?undoWidth+gap:0)-(canSave?saveWidth+gap:0);
        compact=voice&&room<readWidth+gap+briefWidth;
        shortSlow=room<readWidth+gap+slowWidth;
        Area Slot(int units){
            var box=new Area(x,y,units*s,18*s);
            x+=box.W+(compact?2:gap)*s;
            return box;
        }
        ReadButton=voice&&Total>0?Slot(compact?32:readWidth):default;
        SlowButton=voice&&Total>0?Slot(compact?30:shortSlow?briefWidth:slowWidth):default;
        FavoriteButton=canSave?Slot(compact?54:saveWidth):default;
        UndoButton=canUndo?Slot(compact?30:undoWidth):default;
    }
    private Area RowArea(int i)=>new(TabX(0),listTop+i*rowHeight+(i>Index?extra:0),
        Bounds.W-44,rowHeight+(i==Index?extra:0));

    private void Open(int tab)
    {
        if(tab==ActiveTab)return;
        status="";
        if(tab==StudyTabs){update!.Show();return;}
        ActiveUpdate?.Back();
        if(tab==main)return;
        main=tab;
        Build();
    }
    private void Kind(bool sentence)
    {
        if(sentence==Lines)return;
        sentences[main]=sentence;
        Build();
    }
    private void Select(int position,bool fromEnd=false)
    {
        bool changed=position/perPage!=Focus.Index/perPage;
        Focus=new Cursor{Index=position};
        if(changed)Build();
        if(fromEnd)Focus.Part=rows[Index].LastPart;
    }
    private void Step(int direction)
    {
        if(rows.Count==0)return;
        int part=Focus.Part+direction;
        if(part>=0&&part<=rows[Index].LastPart)Focus.Part=part;
        else Select((Focus.Index+direction+Total)%Total,direction<0);
    }
    internal void Move(SButton button)
    {
        status="";lastEdit=default;
        var action=StudyControls.Fixed(button);
        if(action is StudyAction.Previous or StudyAction.Next||button==SButton.Tab){
            int step=action==StudyAction.Previous?-1:1;
            if(TabCount==1)Kind(!Lines);
            else Open((ActiveTab+step+TabCount)%TabCount);
            return;
        }
        if(ActiveUpdate is { } panel){panel.Move(button);return;}
        if(action is StudyAction.Left or StudyAction.Right)Kind(!Lines);
        else if(button is SButton.DPadUp or SButton.Up)Step(-1);
        else if(button is SButton.DPadDown or SButton.Down)Step(1);
    }
    internal void ChangeFavorite(bool undo)
    {
        if(favorites==null||ActiveUpdate!=null)return;
        var item=undo?favorites.UndoItem:rows.Count==0?null:rows[Index].Item;
        if(item==null)return;
        status=undo?favorites.Undo():favorites.Toggle(item);
        statusUntil=Environment.TickCount64+2200;
        if(ReferenceEquals(snapshot,favorites.Items))return;
        var list=item.IsWord?words:lines;
        ref var cursor=ref positions[item.IsWord?0:1];
        var previousItem=cursor.Index<list.Count?list[cursor.Index]:null;
        IndexFavorites();
        if(favorites.Contains(item)){
            cursor=new Cursor{Index=undo?list.IndexOf(item):0};
            if(!undo)sentences[0]=!item.IsWord;
        }else{
            // Removing an earlier entry from yesterday shifts the notebook cursor.
            int kept=Notebook||previousItem==null?-1:list.IndexOf(previousItem);
            if(kept>=0)cursor.Index=kept;
            else cursor=new Cursor{Index=Math.Min(cursor.Index,Math.Max(0,list.Count-1))};
        }
        Build();
    }
    internal void Hover(int x,int y){mx=x;my=y;}
    internal bool Click(int x,int y)
    {
        if(x<TabX(0)||x>=TabX(TabCount)||RepeatedBack(x,y))return false;
        // After deletion the next entry (or Undo) may immediately take the same spot.
        if(lastEdit.Hit(x,y)&&Environment.TickCount64<ignoreEditUntil)return false;
        lastEdit=default;
        if(y>=tabBottom-20*scale&&y<tabBottom){
            int tab=0;
            while(tab+1<TabCount&&x>=TabX(tab+1))tab++;
            Open(tab);return false;
        }
        if(ActiveUpdate is { } panel){panel.Click(x,y);return false;}
        if(FavoriteButton.Hit(x,y)||UndoButton.Hit(x,y)){
            bool undo=UndoButton.Hit(x,y);
            lastEdit=new(x-6,y-6,13,13);
            ChangeFavorite(undo);
            ignoreEditUntil=Environment.TickCount64+500;
            return false;
        }
        status="";
        if(wordsTab.Hit(x,y)||linesTab.Hit(x,y))Kind(linesTab.Hit(x,y));
        else if(goYesterday.Hit(x,y))Open(1);
        else if(previous.Hit(x,y)||next.Hit(x,y)){
            int step=previous.Hit(x,y)?-1:1;
            Select((Focus.Index/perPage+step+Pages)%Pages*perPage);
        }else if(ReadButton.Hit(x,y)||SlowButton.Hit(x,y))return true;
        else for(int i=0;i<rows.Count;i++){
            if(!RowArea(i).Hit(x,y))continue;
            if(i==Index)Focus.Part=(Focus.Part+1)%(rows[i].LastPart+1);
            else Select(Focus.Index-Index+i);
            break;
        }
        return false;
    }

    internal void Draw(IBlit b,bool audioError=false)
    {
        failed|=audioError;
        int s=scale;
        var (x,y,w,h)=Bounds;
        Artwork.Frame(b,x,y,w,h);
        Header(b);
        if(ActiveUpdate is { } panel){panel.Draw(b,Pad);return;}
        Category(b,wordsTab,wordLabel,!Lines);
        Category(b,linesTab,lineLabel,Lines);
        Artwork.Bar(b,linesTab.X-3*s,tabBottom+6*s,s,10*s,0xc27d38);
        if(Notebook)art.Text(b,"导出 (预留)",x+w-24-66*s,tabBottom+3*s,s,0x947044);
        else art.Text(b,date,x+w-24-dateWidth,tabBottom+3*s,s,0x81512e);
        if(rows.Count==0){
            string message=Notebook?(Lines?"还没有收藏的句子":"还没有收藏的单词"):(Lines?"昨天没有常查句子":"昨天没有常查单词");
            int mid=listTop+(rowHeight*perPage+extra)/2;
            art.Text(b,message,x+w/2-48*s,mid-(goYesterday.W>0?19:8)*s,s,0x81512e);
            if(goYesterday.W>0)Button(b,goYesterday,"去昨日常查",8);
        }
        for(int i=0;i<rows.Count;i++)rows[i].Draw(b,art,RowArea(i),s,i==Index,Focus.Part);
        Actions(b);
        if(status.Length>0&&Environment.TickCount64>=statusUntil)status="";
        string guide=status.Length>0?status:BookFailed?"手册不可用":failed?"语音不可用":
            favorites?.ReadOnly==true?"收藏只读":Pad?padGuide:keyGuide;
        int start=guide==padGuide?padX:guide==keyGuide?keyX:x+24;
        art.Text(b,guide,start,y+h-20-16*guideSize,guideSize,0x365a2a);
    }
    private void Header(IBlit b)
    {
        int s=scale,x=TabX(0);
        b.Draw(64,16,15,16,x,Book.Y+s,15*s,16*s,0xffffff);
        int size=Settings.X-x>=23*s+60*(s+1)?s+1:s;
        art.Text(b,"谷语留声机",x+19*s,Book.Y+9*s-8*size,size);
        Button(b,Settings,Pad?"X 设置":"O 设置",5,0x58301f);
        Button(b,Book,Pad?"Y 手册":"H 手册",21,0x58301f);
        b.Draw(96,0,16,16,Book.X+2*s,Book.Y+s,16*s,16*s,0xffffff);
        Artwork.Bar(b,Close.X,Close.Y,Close.W,Close.H,0xa44329);
        art.Text(b,"X",Close.X+5*s,Close.Y+s,s,0xffedb2);
        for(int i=0;i<TabCount;i++){
            int left=TabX(i),top=tabBottom-20*s,width=TabX(i+1)-left;
            var notice=i==StudyTabs?update:null;
            bool active=i==ActiveTab,highlight=notice?.Highlight==true,book=HasFavorites&&i==0;
            string label=notice?.Label??(book?"单词本":"昨日常查");
            int ink=active||highlight?0xffeda7:0x69301d;
            Artwork.Bar(b,left,top,width,20*s,active?0x486332:highlight?0x9d412a:0xf3ad53);
            int start=left+width/2-label.Length*6*s;
            if(notice==null&&width>=76*s){
                start+=8*s;
                b.Draw(book?80:96,16,11,11,start-16*s,top+4*s,11*s,11*s,ink);
            }
            art.Text(b,label,start,top+2*s,s,ink);
        }
    }
    private void Category(IBlit b,Area box,string label,bool active)
    {
        int s=scale;
        if(active)Artwork.Bar(b,box.X,box.Y+box.H-2*s,box.W,2*s,0xa44329);
        art.Text(b,label,box.X+6*s,box.Y+3*s,s,active?0x9d412a:0x532c1c);
    }
    private bool Hovered(Area area)=>!Pad&&area.Hit(mx,my);
    private void Button(IBlit b,Area area,string label,int inset,int color=0x365a2a)=>
        StudyBar.DrawButton(b,art,label,area,inset*scale,scale,color,Hovered(area));
    private void Actions(IBlit b)
    {
        int s=scale;
        if(ReadButton.W>0){
            Button(b,ReadButton,compact?"朗读":Pad?"A 朗读":"Enter 朗读",compact?4:Pad?30:18);
            if(!compact)b.Draw(48,0,9,9,ReadButton.X+(Pad?17:5)*s,ReadButton.Y+4*s,9*s,9*s,0xffffff);
            Button(b,SlowButton,shortSlow?"慢读":Pad?"LT 慢读":"Shift+Space 慢读",compact?3:shortSlow?6:Pad?30:5);
        }
        if(FavoriteButton.W>0){
            bool saved=rows[Index].Saved;
            string label=compact?(saved?"取消收藏":"收藏"):saved?(Pad?"RT 取消收藏":removeText):(Pad?"RT 收藏":saveText);
            Button(b,FavoriteButton,label,(compact?3:Pad?5:8)+(saved?0:12),saved?0x8b4721:0x365a2a);
        }
        if(UndoButton.W>0)Button(b,UndoButton,compact?"撤销":Pad?"L3 撤销":undoText,compact?3:Pad?5:8);
        if(page.Length==0)return;
        Arrow(b,previous,-1);
        Arrow(b,next,1);
        art.Text(b,page,next.X-pageWidth-4*s,next.Y+s,s);
    }
    private void Arrow(IBlit b,Area box,int direction)
    {
        StudyBar.DrawFace(b,box,Hovered(box));
        for(int i=0;i<4;i++)
            Artwork.Bar(b,box.X+(7+direction*(i-1))*scale,box.Y+(5+i)*scale,scale,(8-2*i)*scale,0x455d2b);
    }
}
