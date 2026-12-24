using System;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using DewWords;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Quests;
using GameLexicon=StardewValley.BellsAndWhistles.Lexicon;

internal static class TaskTranslationTests
{
    private sealed class EmptyServices:IServiceProvider { public object? GetService(Type type)=>null; }
    private static T Empty<T>()=>(T)FormatterServices.GetUninitializedObject(typeof(T));

    internal static void Run(string gameDir)
    {
        using var content=new LocalizedContentManager(new EmptyServices(),Path.GetFullPath(Path.Combine(gameDir,"Content")));
        var previous=Game1.content;
        var oldGame=Game1.game1;
        var oldData=Game1.objectData;
        var player=typeof(Game1).GetField("_player",BindingFlags.Static|BindingFlags.NonPublic)!;
        var oldPlayer=player.GetValue(null);
        var farmer=Empty<Farmer>();
        typeof(Farmer).GetField("questLog")!.SetValue(farmer,new Netcode.NetObjectList<Quest>());
        var translation=new MenuTranslation();
        try{
            Game1.content=content;
            Game1.game1=Empty<Game1>();
            Game1.objectData=DataLoader.Objects(content);
            player.SetValue(null,farmer);
            int count=0;
            void Expect(IClickableMenu menu,string text,string? expected,bool tooltip=false)
            {
                string? actual=translation.Resolve(text,menu,tooltip);
                if(actual!=expected)throw new Exception($"Task translation {text}: expected {expected}, got {actual}.");
                count++;
            }

            var log=Empty<QuestLog>();
            var journal=new ResourceCollectionQuest{_questTitle="Gathering: Wood",_currentObjective="7/20 Wood collected"};
            journal.objective.Value=new DescriptionElement(@"Strings\StringsFromCSFiles:ResourceCollectionQuest.cs.13691",
                7,20,new StardewValley.Object{ItemId="388"});
            farmer.questLog.Add(journal);
            var source=new OfficialText("Strings/StringsFromCSFiles");
            Expect(log,"Gathering: Wood","收集：木材");
            Expect(log,"7/20 Wood\ncollected",string.Format(source.Chinese["ResourceCollectionQuest.cs.13691"],7,20,"木材"));
            Expect(log,"8/20 Wood collected",null);
            journal._currentObjective="8/20 Wood collected";
            Expect(log,journal._currentObjective,null);
            var fish=new FishingQuest{_questTitle="Fishing: Salmon",_currentObjective="Return to Willy."};
            fish.objective.Value=new DescriptionElement(@"Strings\Quests:ObjectiveReturnToNPC",new NPC());
            farmer.questLog.Add(fish);
            Expect(log,fish._questTitle,"钓鱼：鲑鱼");
            string returnToWilly=string.Format(new OfficialText("Strings/Quests").Chinese["ObjectiveReturnToNPC"],"威利");
            Expect(log,fish._currentObjective,returnToWilly);
            fish.objective.Value.translationKey="Strings/Quests:ObjectiveReturnToNPC";
            Expect(log,fish._currentObjective,returnToWilly);
            fish.objective.Value.translationKey+="Extra";
            Expect(log,fish._currentObjective,null);
            var hunt=new SlayMonsterQuest{_questTitle="Bounty: Dust Sprite"};
            hunt.monsterName.Value="Dust Spirit";
            farmer.questLog.Add(hunt);
            Expect(log,hunt._questTitle,"赏金：灰尘精灵");
            Expect(log,"Bounty: Dust Sprite",null,true);
            Expect(log,"Bounty: Dust Spirit",null);
            var social=new SocializeQuest{_currentObjective="7/28 people greeted"};
            social.objective.Value=new DescriptionElement(@"Strings\StringsFromCSFiles:SocializeQuest.cs.13802",7,28);
            farmer.questLog.Add(social);
            Expect(log,social._currentObjective,string.Format(source.Chinese["SocializeQuest.cs.13802"],7,28));
            var delivery=new ItemDeliveryQuest{_questTitle="Delivery: Maru"};
            farmer.questLog.Add(delivery);
            Expect(log,delivery._questTitle,"送货：玛鲁");

            var board=Empty<SpecialOrdersBoard>();
            var orders=new OfficialText("Strings/SpecialOrderStrings");
            string robin=orders.English["Robin2_Text"].Replace("{Resource:Text}","Stone");
            Expect(board,robin,orders.Chinese["Robin2_Text"].Replace("{Resource:Text}","石头").Trim());
            Expect(board,robin.Replace("Stone","Diamond Stone"),null);
            string lewis=orders.English["Lewis_Text"].Replace("{Text}",orders.English["Lewis_RE_Text_0"])
                .Replace("{Crop:TextPluralCapitalized}","Pumpkins").Replace("{Crop:TextPlural}","Pumpkins");
            string expected=orders.Chinese["Lewis_Text"].Replace("{Text}",orders.Chinese["Lewis_RE_Text_0"])
                .Replace("{Crop:TextPlural}","南瓜").Trim();
            Expect(board,lewis,expected);
            Expect(log,lewis.Replace(' ','\n'),expected);
            Expect(log,lewis+"!",null);
            Expect(board,lewis,null,true);
            var shipping=Empty<ShippingMenu>();
            Expect(shipping,"Day 21 of Fall, Year 1",string.Format(source.Chinese["Utility.cs.5678"],21,"秋季",1));
            Expect(shipping,"Pumpkin x320g . . .","南瓜 × 320 金");
            Expect(shipping,"Pumpkin x320g today",null);
            Expect(shipping,"Unknown x320g",null);
            Expect(log,"Pumpkin x320g",null);
            var animal=Empty<AnimalQueryMenu>();
            animal.animal=new FarmAnimal{Name="Miso",moodMessage={Value=1}};
            Expect(animal,"Parent: Coco","父母：Coco");
            Expect(animal,"Miso looks really\nhappy today!","Miso看起来心情很不错！");
            Expect(animal,"Coco looks really happy today!",null);
            Expect(animal,"Sell for 1349g","出售，要价为 1349 金",true);
            Expect(animal,"Sell for -1g",null,true);
            Expect(animal,"Please choose a Barn for your White Cow","请为你的白色的牛选择一个畜棚");
            Expect(Empty<CarpenterMenu>(),"Select a Barn to upgrade","选择一个畜棚来升级");
            Expect(Empty<ProfileMenu>(),"Fall 13","秋季 13 日");
            Expect(Empty<ProfileMenu>(),"Fall 29",null);
            Expect(Empty<ProfileMenu>(),"Single","单身");
            var pond=Empty<PondQueryMenu>();
            var ui=new OfficialText("Strings/UI");
            PromptTests.Run(translation);
            var carpenter=Empty<CarpenterMenu>();
            var buildings=new OfficialText("Strings/Buildings");
            foreach(var (field,label) in buildings.English)
                if(!label.Contains('{')&&buildings.Chinese.TryGetValue(field,out string? zh)&&label!=zh)
                    Expect(carpenter,label.Replace(' ','\n'),zh.Trim().Replace('^','\n'));
            Expect(carpenter,"Upgrade from Coop","升级鸡舍",true);
            Expect(carpenter,"Upgrade from Unlisted Building",null,true);
            Expect(Empty<BuildingSkinMenu>(),"Select an appearance for your Coop.","选择鸡舍的外观");
            var confirm=Empty<DialogueBox>();
            confirm.isQuestion=true;
            var locations=new OfficialText("Strings/Locations");
            const string nursery="ScienceHouse_Carpenter_UpgradeHouse2",remove="Carpenter_DemolishCabinConfirm";
            Expect(confirm,string.Format(ui.English[remove],"Sky"),string.Format(ui.Chinese[remove],"Sky"));
            Expect(confirm,string.Format(locations.English[nursery],"65,000",100),string.Format(locations.Chinese[nursery],"65,000",100));
            Expect(confirm,string.Format(locations.English[nursery],"65,00",100),null);
            foreach(string field in new[]{"ScienceHouse_Carpenter_CommunityUpgrade1","ScienceHouse_Carpenter_CommunityUpgrade2"})
                Expect(confirm,locations.English[field].Replace('^','\n'),locations.Chinese[field].Replace('^','\n'));
            Expect(Empty<GeodeMenu>(),ui.English["GeodeMenu_Description"],ui.Chinese["GeodeMenu_Description"].Replace('^','\n'));
            var catalogue=Empty<ShopMenu>();
            var placement=Empty<RenovateMenu>();
            foreach(var (pair,prefix) in new[]{(locations,"ScienceHouse_Renovation_"),(new OfficialText("Strings/1_6_Strings"),"Renovation_")}){
                foreach(var (id,english) in pair.English){
                    if(!id.StartsWith(prefix,StringComparison.Ordinal))continue;
                    var a=english.Split('/');var b=pair.Chinese[id].Split('/');
                    Expect(catalogue,a[0],b[0]);
                    Expect(catalogue,a[1],b[1],true);
                    Expect(placement,a[2],b[2]);
                }
            }
            var purchase=Empty<PurchaseAnimalsMenu>();
            var farm=new OfficialText("Strings/FarmAnimals");
            foreach(var (id,label) in farm.English)
                if(id.StartsWith("DisplayType_",StringComparison.Ordinal))Expect(purchase,label,farm.Chinese[id]);
            Expect(purchase,"Choose a Coop for your new White Chicken","选择一个鸡舍来安置你的新白色的鸡");
            Expect(purchase,"White Chickens Can't Live There.","白色的鸡不能住在那里。");
            const string chicken="PurchaseAnimalsMenu.cs.11334",home="PurchaseAnimalsMenu.cs.11335";
            Expect(purchase,source.English[chicken]+"\n"+source.English[home],source.Chinese[chicken]+"\n"+source.Chinese[home],true);
            var objects=new OfficialText("Strings/Objects");
            string gem=objects.Chinese["Diamond_Name"];
            foreach(var (id,en) in ui.English){
                if(id.StartsWith("PondQuery_StatusRequestPending",StringComparison.Ordinal)){
                    string request=string.Format(en,"Diamonds",2,"Diamond");
                    Expect(pond,request,string.Format(ui.Chinese[id],gem,2,gem));
                    Expect(pond,GameLexicon.capitalize(string.Format(en,"Diamond","a","Diamond")),
                        string.Format(ui.Chinese[id],gem,ui.Chinese["PondQuery_StatusRequestOneCount"],gem));
                    Expect(pond,string.Format(en,"Diamond","an","Diamond"),null);
                }else if(id.StartsWith("PondQuery_StatusRequestComplete",StringComparison.Ordinal)&&en.Contains("{0}"))
                    Expect(pond,string.Format(en,"Diamond"),string.Format(ui.Chinese[id],gem));
            }
            Expect(pond,string.Format(ui.English["PondQuery_StatusRequestPending_Demanding1"],"Diamonds",2)
                .Replace("! We need 2","! We need 3"),null);
            if(animal.animal.moodMessage.Value!=1||journal._currentObjective!="8/20 Wood collected")
                throw new Exception("Translation changed the displayed state.");
            translation.Clear();
            Expect(log,"Gathering: Wood","收集：木材");
            Expect(board,lewis,expected);
            Console.WriteLine($"Task, shipping and farm labels: {count} OK.");
        }finally{
            translation.Clear();
            Game1.content=previous;
            Game1.objectData=oldData;
            Game1.game1=oldGame;
            player.SetValue(null,oldPlayer);
        }
    }
}
