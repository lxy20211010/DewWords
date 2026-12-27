using System;
using System.IO;
using System.Text;
using DewWords;

internal static class LexTests
{
    private sealed class FixedFont:IMetrics
    {
        public int Height=>16;
        public float Step(string s,int i)=>8;
        public bool Wrap(string s,int i,int x,int width)=>false;
    }
    public static void Run()
    {
        IndexFormats();
        OptionalWords();
        var lex=new Lexicon("src/assets/lex.bin");
        void Expect(string word,string zh)
        {
            var hit=lex.Find(word);
            if(hit<0||!lex.ReadTerms(hit).Meaning.Contains(zh))
                throw new Exception("Gloss missing or incorrect: "+word);
        }
        Expect("quail","鹌鹑"); Expect("quails","鹌鹑");
        Expect("quailing","畏缩"); Expect("quail egg","鹌鹑蛋"); Expect("quail eggs","鹌鹑蛋");
        Expect("ostriches","鸵鸟"); Expect("potatoes","土豆"); Expect("blueberries","蓝莓");
        Expect("sardines","沙丁鱼"); Expect("truffles","松露"); Expect("ducklings","小鸭");
        Expect("farm-fresh","农场"); Expect("laying","下蛋"); Expect("hazelnuts","榛子");
        Expect("copper ore","铜矿石"); Expect("prismatic shard","五彩碎片");
        var font=new FixedFont();
        var labels=new Page("Disabled^Default^Volume^Save changes^Enable^Item",0,0,500,font,lex,menuLabels:true);
        if(labels.Lookup(0).Meaning!="已禁用"||labels.Lookup(1).Meaning!="默认值"||labels.Lookup(2).Meaning!="音量"||
            labels.Lookup(3).Meaning!="保存更改"||labels.Lookup(5).Meaning!="启用"||!labels.Lookup(6).Meaning.Contains("物品"))
            throw new Exception("Menu label sense or phrase boundary");
        if(new Page("Volume",0,0,500,font,lex).Lookup(0).Meaning=="音量"||
           new Page("This volume",0,0,500,font,lex,menuLabels:true).Lookup(1).Meaning=="音量")
            throw new Exception("Standalone label sense leaked into prose");
        // Exercise the same entry and range used by mouse hover, gamepad and speech.
        void CheckCard(string word,string gloss)
        {
            string text="Look: "+word+"... Done!";
            var page=new Page(text,0,0,500,font,lex);
            int end=6+word.Length;
            int focus=page.StepWord(0,1,text.Length);
            var card=page.Lookup(focus);
            if(focus!=1||card.Head!=word||!card.Meaning.Contains(gloss)||page.VoiceText!=text||
               page.Hit(6*8,1,end-1)!=-1||page.Hit((end-1)*8,1,end)!=focus||
               page.StepWord(focus,1,text.Length)!=page.Marks.Count-1)
                throw new Exception($"Wrong word card: {word} -> {card.Head} / {card.Meaning}");
        }
        CheckCard("iridium-infused","铱");
        CheckCard("jack-o-lanterns","南瓜灯");
        CheckCard("Jack-O-Lantern","南瓜灯");
        CheckCard("jack-o'-lantern","南瓜灯");
        CheckCard("JACK‑O’‑LANTERNS","南瓜灯");
        CheckCard("cauldron","大锅");
        CheckCard("hotkeys","快捷键");
        CheckCard("S-sorry","抱歉");
        CheckCard("Th-thanks","谢谢");
        CheckCard("D-d-don’t","不");
        CheckCard("I-I'm","我");
        CheckCard("co-captainxyz","暂未收录");
        CheckCard("Sophia","索菲亚");
        CheckCard("Apples-friend","苹果的朋友");
        CheckCard("Meep","啾");
        CheckCard("Shearwater Bridge","桥");
        CheckCard("workin","工作");
        CheckCard("gift tastes","礼物喜好");
        CheckCard("critical chance","暴击率");
        CheckCard("AbigailMine","临时标识");
        ModVocabulary(lex,font);
        CheckCard("press any key","按任意键");
        CheckCard("out of range","超出范围");
        CheckCard("teleport","传送");
        CheckCard("Cauldrons","大锅");
        CheckCard("make quick work of","轻松搞定");
        CheckCard("pre-fabricated","预制");
        CheckCard("coop-dwelling","鸡舍");
        CheckCard("serpent-infested","飞蛇");
        CheckCard("making my head spin","头晕目眩");
        CheckCard("deviled","辛辣");
        CheckCard("chit-chatting","闲聊");
        CheckCard("unknown-madeup-word","暂未收录");
        var interrupted=new Page("B... But ste-...stego-...stegosonaurus!",0,0,500,font,lex);
        if(interrupted.Marks.Count!=2||interrupted.Lookup(0).Head!="But"||!interrupted.Lookup(1).Meaning.Contains("剑龙"))
            throw new Exception("False starts should not steal focus from the complete word");
        var time=new Page("I... I work on the 21st at 8 a.m. Th... Thanks!",0,0,500,font,lex);
        if(time.Lookup(0).Head!="I"||time.Lookup(1).Head!="I"||!time.Lookup(5).Meaning.Contains("序数")||
           time.Lookup(7).Head!="a.m"||!time.Lookup(7).Meaning.Contains("上午")||time.Lookup(8).Head!="Thanks")
            throw new Exception("Keep full words, ordinal suffixes and dotted time abbreviations distinct");
        var note=new Page("P.S. 50g...",0,0,500,font,lex);
        if(note.Marks.Count!=1||!note.Lookup(0).Meaning.Contains("附言"))
            throw new Exception("Dotted abbreviations must not enable gold suffix selection");
        foreach(string text in new[]{"QUAIL eggs!","Quail’s egg.","quail egg?"}){
            var page=new Page(text,0,0,500,font,lex);
            if(page.Hit(1,1,text.Length)!=0||page.Hit(1,1,5)!=-1||page.Lookup(0).Last!=1||
                page.Lookup(0).Meaning!="鹌鹑蛋")
                throw new Exception("Broken phrase: "+text);
        }
        if(lex.Find("quailxyz")!=-1)throw new Exception("Bad fallback");
        Console.WriteLine("Lexicon: "+lex.Count+" entries. Festivals, compounds, variants, phrases, delayed reveal, request and crop vocabulary passed.");
    }

