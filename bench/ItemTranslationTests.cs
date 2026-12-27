using System;
using System.IO;
using System.Runtime.Serialization;
using DewWords;
using StardewValley;
using StardewValley.Menus;

internal static class ItemTranslationTests
{
    private sealed class EmptyServices:IServiceProvider{ public object? GetService(Type type)=>null; }
    private static T Empty<T>()=>(T)FormatterServices.GetUninitializedObject(typeof(T));

    public static void Run(string gameDir)
    {
        var previous=Game1.content;
        using var local=new LocalizedContentManager(new EmptyServices(),Path.GetFullPath(Path.Combine(gameDir,"Content")));
        try{
            Game1.content=local;
            Check();
        }finally{Game1.content=previous;}
    }

    private static void Check()
    {
        var tr=new MenuTranslation();
        var bag=Empty<ItemGrabMenu>();
        var shop=Empty<ShopMenu>();
        var craft=Empty<CraftingPage>();
        int count=0;
        void Expect(IClickableMenu? menu,string text,string? expected,bool tip=true)
        {
            string? got=tr.Resolve(text,menu,tip);
            if(got!=expected)throw new Exception($"Item translation: {text} got {got??"<null>"}, wanted {expected??"<null>"}.");
            count++;
        }

        // A toolbar reader has no parent menu. Check the entire card, including its coin label.
        Expect(null,"Crystal Fruit","水晶果");
        Expect(null,"Fruit","水果");
        Expect(null,"A delicate fruit that pops up from the snow.","一种在冬天出现的美味水果。");
        Expect(null,"+113 Energy","+113 能量");
        Expect(null,"+50 Health","+50 生命值");
        Expect(null,"225g","225 金");
        Expect(null,"1,250g","1,250 金");
        Expect(null,"225g",null,false);
        foreach(string bad in new[]{"225","0225g","2,25g","-225g","225g!"})Expect(null,bad,null);

        foreach(bool tip in new[]{false,true}){
            Expect(shop,"Oyster x1","牡蛎 x1",tip);
            Expect(shop,"Oyster x5","牡蛎 x5",tip);
            Expect(shop,"Fish Smoker (Recipe)","熏鱼机（配方）",tip);
            Expect(shop,"Apple Wine x12","苹果果酒 x12",tip);
        }
        Expect(shop,"Requires 5\nOmni Geode","需要 5 个\n万象晶球");
        Expect(shop,"Requires 10\nDiamond","需要 10 个\n钻石");
        Expect(shop,"Requires 0\nDiamond",null);
        Expect(shop,"Requires 3\nUnknown Object",null);
        Expect(bag,"Requires 5\nOmni Geode",null);
        var code=new OfficialText("Strings/StringsFromCSFiles");
        const string donation="Object.cs.13078";
        string unsold="Quartz x1\n\n"+code.English[donation];
        Expect(shop,unsold,"石英 x1\n\n"+code.Chinese[donation]);
        Expect(shop,unsold+"!",null);
        Expect(shop,unsold.Replace("x1","x0"),null);
        Expect(bag,unsold,null);
        Expect(craft,"Number Crafted: 3","已打造数目：3");
        Expect(craft,"Times Cooked: 14","烹饪次数：14");
        Expect(craft,"Bait x5","鱼饵 x5");
        Expect(bag,"Level 13 Sword","13 级剑");
        Expect(bag,"Level 7 Club","7 级锤");
        Expect(bag,"Level 8 Dagger","8 级匕首");
        Expect(bag,"Custom-tailored Sneakers","特制运动鞋");
        Expect(bag,"When trashing an item, you reclaim 45% of the value.","丢弃物品时，你能回收物品价值的 45%。");
        Expect(bag,"Smoked Tuna","烟熏金枪鱼");
        Expect(bag,"Aged Tuna Roe","腌制的金枪鱼鱼籽");
        Expect(bag,"Tuna Bait","金枪鱼鱼饵");
        Expect(bag,"A whole Tuna, smoked to\nperfection.","一整条金枪鱼，烟熏风味恰到好处。");
        Expect(bag,"Dried Apples","苹果干");
        Expect(bag,"Dried Peaches","桃子干");
        Expect(bag,"Dried Cherries","樱桃干");
        Expect(bag,"Dried Cranberries","蔓越莓干");
        Expect(bag,"Cranberry Wine","蔓越莓果酒");
        Expect(bag,"Chewy pieces of dried Apple.","用苹果制成的果干，有嚼劲。");
        Expect(bag,"Shoots a magic arrow at nearby enemies every 1.6 seconds, dealing 23-28 damage.",
            "每隔 1.6 秒向附近的敌人射出魔法箭，造成 23-28 点伤害。");
        Expect(bag,"Summons a level 1 parrot companion, who grants you a low chance to find gold coins when slaying monsters.",
            "召唤一只跟随你的 1 级鹦鹉，使得杀怪时有较低概率掉落金币。");

        var objects=new OfficialText("Strings/Objects");
        const string left="SmallGlowRing_Description",right="SmallMagnetRing_Description";
        Expect(bag,objects.English[left]+"\n\n"+objects.English[right],objects.Chinese[left]+"\n\n"+objects.Chinese[right]);
        void Description(string title,string text,string expected)
        {
            if(tr.ItemDescription(title,text)!=expected.Trim()||tr.ItemDescription("",text)!=null||
                tr.ItemDescription(title+"!",text)!=null||tr.ItemDescription(title,text+"!")!=null)
                throw new Exception("Item disambiguation failed for "+title);
            count+=4;
        }
        foreach(var (table,ids) in new[]{
            ("Objects",new[]{"FossilizedLeg","PrehistoricTibia"}),
            ("BigCraftables",new[]{"Chest","StoneChest"}),
            ("Weapons",new[]{"DwarfDagger","DwarfSword"})}){
            var pair=new OfficialText("Strings/"+table);
            foreach(string id in ids)
                Description(pair.English[id+"_Name"],pair.English[id+"_Description"].Replace(' ','\n'),pair.Chinese[id+"_Description"]);
        }
        var hats=new OfficialText("Data/hats");
        foreach(string id in new[]{"77","BlueBow"}){
            var en=hats.English[id].Split('/');
            Description(en[5],en[1],hats.Chinese[id].Split('/')[1]);
        }
        foreach(string bad in new[]{"Oyster x0","Oyster x04","Oyster x-3","Oyster x3?","Other mod x3","Fish Smoker (Recipe)!",
            "Times Cooked: +1","Number Crafted: 01","Level -1 Sword","Level 3 Sword!","Unknown Tuna Bait","Smoked Unknown",
            "Dried NotAnItem","A whole Tuna, smoked to perfection?"})
            Expect(shop,bad,null);
        Expect(Empty<DialogueBox>(),"Oyster x1",null,false);
        tr.Clear();
        Expect(bag,"Dried Apples","苹果干");
        Console.WriteLine($"Item, equipment, product, crafting and rejection tests: {count} OK.");
    }
}
