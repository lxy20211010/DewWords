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
        foreach(string text in new[]{"QUAIL eggs!","Quail’s egg.","quail egg?"}){
            var page=new Page(text,0,0,500,font,lex);
            if(page.Hit(1,1,text.Length)!=0||page.Hit(1,1,5)!=-1||page.Lookup(0).Last!=1||
                page.Lookup(0).Meaning!="鹌鹑蛋")
                throw new Exception("Broken phrase: "+text);
        }
        if(lex.Find("quailxyz")!=-1)throw new Exception("Bad fallback");
        Console.WriteLine("Lexicon: "+lex.Count+" entries. Quail, variants, phrases, delayed reveal, request and crop vocabulary passed.");
    }
}
