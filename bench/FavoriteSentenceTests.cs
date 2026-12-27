using System;
using DewWords;

internal static class FavoriteSentenceTests
{
    internal static void Run()
    {
        static void Check(string source,string word,string? translation,string expected,string? chinese)
        {
            int position=source.IndexOf(word,StringComparison.Ordinal);
            var actual=FavoriteSentence.Select(source,position,translation);
            if(position<0||actual!=(expected,chinese))
                throw new Exception($"Favorite sentence for {word}: {actual}, expected ({expected}, {chinese})");
        }
        Check("Good morning. Come in!","Come","（机翻）早上好。请进！","Come in!","（机翻）请进！");
        Check("Um... Have you ever seen a fairy? Yes!","fairy","嗯……你见过仙女吗？见过！",
            "Um... Have you ever seen a fairy?","嗯……你见过仙女吗？");
        Check("I can’t\r\n  stay... but I’ll be back! Bye.","stay",null,"I can’t stay... but I’ll be back!",null);
        Check("“Really?!” she asked. Let's go.","asked","“真的吗？！”她问。走吧。","“Really?!” she asked.",null);
        Check("Hi! “Welcome, farmer!”","farmer","嗨！“欢迎，农夫！”","“Welcome, farmer!”","“欢迎，农夫！”");
        Check("I saw Mr. Qi. Dr. Harvey opens at 10 a.m. today.","Harvey","我见到了齐先生。哈维医生今天上午十点开门。",
            "Dr. Harvey opens at 10 a.m. today.","哈维医生今天上午十点开门。");
        Check("M. Rasmodius paid 3.5g. Did you?","paid",null,"M. Rasmodius paid 3.5g.",null);
        Check("Come by 4 p.m. I'll wait.","wait","下午四点前来。我会等。","I'll wait.","我会等。");
        Check("Training Rod^Iridium Rod^^Fish Tank","Iridium","训练用鱼竿^铱金鱼竿^^鱼缸","Iridium Rod","铱金鱼竿");
        Check("Fishing\n\nI like fish.\nBye.","like",null,"I like fish.",null);
        Check("Stop! Look!","Look","快停下看！","Look!",null);
        Check("Stop! Where?","Where","停下？这里。","Where?",null);
        Check("Come in.","in","进来吧。别客气。","Come in.","进来吧。别客气。");
        foreach(string fallback in new[]{"全文\n你好。","任务摘要\n委托人：罗宾",MenuTranslation.GlossNote,"未匹配官方译文，以下为逐词参考",
            "部分文字暂无译文，保留英文\n你好。","Hello."})Check("Hello.","Hello",fallback,"Hello.",null);
        const string display="Hi.\nSuper\nstar\nfish.\nSuper\nstar^other",source="Hi. Superstar fish. Superstar";
        int offset=display.LastIndexOf("star",StringComparison.Ordinal);
        if(FavoriteSentence.SourcePosition(display,offset,source)!=source.LastIndexOf("star",StringComparison.Ordinal)||
            FavoriteSentence.SourcePosition(display,offset,"Hi. Other")!=-1||
            FavoriteSentence.SourcePosition(display,-1,source)!=-1||FavoriteSentence.Select(source,-1,null)!=("",null))
            throw new Exception("Original field selection after wrapping");
    }
}
