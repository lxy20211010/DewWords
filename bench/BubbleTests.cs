using System;
using System.Linq;
using DewWords;

internal static class BubbleTests
{
    private sealed class Bounds : IBlit
    {
        public int Width, Height, Bulbs;
        public void Draw(int sx,int sy,int sw,int sh,int x,int y,int w,int h,int rgb)
        {
            if(w<=0||h<=0||x<0||y<0||x+w>Width||y+h>Height)
                throw new Exception($"Bubble overflow at {x},{y} + {w}×{h} on {Width}×{Height}");
            if(sy==0&&sw==15&&sh==15)Bulbs++;
        }
    }

    private static void CheckTranslationInput(Artwork art,int width,int top)
    {
        var panel=new TranslationPanel(art,"One\nTwo\nThree\nFour\nFive",width,310,top,true,"RT",true);
        var actual=new Check();
        void Expect(string text){
            actual.Cmd.Clear();
            panel.Draw(actual,art);
            var expected=new Check();
            art.Text(expected,"整段翻译"+text,0,0,1);
            var glyphs=actual.Cmd.Where(c=>c[1]>=32);
            if(!glyphs.Select(c=>(c[0],c[1])).SequenceEqual(expected.Cmd.Select(c=>(c[0],c[1]))))
                throw new Exception("Translation header or page changed unexpectedly: "+text);
            if(glyphs.Any(c=>c[4]<0||c[4]+c[6]>width))throw new Exception("Translation label overflow");
        }
        Expect("十字键切换单词RT下一页OneTwo");
        if(!panel.Next())throw new Exception("Expected a second translation page");
        panel.SetInput(art,false,"F11",true);
        Expect("F11下一页ThreeFour");
        panel.SetInput(art,true,"LT");
        Expect("LT下一页ThreeFour");
        panel.SetInput(art,false,new string('W',80));
        Expect("下一页ThreeFour");
        panel.SetInput(art,true,"RB",true);
        if(!panel.Next())throw new Exception("Expected the final translation page");
        Expect("十字键切换单词RB返回查词Five");
    }

    private static void CheckIpa(Artwork art,Entry word)
    {
        Artwork.Layout Place(Entry entry,int width)=>art.Place(entry,new Area(80,300,60,32),width,480,300,"X");
        var wide=Place(word,1280);
        var narrow=Place(word,310);
        if(wide.IpaY!=24||wide.IpaScale!=2||narrow.IpaY<55||narrow.IpaScale!=2)
            throw new Exception("Expected IPA beside the word or wrapped intact on a narrow screen");
        foreach(var panel in new[]{wide,narrow}){
            var actual=new Check();
            art.Bubble(actual,word,panel);
            var expected=new Check();
            art.Text(expected,word.Ipa!,panel.X+panel.IpaX,panel.Y+panel.IpaY,panel.IpaScale);
            var shown=actual.Cmd.Where(c=>c[1]>=32).Skip(word.Head.Length).Take(expected.Cmd.Count);
            if(!shown.Select(c=>(c[0],c[1],c[4],c[5],c[6])).SequenceEqual(
                expected.Cmd.Select(c=>(c[0],c[1],c[4],c[5],c[6]))))
                throw new Exception("Incomplete or misplaced IPA");
        }
        var plain=Place(word with{Ipa=null},310);
        foreach(string invalid in new[]{"","/a\uffff/","/"+new string('a',100)+"/"})
            if(Place(word with{Ipa=invalid},310)!=plain)
                throw new Exception("Unreadable IPA must leave the original layout intact");
    }

    internal static void Run()
    {
        var art=new Artwork("src/assets/type.bin",out _);
        CheckTranslationInput(art,310,100);
        CheckTranslationInput(art,466,154);
        var entries=new[]{
            new Entry("potato","n.","土豆",0),
            new Entry("company","n.","陪伴，作伴",0,"公司，企业"),
            new Entry("could use","phr.","正需要",1,null,"委婉地表达自己的需求"),
            new Entry(new string('W',60),"phr.",new string('水',15),0,new string('鱼',10),new string('木',18)),
            new Entry("quail","n.","鹌鹑",0,Ipa:"/kweɪl/"),
            new Entry("company","n.","陪伴，作伴",0,"公司，企业",Ipa:"/ˈkʌmpəni/")
        };
        CheckIpa(art,entries[4]);
        var bounds=new Bounds();
        foreach(var (w,h) in new[]{(310,200),(375,480),(720,320),(1280,720)}){
            bounds.Width=w;bounds.Height=h;
            foreach(var entry in entries)
            foreach(var (pad,key) in new[]{(false,"F7"),(false,"ControllerLeftStickRight"),(true,"X"),(true,"")})
            foreach(int edge in new[]{-50,0,h/2,h-24,h+50}){
                var anchor=new Area(edge>h/2?w-40:0,edge,40,24);
                var p=art.Place(entry,anchor,w,h,anchor.Y,key,pad);
                bounds.Bulbs=0;
                art.Bubble(bounds,entry,p);
                if(bounds.Bulbs!=(entry.Note==null?0:1))throw new Exception("Unexpected hint icon");
                if(entry.Ipa!=null){
                    int right=p.IpaX+art.Length(entry.Ipa,p.IpaScale);
                    if(p.IpaScale==0||p.IpaX<26||right>p.W-26||p.IpaY+16*p.IpaScale>p.TagY+34)
                        throw new Exception("IPA missing or outside the bubble header");
                    if(p.IpaY<55&&p.IpaX<57+art.Length(p.Title,p.TitleScale)+10)
                        throw new Exception("IPA overlaps title");
                    if(p.IpaY+16*p.IpaScale>p.TagY&&right+10>p.TagX)
                        throw new Exception("IPA overlaps controls");
                }
                if(pad){
                    if(p.GuideScale==0||!p.Guide.Contains("十字键切换单词"))throw new Exception("Missing word selection hint");
                    if(h>=480&&!p.Guide.Contains("RT 整段翻译"))throw new Exception("Missing translation hint");
                    if(key.Length==0&&p.Guide.Contains("朗读"))throw new Exception("Voice hint while disabled");
                    if(p.GuideY<p.TagY+34&&(p.GuideX<p.TagX+art.Length(entry.Tag,2)||
                        p.GuideX+art.Length(p.Guide,p.GuideScale)>p.ButtonX-(key.Length>0?26:0)))
                        throw new Exception("Word hint overlaps part of speech or voice button");
                }
                if(p.TagY==24&&57+art.Length(p.Title,p.TitleScale)>p.TagX)
                    throw new Exception("Title overlaps part of speech");
                if(key.Length>0&&p.TagX+art.Length(entry.Tag,2)>p.ButtonX-26)
                    throw new Exception("Tag overlaps voice button");
            }
        }
        var example=entries[3] with{Ipa=entries[5].Ipa};
        var overlay=art.Place(example,new Area(640,400,120,40),1280,720,350,"X",true);
        for(int i=0;i<1000;i++)art.Bubble(bounds,example,overlay);
        long start=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<20000;i++)art.Bubble(bounds,example,overlay);
        if(GC.GetAllocatedBytesForCurrentThread()!=start)throw new Exception("Bubble drawing allocated");
        Console.WriteLine("Bubble bounds, IPA, optional hints, long titles, 20k cached draws 0 bytes");
    }
}
