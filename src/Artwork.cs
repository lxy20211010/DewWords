using System;
using System.IO;
using System.Collections.Generic;

namespace DewWords;

// A single sheet contains the custom timber frame, sprout, audio hint and pixel glyphs.
// The same paint commands also drive the standalone preview and the software tests.
internal interface IBlit
{
    void Draw(int sx,int sy,int sw,int sh,int x,int y,int w,int h,int rgb);
}
internal sealed class Artwork
{
    public const int Width=1024;
    public int Height {get;private set;}
    private readonly Dictionary<char,(int X,int Y,int W)> letters;
    private const int Ink=0x532C1C, Chestnut=0x8B4721, Green=0x365A2A;
    private static readonly string[] sprout={
        "......kk....",".....kggk..k",".....kgGkkgk","kk...kGGkgLk","kgkk..kgggk.","kgLGkk.kgk..",
        ".kgGGgkkk...","..kkkkgk....",".....kGk....","...kkkkkk...","..kwooooBk..",".kbbbbbbBBk.","..kkkkkkkk.."};
    private static readonly string[] sound={
        "....k....","...kk..k.","..k.k...k","kkk.k.k.k","kkk.k.k.k","kkk.k.k.k","..k.k...k","...kk..k.","....k...."};
    private static readonly string[] book={
        "...kkkkkkkkkkk..","..kLGGGGGGGGGgk.",".kGgkkkkkkkkkgk.",".kGkgLggwgggkgk.",
        ".kGkgLgwWwggkgk.",".kGkggwWWWwgkgk.",".kGkgggwWwggkgk.",".kGkggggwgggkgk.",
        ".kGkkkkkkkkkkgk.",".kgGGGGGGGGGggk.",".kkkkkkkkkkkkkk.",".kYWWWWooWWWWk..",
        ".kwwwwwbbwwwwkk.",".kkkkkkbbkkkkkk.",".......bB.......",".......b........"};
    private const int BulbX=80, BulbSize=15;
    private static readonly string[] star={
        "......k......",".....kyk.....",".....kyk.....","....kyyyk....","kkkkkyyykkkkk",
        ".kyyyyyyyyyk.","..kyyyyyyyk..","...kyyyyyk...","...kyyyyyk...","..kyyykyyyk..",
        "..kykk.kkyk..","..kk.....kk..","..k.......k.."};
    private static readonly string[] bulb={
        ".......B.......","..B....o....B..","...o..kkk..o...",".....kYYYk.....","....kYWWYyk....",
        "...kYWYyyyok...","...kYYyyyyok...","Bo.kyyyyyyok.oB","...koyyyyook...","....koyyyok....",
        ".....koyok.....",".....kkkkk.....",".....kTTtk.....",".....ktttk.....","......kkk......"};
    private readonly Dictionary<string,Area> signs=new(9);
    public Artwork(string asset,out uint[] pixels)
    {
        using var f=new BinaryReader(File.OpenRead(asset));
        int count=f.ReadInt32();
        if(count<128||count>9000)throw new InvalidDataException("Invalid glyph count");
        letters=new(count);
        Height=32+16*((count+63)/64);
        uint[] data=new uint[Width*Height];
        for(int i=0;i<count;i++)
        {
            int x=i%64*16,y=32+i/64*16;
            char ch=(char)f.ReadUInt16();
            letters[ch]=(x,y,f.ReadByte());
            for(int py=0;py<16;py++)
            {
                int bits=(f.ReadByte()<<8)|f.ReadByte();
                for(int px=0;px<16;px++)if((bits&(32768>>px))!=0)data[(y+py)*Width+x+px]=uint.MaxValue;
            }
        }
        void Point(int x,int y,int c){data[y*Width+x]=0xff000000u|((uint)(c&255)<<16)|(uint)(c&65280)|(uint)(c>>16);}
        // Stepped corners, amber trim, warm paper, recessed inner lip.
        for(int v=0;v<25;v++)for(int u=0;u<25;u++)
        {
            int dx=Math.Min(u,24-u),dy=Math.Min(v,24-v),d=Math.Min(dx,dy);
            if(dx+dy<3)continue;
            bool bright=v<12&&dy<=dx||u<12&&dx<dy;
            int c=d switch {
                0=>0x51281e,1=>0x8b4221,2=>bright?0xffc560:0xae511e,
                3=>bright?0xffaa37:0xe57921,4=>0xe27c21,5=>0x8f441b,
                6=>bright?0xeaa147:0xffdf85,7=>bright?0xf7be64:0xffdf84,
                _=>0xffd68a
            };
            if(dx+dy==3)c=0x51281e;
            Point(u,v,c);
        }
        foreach(int xx in new[]{4,20})foreach(int yy in new[]{4,20}){
            for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++)Point(xx+i,yy+j,0x8b431c);
            Point(xx,yy,0xffdf78);Point(xx,yy+1,0xc26724);
        }
        void Icon(string[] icon,int baseX,int top=0,bool hollow=false){
            for(int y=0;y<icon.Length;y++)for(int x=0;x<icon[y].Length;x++){
                int c=icon[y][x] switch{
                    'k'=>0x533119,'g'=>0x57903b,'G'=>0x92c83c,'L'=>0xe1eb73,'w'=>0xffcd64,
                    'o'=>0xd68334,'b'=>0xa45b25,'B'=>0x7e401d,'W'=>0xffffff,'Y'=>0xfffbac,
                    'y'=>0xffdf09,'T'=>0xd3dfed,'t'=>0x817391,_=>-1
                };
                if(c>=0&&(!hollow||icon[y][x]=='k'))Point(x+baseX,y+top,c);
            }
        }
        Icon(sprout,32);Icon(sound,48);Icon(bulb,BulbX);Icon(book,96);Point(63,0,0xffffff);
        Icon(star,32,16,true);Icon(star,48,16);
        // Gramophone header and tintable book / clock tabs, in the spare row above the font.
        Icon(new[]{
            "...kkkk........","..kYYwwk.......",".kYWYYwok.kkk..","kYYwokwokkooBk.",
            "kYwkBkkok.k.Bk.","kYwokBoBk.k.Bk.",".kwwoooBkkk.Bk.","..koooBk....Bk.",
            "...kkkk..ktkBk.",".kkkkkkkkkkkBk.","kwwwwwwwwwookk.",".kBBkkkBBBoBk..",
            ".koBkykBBooBk..","kwwwwwwwwwwook.","kkkkkkkkkkkkkk.",".kk........kk.."
        },64,16);
        Icon(new[]{
            ".WWWW.WWWW.","W...WWW...W","W....W....W","W....W....W","W....W....W",
            "W....W....W","W....W....W","W....W....W","WWWW.W.WWWW","....WWW...."
        },80,16);
        Icon(new[]{
            "...WWWWW...","..W.....W..",".W.......W.","W....W....W","W....W....W",
            "W....WWW..W","W.........W","W.........W",".W.......W.","..W.....W..","...WWWWW..."
        },96,16);
        for(int j=0;j<6;j++)for(int k=j;k<11-j;k++)
            Point(64+k,j,j==5||k==j||k==10-j?0x51281e:k==j+1||k==9-j?0x98431a:0xf49527);

