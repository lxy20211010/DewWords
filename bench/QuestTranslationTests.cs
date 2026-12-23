using System;
using System.Collections.Generic;
using System.IO;
using DewWords;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.GameData.Objects;
using StardewValley.Monsters;
using StardewValley.Quests;

internal static class QuestTranslationTests
{
    private const string Prefix=@"Strings\StringsFromCSFiles:";
    private static void Check(bool ok,string message){if(!ok)throw new Exception("Daily quest "+message);}

    internal static void Run(string gameDir)
    {
        var content=Game1.content;
        var data=Game1.objectData;
        var language=LocalizedContentManager.CurrentLanguageCode;
        using var local=new LocalizedContentManager(new GameServiceContainer(),Path.Combine(gameDir,"Content"));
        var pickups=new Pickups();
        try{
            Game1.content=local;
            Game1.objectData=local.Load<Dictionary<string,ObjectData>>("Data/Objects");
            var texts=new OfficialText("Strings/StringsFromCSFiles");
            string En(string key,params object[] args)=>string.Format(local.PreprocessString(texts.English[key]),args);
            string Zh(string key,params object[] args)=>string.Format(local.PreprocessString(texts.Chinese[key]),args);
            var maru=new NPC();
            maru.name.Value="Maru";
            var salmon=new StardewValley.Object{ItemId="139"};
            var delivery=new ItemDeliveryQuest();
            delivery.target.Value="Maru";
            delivery.ItemId.Value="139";
            delivery.moneyReward.Value=225;
            const string body="ItemDeliveryQuest.cs.13580",gold="ItemDeliveryQuest.cs.13607",thanks="ItemDeliveryQuest.cs.13610";
            delivery.parts.Add(new DescriptionElement(Prefix+body,salmon));
            delivery.parts.Add(new DescriptionElement(Prefix+gold,225));
            delivery.parts.Add(new DescriptionElement(Prefix+thanks,maru));
            string posted=En(body,"Salmon")+En(gold,225)+En(thanks,"Maru");
            delivery._questDescription=posted;
            string expected=Zh(body,"鲑鱼")+Zh(gold,225)+Zh(thanks,"玛鲁");
            Check(QuestTranslation.Resolve(delivery)==expected,"complete delivery, gold and thanks");
            delivery.parts[0].translationKey=Prefix.Replace('\\','/')+body;
            Check(QuestTranslation.Resolve(delivery)==expected,"mixed separators in the same quest");
            Check(QuestTranslation.Resolve(delivery)==expected&&delivery._questDescription==posted&&delivery.parts.Count==3
                &&delivery.moneyReward.Value==225&&!delivery.accepted.Value,"repeat without mutation");
            delivery._questDescription+=" edited";
            string? summary=QuestTranslation.Resolve(delivery);
            Check(summary!=null&&summary.StartsWith("任务摘要")&&summary.Contains("玛鲁")&&summary.Contains("鲑鱼")&&summary.Contains("225"),"modified posting");

            const string gather="ResourceCollectionQuest.cs.13674",fish="FishingQuest.cs.13248",hunt="SlayMonsterQuest.cs.13764";
            var resource=new ResourceCollectionQuest();
            resource.parts.Add(new DescriptionElement(Prefix+gather,20,new StardewValley.Object{ItemId="388"}));
            resource.parts.Add(new DescriptionElement(Prefix+gold,200));
            resource._questDescription=En(gather,20,"Wood")+En(gold,200);
            Check(QuestTranslation.Resolve(resource)==Zh(gather,20,"木材")+Zh(gold,200),"collection");
            var fishing=new FishingQuest();
            fishing.parts.Add(new DescriptionElement(Prefix+fish,150,2,salmon));
            fishing._questDescription=En(fish,150,2,"Salmon");
            Check(QuestTranslation.Resolve(fishing)==Zh(fish,150,2,"鲑鱼"),"gender-specific fishing");
            var huntQuest=new SlayMonsterQuest();
            var slime=new Monster();
            slime.name.Value="Green Slime";
            huntQuest.parts.Add(new DescriptionElement(Prefix+hunt,3,slime));
            huntQuest._questDescription=En(hunt,3,"Green Slime");
            Check(QuestTranslation.Resolve(huntQuest)==Zh(hunt,3,"绿色史莱姆"),"monster");
            huntQuest.parts.Clear();
            huntQuest.parts.Add(new DescriptionElement(Prefix+hunt,3,new DescriptionElement(Prefix+"SlayMonsterQuest.cs.13772")));
            huntQuest._questDescription=En(hunt,3,En("SlayMonsterQuest.cs.13772"));
            Check(QuestTranslation.Resolve(huntQuest)==Zh(hunt,3,Zh("SlayMonsterQuest.cs.13772")),"nested");
            Check(QuestTranslation.Resolve(new Quest())==null,"unrelated quest");
            Check(LocalizedContentManager.CurrentLanguageCode==language,"unchanged game language");
            Console.WriteLine("Daily quests: delivery, collection, fishing, monsters, nested text and fallback OK");
        }finally{
            QuestTranslation.Clear();
            pickups.Clear();
            Game1.objectData=data;
            Game1.content=content;
        }
    }
}
