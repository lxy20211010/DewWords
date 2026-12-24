using System;
using System.Runtime.Serialization;
using DewWords;
using StardewValley;
using StardewValley.Menus;

internal static class PromptTests
{
    internal static void Run(MenuTranslation translation)
    {
        var box=(DialogueBox)FormatterServices.GetUninitializedObject(typeof(DialogueBox));
        int count=0;
        void Expect(string text,string? expected){
            string? actual=translation.Resolve(text,box);
            if(actual!=expected)throw new Exception($"System prompt {text}: expected {expected}, got {actual}.");
            count++;
        }

        box.isQuestion=true;
        Expect("Eat Egg?","要吃掉“蛋”吗？");
        Expect("Drink Coffee?","要喝掉“咖啡”吗？");
        Expect("Buy a ticket to Calico\nDesert for 500g?","是否确定花费 500 金购买前往卡利科沙漠的车票？");
        Expect("Give Robin her secret gift?","要把神秘礼物交给罗宾吗？");
        Expect("Eat Unknown Mod Item?",null);
        Expect("Buy a ticket for -3g?",null);
        Expect("Yes (Costs 20,000g)","是（花费 20,000 金）");
        Expect("Yes (Costs 2,00g)",null);
        box.isQuestion=false;
        Expect("It's locked... (Open 9:00am - 9:00pm)","上锁了……（营业时间：上午9:00~下午9:00）");
        Expect("It's locked... (Open 9:00 AM - 4:00 PM)","上锁了……（营业时间：上午9:00~下午4:00）");
        Expect("It's locked... (Open 9:80am - 4:00pm)",null);
        Expect("You're not good enough friends with Robin to enter her bedroom.","只有罗宾的好朋友才能进入她的卧室。");
        Expect("You fell 12 levels. Ouch!","你掉了 12 层。痛！");
        Expect("Sorry... You have the money, but I also need 100 pieces of hardwood.","抱歉……你虽然有足够的钱，但我同时还需要 100 块硬木。");
        Expect("Pieces of Hay: 20/240","干草堆：20/240");
        Expect("Pieces of Hay: 20/{1}",null);
        Expect("I've scared off 14 crows.","我已经吓走了 14 只乌鸦。");
        Expect("You received an Apple!","你获得了“苹果”！");
        Expect("You received Green Tea x2 !","你获得了“绿茶”x2！");
        Expect("You've already given Robin 2 gifts this week! That's enough.","你这周已经给了罗宾2次礼物了！不能再给了。");
        Expect("Only a master of the five ways may enter. (3/5)","只有精通五道的人才能进入。（3/5）");
        const string crops="Total Crops: 9  ^Crops Ready: 3  ^Unwatered Crops: 2  ^";
        const string dirt="Open Tilled Soil: 4  ^Forage Items: 1  ^Machines Ready: 8  ^";
        const string translated="农作物总量：9\n可收成农作物：3\n未浇水的农作物：2\n";
        const string soil="开耕土壤：4\n采集道具数：1\n已完成机器：8";
        const string report="Meadow Farm Analysis:^--------------^Pieces Of Hay: 30/240 ^"+crops+
            "Crops Ready In Greenhouse: 12  ^"+dirt+"Farm Cave Ready: Yes";
        const string expected="Meadow农场报告：\n--------------\n干草：30/240\n"+translated+
            "温室中可收成农作物：12\n"+soil+"\n山洞已就绪：是";
        typeof(Farmer).GetField("farmName")!.SetValue(Game1.player,new Netcode.NetString("Meadow"));
        Expect(report,expected);
        Expect(report.Replace("Forage Items: 1  ^","").Replace("Yes","No"),
            expected.Replace("采集道具数：1\n","").Replace("：是","：否"));
        Expect("Location Analysis:^--------------^"+crops+dirt,"地点报告：\n--------------\n"+translated+soil);
        Expect(("Pelican Town Analysis:^--------------^"+crops+dirt).Replace('^','\n'),
            "鹈鹕镇的报告：\n--------------\n"+translated+soil);
        Expect(report.Replace("Meadow","Elsewhere"),null);
        Expect(report.Replace("Crops Ready: 3  ^",""),null);
        Expect(report.Replace("Yes","Maybe"),null);
        Expect(report+"^Extra field: 17",null);
        box.characterDialogue=(Dialogue)FormatterServices.GetUninitializedObject(typeof(Dialogue));
        Expect("You fell 12 levels. Ouch!",null);
        Console.WriteLine($"System prompts: {count} translations and guard checks.");
    }
}