    private static void ModVocabulary(Lexicon plain,IMetrics font)
    {
        var lex=new Lexicon("src/assets/lex.bin",isLoaded:id=>id=="FlashShifter.StardewValleyExpandedCP");
        var page=new Page("Lance met Victor. A lance and a victor.",0,0,760,font,lex);
        if(page.Lookup(0).Meaning!="兰斯"||page.Lookup(0).Other!="长矛"||page.Lookup(2).Meaning!="维克多"||
           !page.Lookup(4).Meaning.Contains("长矛")||page.Lookup(7).Meaning!="胜利者"||
           !new Page("Lance",0,0,760,font,plain).Lookup(0).Meaning.Contains("长矛"))
            throw new Exception("Character names must keep their common senses outside the mod");
        var menu=new Page("Knockback^Tile^Pinned^Pitch^Farm map^Gifted today",0,0,760,font,lex,menuLabels:true);
        if(menu.Lookup(0).Meaning!="击退"||menu.Lookup(1).Meaning!="图块"||!menu.Lookup(2).Meaning.Contains("置顶")||
           menu.Lookup(3).Meaning!="音高"||menu.Lookup(4).Last!=5||menu.Lookup(6).Last!=7||
           new Page("Pitch",0,0,760,font,lex).Lookup(0).Meaning=="音高"||
           new Page("Tile\nfloor",0,0,760,font,lex,menuLabels:true).Lookup(0).Meaning=="图块")
            throw new Exception("Separate Lookup Anything fields from ordinary dialogue and soft line breaks");
        var address=new Page("22nd 23rd Prairie Rd.",0,0,760,font,lex);
        if(!address.Lookup(0).Meaning.Contains("序数")||!address.Lookup(1).Meaning.Contains("序数")||
           !address.Lookup(3).Meaning.Contains("路")||lex.Find("nd")>=0)
            throw new Exception("Ordinal suffixes and street abbreviations");
        var halves=new Page("Big Bush L^Big Bush R^R",0,0,760,font,lex,menuLabels:true);
        if(halves.Lookup(2).Meaning!="左半边"||halves.Lookup(5).Meaning!="右半边"||halves.Lookup(6).Meaning=="右半边")
            throw new Exception("An isolated button must not be treated as a furniture suffix");
        var casual=new Page("Come 'n go. Syrup n' cream.",0,0,760,font,lex);
        if(casual.Lookup(1).Tag!="conj."||casual.Lookup(4).Tag!="conj."||lex.Find("n")>=0)
            throw new Exception("Spoken and must use the adjacent words");
        var wrapped=new Page("Blue Moon\nVineyard^Blue Moon^Vineyard",0,0,760,font,lex);
        if(wrapped.Lookup(0).Last!=2||wrapped.Lookup(0).Meaning!="蓝月葡萄园"||wrapped.Lookup(3).Last>=5)
            throw new Exception("A phrase can span soft wraps but not separate fields");
    }

