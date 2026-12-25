using System;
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
}