        // Bake the common signs into unused space above the glyphs. Each
        // visible prompt is one sprite, including the keycap and sprout.
        int left=112;
        Area Sign(string key,string action)
        {
            int cap=Length(key,1)+8,w=cap+Length(action,1)+36;
            int start=left;left+=w+2;
            for(int y=0;y<32;y++)for(int x=0;x<w;x++){
                int u=x<10?x:x<w-10?12:25-w+x,v=y<10?y:y<22?12:y-7;
                data[y*Width+start+x]=data[v*Width+u];
            }
            for(int y=7;y<25;y++)for(int x=0;x<cap;x++){
                if((x==0||x==cap-1)&&(y==7||y==24))continue;
                Point(start+22+x,y,y==24?0x57351D:y==7?0x79842F:0x415E31);
            }
            for(int y=0;y<13;y++)for(int x=0;x<12;x++){
                uint p=data[y*Width+32+x];
                if(p!=0)data[(y+9)*Width+start+8+x]=p;
            }
            void Stamp(string text,int x,int color){
                foreach(char c in text){
                    var glyph=Glyph(c);
                    for(int j=0;j<16;j++)for(int i=0;i<16;i++)
                        if(data[(glyph.Y+j)*Width+glyph.X+i]!=0)Point(start+x+i,9+j,color);
                    x+=glyph.W;
                }
            }
            Stamp(key,26,0xffeea5);
            Stamp(action,26+cap,Ink);
            return new(start,0,w,32);
        }
        foreach(string key in new[]{"Q","F10","R3","L3","LT","RT","LB","RB","点击"})
            signs.Add(key,Sign(key,"查词"));
        pixels=data;
    }
    internal Area Hint(IBlit b,int w,int h,string key,Area slot=default,int tipLeft=0)
    {
        int size=w>=840&&h>=500?2:1;
        bool sprite=signs.TryGetValue(key,out var icon);
        int cap=sprite?0:Length(key,size)+8*size;
        int width=sprite?icon.W*size:cap+Length("查词",size)+36*size;
        int height=sprite?icon.H*size:Math.Max(40,32*size);
        int x=size*6,y=x;
        if(slot.W>0){
            int center=slot.X+slot.W/2;
            int right=Math.Min(center,tipLeft-6);
            x=Math.Clamp(right-width,0,Math.Max(0,w-width));
            // Near a screen edge the tooltip can push the sign sideways. Keep
            // the direct path from the slot center clear of adjacent slots.
            int dx=Math.Abs(center-(x+width/2));
            int gap=Math.Max(18,dx-(slot.H+height)/2+6);
            if(width>w||slot.H+height+18>h)return default;
            y=slot.Y+slot.H/2<h/2?Math.Min(h-height,slot.Y+slot.H+gap):Math.Max(0,slot.Y-height-gap);
        }
        if(sprite){
            b.Draw(icon.X,0,icon.W,icon.H,x,y,width,height,0xffffff);
            return new(x,y,width,height);
        }
        // Uncommon key names reuse the same atlas without recreating textures on rebind.
        int top=y+(size==1?4:0);
        Frame(b,x,y,width,height);
        b.Draw(32,0,12,13,x+8*size,top+9*size,12*size,13*size,0xffffff);
        Bar(b,x+22*size,top+7*size,cap,18*size,0x415E31);
        Text(b,key,x+26*size,top+9*size,size,0xffeea5);
        Text(b,"查词",x+26*size+cap,top+9*size,size);
        return new(x,y,width,height);
    }
    internal bool CanDisplay(string text)
    {
        foreach(char c in text)if(!char.IsWhiteSpace(c)&&!letters.ContainsKey(c))return false;
        return true;
    }
    private (int X,int Y,int W) Glyph(char ch)=>letters.TryGetValue(ch,out var g)?g:letters['?'];
    public int Advance(char ch,int scale)=>Glyph(ch).W*scale;
    public int Length(string s,int scale){
        int width=0;
        foreach(char c in s)width+=Glyph(c).W*scale;
        return width;
    }
    public int Text(IBlit b,string s,int x,int y,int scale,int rgb=Ink)
    {
        foreach(char c in s){
            var g=Glyph(c);
            if(c!=' ') b.Draw(g.X,g.Y,16,16,x,y,16*scale,16*scale,rgb);
            x+=g.W*scale;
        }
        return x;
    }
    internal static void Bar(IBlit b,int x,int y,int w,int h,int rgb)
    {
        if(w>0&&h>0)b.Draw(63,0,1,1,x,y,w,h,rgb);
    }
    public static void Frame(IBlit b,int x,int y,int w,int h,int tip=-1)
    {
        Bar(b,x+8,y+h-2,w-16,6,0x55321f);
        for(int j=0;j<3;j++)for(int i=0;i<3;i++)
        {
            int srcX=i==0?0:i==1?12:16,srcY=j==0?0:j==1?12:16;
            int dx=i==0?0:i==1?18:w-18,dy=j==0?0:j==1?18:h-18;
            b.Draw(srcX,srcY,i==1?1:9,j==1?1:9,x+dx,y+dy,i==1?w-36:18,j==1?h-36:18,0xffffff);
        }
        if(tip>=0)b.Draw(64,0,11,6,x+tip,y+h-2,22,12,0xffffff);
    }
    internal static int Tip(Area frame,Area word,int screenHeight)=>frame.Y+frame.H+10<=Math.Min(word.Y,screenHeight)
        ?Math.Clamp(word.X+word.W/2-frame.X-11,20,frame.W-42):-1;
    public static void Underline(IBlit b,Area a)
    {
        Bar(b,a.X,a.Y+a.H-5,a.W,3,0x8a471b);
        Bar(b,a.X,a.Y+a.H-2,a.W,2,0xffdd86);
    }
    private const int Inset=26, TitleStart=57, NoteIndent=20;
    private const string Also="其他义 ";
    internal const string PadWordHint="十字键切换单词";

    // Native bubbles already show the speech button beside the selected word.
    internal string PadGuide(int width,bool voice,bool showWordKey,StudyBindings keys)
    {
        string Key(StudyAction a)=>StudyControls.Label(keys,true,a);
        string translation=Key(StudyAction.Translate)+" 整段翻译";
        string basic=PadWordHint+"  "+translation;
        if(!voice)return basic;
        string page=Key(StudyAction.Page)+" 朗读整页 ";
        string word=showWordKey?Key(StudyAction.Word)+" 读词 ":"";
        string full=PadWordHint+" "+word+page+Key(StudyAction.Slow)+" 慢读 "+translation;
        if(Length(full,1)<=width)return full;
        string compact=PadWordHint+" "+Key(StudyAction.Page)+"整页 "+Key(StudyAction.Slow)+"慢读 "+translation;
        if(Length(compact,1)<=width)return compact;
        string brief=PadWordHint+" "+page+translation;
        return Length(brief,1)<=width?brief:basic;
    }

    internal readonly record struct Layout(
        int X,int Y,int W,int H,int Tip,
        string Title,int TitleX,int TitleScale,int TagX,int TagY,int TagScale,string SpeechLabel,int ActionScale,Area Speaker,
        int IpaX,int IpaY,int IpaScale,
        int ZScale,int OtherX,int OtherY,int NoteY,int NoteScale,string Guide,int GuideScale,int GuideX,int GuideY)
    {
        internal Area Bounds=>new(X,Y,W,H);
        internal int ActionsLeft=>Speaker.W==0?W-Inset:Speaker.X-X;
        internal bool Contains(int x,int y)=>Bounds.Hit(x,y);
    }

    // Custom names and remapped key labels can exceed even the smallest font.
    internal string Fit(string text,int limit,out int size)
    {
        size=Length(text,1);
        if(size<=limit)return text;
        int n=text.Length;
        size+=Advance('…',1);
        while(n>0&&size>limit)size-=Advance(text[--n],1);
        return text[..n]+"…";
    }

    // A missing symbol can change the pronunciation. Never substitute '?' or truncate IPA.
    internal int IpaWidth(string? text)
    {
        if(string.IsNullOrEmpty(text))return 0;
        int width=0;
        foreach(char c in text){
            if(!letters.TryGetValue(c,out var glyph))return 0;
            width+=glyph.W;
        }
        return width;
    }

    private static (int TitleScale,int TagX,int TagY,int IpaX,int IpaY,int IpaScale) Header(
        int inner,int head,int ipa,int controls,int maxTagY,int titleX,bool compact=false)
    {
        const int gap=10;
        int first=compact?18:24;
        int second=compact?44:56;
        int room=inner+Inset-titleX,available=room-gap-controls;
        int titleScale=!compact&&head*2<=room?2:1;
        int maxScale=compact?1:2;
        for(int scale=maxScale;ipa>0&&scale>0;scale--){
            int span=ipa*scale+gap;
            int dy=(maxScale-scale)*8;
            if(head*maxScale+span<=available){
                int size=!compact&&head*3+span<=available?3:maxScale;
                int x=titleX+head*size+gap;
                return (size,x+span,first,x,first+dy,scale);
            }
            // Wrap at the boundaries between the word, pronunciation and controls.
            if(second>maxTagY)continue;
            if(span+controls<=inner)
                return (titleScale,Inset+span,second,Inset,second+dy,scale);
            if(head*titleScale+span<=room)
                return (titleScale,Inset,second,titleX+head*titleScale+gap,first+dy,scale);
            int third=second+16*scale+2;
            if(ipa*scale<=inner&&third<=maxTagY)
                return (titleScale,Inset,third,Inset,second,scale);
        }
        if(!compact&&head*3<=available)titleScale=3;
        return head*maxScale>available?(titleScale,Inset,second,0,0,0):(titleScale,titleX+head*titleScale+gap,first,0,0,0);
    }

    public Layout Place(Entry e,Area a,int width,int height,int fallbackTop,string hotkey,bool pad=false,
        StudyBindings? keysForPad=null,FavoriteButton? favorite=null,string favoriteKey="",StudyBar? dock=null)
    {
        int room=dock!=null?StudyBar.FrameWidth(width):Math.Min(pad?616:564,width-18);
        int inner=room-2*Inset,footer=dock?.Footprint??0;
        int tag=0,speechWidth=0,actionScale=0,star=0;
        string label=hotkey.Length==0?"":hotkey+" 读词",speech=label;
        int MeasureActions(int size,int reserved=0)
        {
            tag=Length(e.Tag,size);
            int room=inner-tag-reserved;
            speech=label;
            int width=speech.Length==0?0:Length(speech,1)+20;
            if(width>0&&width+4+(favorite==null?0:64)>room){
                speech="读词";
                width=Length(speech,1)+20;
            }
            int read=width==0?0:width+4;
            if(favorite!=null){
                star=favorite.Layout(this,favoriteKey,room,size,read+4);
                actionScale=favorite.Scale;
                star+=4*actionScale;
            }else actionScale=read*2<=room?size:1;
            speechWidth=width*actionScale;
            return tag+reserved+read*actionScale+star;
        }
        int controls=MeasureActions(2);
        int titleX=favorite==null?TitleStart:Inset;
        string title=Fit(e.Head,room-titleX-Inset,out int head);
        int ipa=IpaWidth(e.Ipa);
        int senseRow=86,tagScale=2;

        // Keep the current sense prominent. A second sense shares its row when possible.
        int sense=Length(e.Meaning,1);
        int zs=sense*2<=inner?2:1;
        int other=string.IsNullOrEmpty(e.Other)?0:Length(Also,1)+Length(e.Other,1);
        int combined=sense*zs+(other==0?0:16+other);
        bool stack=combined>inner;
        int senseHeight=senseRow+(stack?20:0);
        // When the full header also contains a favorite, leave a separate line for pad help.
        // It cannot always fit between a wrapped pronunciation and the speaker on a small screen.
        bool padFooter=pad&&favorite!=null;
        int capacity=height-11-footer-(padFooter?22:0);
        int maxTagY=capacity-senseHeight-(string.IsNullOrEmpty(e.Note)?0:20);
        var header=Header(inner,head,ipa,controls,maxTagY,titleX);
        // A wrapped header and two senses can reach the buttons on a tiny viewport.
        // Compact both text rows together, keeping the speaker and all definitions.
        if((!pad||padFooter)&&(header.TagY>maxTagY||(dock!=null||favorite!=null)&&height<260)){
            tagScale=zs=1;
            controls=MeasureActions(1);
            if(favorite==null)titleX=Inset+18;
            senseRow-=32;
            combined=sense+(other==0?0:16+other);
            stack=combined>inner;
            senseHeight=senseRow+(stack?20:0);
            header=Header(inner,head,ipa,controls,maxTagY+32,titleX,compact:true);
        }
        int h=header.TagY+senseHeight;
        int body=stack?Math.Max(sense*zs,other):combined;
        int noteScale=0;
        if(!string.IsNullOrEmpty(e.Note)){
            int note=NoteIndent+Length(e.Note,1);
            noteScale=tagScale==2&&note*2<=inner&&h+36<=capacity?2:1;
            body=Math.Max(body,note*noteScale);
            h+=16*noteScale+4;
        }
        string guide="";
        int guideScale=0;
        int space=Math.Min(height-10,Math.Max(a.Y-19,height-a.Y-a.H-15))-h;
        bool inline=pad&&!padFooter&&space<22;
        if(inline){
            // With no space for a footer, reserve room beside the part of speech.
            guide=PadWordHint;
            guideScale=1;
            controls=MeasureActions(tagScale,12+Length(guide,1));
            h-=header.TagY;
            header=Header(inner,head,ipa,controls,height-10-h,titleX);
            h+=header.TagY;
        }else if(pad){
            guide=PadGuide(inner,hotkey.Length!=0,false,keysForPad??StudyBindings.Default);
            int keys=Length(guide,1);
            guideScale=keys*2<=inner&&space>=38?2:1;
            body=Math.Max(body,keys*guideScale);
            h+=16*guideScale+6;
        }
        var (titleScale,tagX,tagY,ipaX,ipaY,ipaScale)=header;
        int need=Math.Max(titleX+head*titleScale,Math.Max(tagX+controls,ipaX+ipa*ipaScale))+Inset;
        int guideX=inline?tagX+tag+12:Inset;
        int guideY=inline?tagY+8:h-15-16*guideScale;
        int otherY=tagY+(stack?senseRow-12:tagScale==1?25:48),noteY=tagY+senseHeight-12;
        int w=dock!=null?room:Math.Max(282,Math.Max(need,body+2*Inset));
        int otherX=stack?Inset:w-Inset-other;
        int center=a.X+a.W/2;
        h+=footer;
        int x=Math.Clamp(center-w/2,6,Math.Max(6,width-w-6));
        // Keep the dialogue unobstructed when there is space above the box.
        int y=Math.Min(a.Y,fallbackTop)-h-17;
        if(dock!=null){
            var frame=dock.Card(a,fallbackTop,height,h);
            x=frame.X;y=frame.Y;
        }else{
            if(y<5)y=a.Y-h-14;
            if(y<5||y+h+10>height){
                y=a.Y+a.H+9;
                if(y+h>height-6)y=fallbackTop-h-6;
                y=Math.Clamp(y,5,Math.Max(5,height-h-6));
            }
        }
        int tip=Tip(new(x,y,w,h),a,height);
        int right=x+w-Inset-star;
        int centerY=y+tagY+8*tagScale;
        favorite?.Place(right+4*actionScale,centerY);
        int buttonHeight=StudyBar.ButtonHeight(actionScale);
        Area speaker=speechWidth==0?default:new(right-speechWidth,centerY-buttonHeight/2,speechWidth,buttonHeight);
        return new(x,y,w,h,tip,title,titleX,titleScale,tagX,tagY,tagScale,speech,actionScale,speaker,ipaX,ipaY,ipaScale,
            zs,otherX,otherY,noteY,noteScale,guide,guideScale,guideX,guideY);
    }
    public void Bubble(IBlit b,Entry entry,in Layout p,FavoriteButton? favorite=null,int mx=-1,int my=-1,bool passive=false)
    {
        int x=p.X,y=p.Y,w=p.W,h=p.H;
        Frame(b,x,y,w,h,p.Tip);
        bool small=p.TagScale==1;
        if(favorite==null)b.Draw(32,0,12,13,x+23,y+(small?19:25),12*p.TagScale,13*p.TagScale,0xffffff);
        else favorite.Draw(b,this,favorite.Bounds.Hit(mx,my));
        Text(b,p.Title,x+p.TitleX,y+(small?18:p.TitleScale==3?16:23),p.TitleScale);
        if(p.IpaScale>0)Text(b,entry.Ipa!,x+p.IpaX,y+p.IpaY,p.IpaScale,Chestnut);
        int row=y+p.TagY;
        Text(b,entry.Tag,x+p.TagX,row,p.TagScale,Green);
        if(p.Speaker.W>0){
            var area=p.Speaker;
            int s=p.ActionScale;
            bool hover=!passive&&area.Hit(mx,my);
            if(!passive)StudyBar.DrawFace(b,area,hover);
            int cy=area.Y+area.H/2;
            b.Draw(48,0,9,9,area.X+4*s,cy-5*s,9*s,9*s,0xffffff);
            Text(b,p.SpeechLabel,area.X+16*s,cy-8*s,s,hover?Ink:Green);
        }
        int rule=row+16*p.TagScale+5;
        Bar(b,x+24,rule,w-48,2,0xd28d40);
        Bar(b,x+24,rule+2,w-48,2,0xffed9d);
        Text(b,entry.Meaning,x+Inset,rule+4+(p.TagScale-p.ZScale)*6,p.ZScale);
        if(!string.IsNullOrEmpty(entry.Other)){
            int end=Text(b,Also,x+p.OtherX,y+p.OtherY,1,Chestnut);
            Text(b,entry.Other,end,y+p.OtherY,1,Chestnut);
        }
        if(p.NoteScale>0){
            int size=BulbSize*p.NoteScale;
            b.Draw(BulbX,0,BulbSize,BulbSize,x+Inset,y+p.NoteY,size,size,0xffffff);
            Text(b,entry.Note!,x+Inset+NoteIndent*p.NoteScale,y+p.NoteY,p.NoteScale,Chestnut);
        }
        if(p.GuideScale>0)
            Text(b,p.Guide,x+p.GuideX,y+p.GuideY,p.GuideScale,Green);
    }
}