    private static void OptionalWords()
    {
        var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"DewWords-"+Guid.NewGuid().ToString("N")));
        try{
            string path=Path.Combine(dir.FullName,"lex.bin"),extra=Path.Combine(dir.FullName,"extra.bin");
            File.Copy("src/assets/lex.bin",path);
            var core=new Lexicon(path);
            int quail=core.Find("quail");
            if(quail<0||core.Find("hotkeys")>=0)throw new Exception("Core-only dictionary");
            File.WriteAllBytes(extra,new byte[]{0,1});
            bool warned=false;
            var fallback=new Lexicon(path,m=>warned|=m.StartsWith("Extended dictionary"));
            if(!warned||fallback.Count!=core.Count||fallback.Find("quail")!=quail)throw new Exception("Damaged extension recovery");
            File.Copy(path,extra,true);
            if(new Lexicon(path).Find("quail")!=quail)throw new Exception("Extension shadowed a core word");
        }finally{Directory.Delete(dir.FullName,true);}
    }

    private static void IndexFormats()
    {
        string path=Path.GetTempFileName();
        try{
            // Empty values are valid context-dependent IPA entries. Lengths count bytes, not letters.
            byte[] body=Encoding.UTF8.GetBytes("a\0ab\0/ɑ/");
            foreach(bool compact in new[]{false,true}){
                using(var writer=new BinaryWriter(File.Create(path))){
                    writer.Write(Encoding.ASCII.GetBytes(compact?"DWI2":"DWI1"));
                    writer.Write(2);
                    if(compact){writer.Write((byte)2);writer.Write((byte)(body.Length-2));}
                    else{writer.Write(0);writer.Write(2);writer.Write(body.Length);}
                    writer.Write(body);
                }
                var index=new WordIndex(path,"DWI");
                if(index.Count!=2||index.Find("a")!=0||index.Find("ab")!=1||index.Find("abc")!=-1||
                    !index.Value(0).IsEmpty||Encoding.UTF8.GetString(index.Value(1))!="/ɑ/")
                    throw new Exception("Word index prefix or byte boundary");
                byte[] bytes=File.ReadAllBytes(path);
                void Reject(byte[] invalid){
                    File.WriteAllBytes(path,invalid);
                    try{_=new WordIndex(path,"DWI");}
                    catch(InvalidDataException){return;}
                    throw new Exception("Invalid word index accepted");
                }
                Reject(bytes[..^1]);
                int split=compact?8:12;
                bytes[split]=0;
                Reject(bytes);
                bytes[split]=2;
                bytes[bytes.Length-body.Length+1]=1;
                Reject(bytes);
            }
        }finally{File.Delete(path);}
    }
}
