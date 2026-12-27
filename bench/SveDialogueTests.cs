using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.Serialization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using DewWords;
using StardewValley;
using StardewValley.Menus;

internal static class SveDialogueTests
{
    private const string Notes="src/assets/sve.tsv";
    private static T Empty<T>()=>(T)FormatterServices.GetUninitializedObject(typeof(T));
    private static string? Param(string key,int slot,string value)=>key==SveDialogue.PurchaseKey&&slot==2
        ?value switch {"Parsnip"=>"防风草","Blue Moon Wine"=>"蓝月葡萄酒",_=>null}
        :SveDialogue.Variable(slot) switch {
        "%time"=>value=="3:10 pm"?"下午3:10":null,
        "@"=>value is "June" or "Red Fox"?value:null,
        "%farm"=>value=="Green Hill"?value:null,
        _=>value
    };
    private static void Check(bool ok,string what)
    {
        if(!ok)throw new Exception("SVE: "+what);
    }

    internal static void Run()
    {
        var table=new SveDialogue();
        var box=Empty<DialogueBox>();
        var npc=Empty<NPC>();
        typeof(Character).GetField("name")!.SetValue(npc,new Netcode.NetString("Nova"));
        var d=Empty<Dialogue>();
        box.characterDialogue=d;d.speaker=npc;
        bool ran=false;
        void Line(string text)=>d.dialogues=new(){new DialogueLine(text,()=>ran=true)};
        string? Get(string shown)=>table.Resolve(shown,box,Param);
        const string en="Hello @, how is %farm today?$2#$b#%pet and %kid1 are here.$h#$e#See you!$1";
        const string zh="你好，@，%farm今天怎么样？$2#$b#%kid1和%pet在这里。$h#$e#再见！$1";
        table.Add("Nova.Intro",en,zh);
        Line("Hello Red Fox, how is Green Hill today?");
        Check(Get("how is Green^Hill")=="你好，Red Fox，Green Hill今天怎么样？","word wrap and names");
        Check(Get("See you!")==null,"hidden page");
        Line("Ollie and Jo are here.");
        Check(Get("Ollie and Jo are here.")=="Jo和Ollie在这里。","name reordering");
        Line("See you!");
        Check(Get("See you!")=="再见！"&&table.Find("See you!","Other",null,Param)==null,"speaker");
        table.Add("Nova.Clock","It is %time at the mill.","磨坊现在是%time。");
        Check(table.Find("It is 3:10 pm at the mill.",null,null,Param)=="磨坊现在是下午3:10。","clock");
        Check(table.Find("It is something at the mill.",null,null,Param)==null,"invalid time");
        table.Add("Nova.Repeat","@, you are really @?","@，你真是@吗？");
        Check(table.Find("June, you are really Jo?","Nova",null,Param)==null,"repeated slot");
        table.Add("Nova.Name","Meet me at the pier, @.","码头见，@。");
        table.Add("Nova.Married","Meet me at the pier, my dear.","码头见，亲爱的。");
        Check(table.Find("Meet me at the pier, my dear.","Nova",null,Param)=="码头见，亲爱的。","literal endearment");
        Check(table.Find("Meet me at the pier, June.","Nova",null,Param)=="码头见，June。","actual name");
        Check(table.Find("Meet me at the pier, my dear.","Nova",null,(_,_,v)=>v)==null,"name collision");
        table.Add("Nova.Branch","$p 23#Visit the hill.$1|Go down to the beach.$2","$p 23#去山上。$1|下去海滩。$2");
        Line("Visit the hill.");
        Check(Get("Visit the hill.")=="去山上。","selected branch");
        table.Add("Nova.Decision","$query SOME_FLAG#Left side|Right side","$query SOME_FLAG#左侧|右侧");
        Line("Right side");
        Check(Get("Right side")=="右侧","query without evaluating");
        table.Add("Nova.Gift","A little present for you.[11 22]$1","给你一份小礼物。[11 22]$1");
        table.Add("Nova.Other","This is another gift.[440]","还有这件礼物。[441]");
        Line("A little present for you.");
        Check(Get("A little present for you.")=="给你一份小礼物。"&&!ran,"item command");
        Line("This is another gift.");
        Check(Get("This is another gift.")==null,"mismatched item command");
        table.Add("Nova.Tail","One more...[11]$#$e#All done.","再给你一份……[11]$#$e#好啦。");
        table.Add("Nova.OtherTail","Another one...[11]$#$e#Done.","再来一份……[12]$#$e#完毕。");
        Line("One more...$");
        Check(Get("One more...$")=="再给你一份……"&&!ran,"gift keeps dangling dollar");
        Line("One more...");
        Check(Get("One more...")=="再给你一份……"&&Get("One more...$")==null&&!ran,"gift drops dollar");
        Line("Another one...$");
        Check(Get("Another one...$")==null&&table.Find("One more...$","Other",null,Param)==null,"gift alias scope");
        table.Add("Nova.Break","First.$0#$b$Second.","开头。$0#$b#第二句。");
        Line("Second.");Check(Get("Second.")=="第二句。","damaged separator");
        table.Add("Nova.Pair","Hello sir.$0^Hello ma'am.$1","先生好。$0^女士好。$1");
        Line("Hello ma'am.");Check(Get("Hello ma'am.")=="女士好。"&&Get("Hello sir.")==null,"selected variant");
        table.Add("String.42","This way to the old town^Here is the lake","前往旧城区^这里是湖");
        Check(table.Find("Here is the lake","String",null,Param)==null,"multiline sign");
        table.Add("Nova.Choices","$q 1 go#Leave now?#$r 1 0 stay#Wait.#$r 2 0 yes#Go.",
                  "$q 1 go#现在走吗？#$r 1 0 stay#等等。#$r 2 0 yes#走吧。");
        Line("Leave now?");box.isQuestion=true;box.responses=new[]{new Response("stay","Wait.")};
        Check(Get("Leave now?")=="现在走吗？"&&Get("Wait.")=="等等。"&&Get("Go.")==null,"visible answers");
        box.characterDialogue=null;
        Check(Get("Leave now?")=="现在走吗？","event question without an NPC");
        box.responses=new[]{new Response("other","Wait.")};
        Check(Get("Leave now?")==null,"unrelated event question");
        box.characterDialogue=d;
        box.responses=new[]{new Response("yes","Wait.")};
        Check(Get("Wait.")==null,"wrong response ID");
        box.responses=new[]{new Response("yes","Wait."),new Response("stay","Wait.")};
        Check(Get("Wait.")==null&&!ran,"ambiguous choices or action executed");
        table.LinkChoices(new Dictionary<string,string>{{"Wizard.8hearts.14","Ask?#$r -1 0 wizard_event3#"},{"Wizard.8hearts.15","That was kind."}},
            new Dictionary<string,string>{{"Wizard.8hearts.15","真贴心。"},{"Wizard.8hearts.14","问问？#$r -1 0 wizard_event3#"}});
        table.Add("Wizard.8hearts.15","That was kind.#$r -1 0 wizard_event4#","真贴心。#$r -1 0 wizard_event4#");
        box.responses=new[]{new Response("wizard_event3","That was kind.")};
        Check(Get("That was kind.")=="真贴心。","split choice");
        box.responses=new[]{new Response("wizard_event4","That was kind.")};
        Check(Get("That was kind.")==null,"split choice ID");
        table.Add("Linus.Event2.05","$y 'Ready now?_Yes._Great!_No._Maybe later.'","$y '准备好了吗？_好了。_太好了！_没有。_下次吧。'");
        typeof(Character).GetField("name")!.SetValue(npc,new Netcode.NetString("Linus"));
        Line("Ready now?");box.responses=new[]{new Response("quickResponse1","Yes."),new Response("quickResponse3","No.")};
        Check(Get("Yes.")=="好了。"&&Get("Ready now?")=="准备好了吗？"&&Get("Great!")==null,"quick question");
        table.Add("Nova.A","See you!$2","明天见！$2");
        Check(table.Find("See you!","Nova",null,Param)==null,"conflicting meanings");
        foreach(var invalid in new[]{"$q 1 go#走吗？#$r 2 0 changed#等等。","$q 1 go#走吗？|$r 1 0 stay#等等。","走吗？"}){
            var broken=new SveDialogue();
            broken.Add("Nova.Broken","$q 1 go#Ready?#$r 1 0 stay#Wait.",invalid);
            Check(broken.Find("Ready?","Nova",null,Param)==null,"misaligned commands");
        }
        table.Add("Nova.Bad","This is a %random story.","这是%random故事。");
        table.Add("Nova.Bad2","Home of @.","%farm的家。");
        Check(table.Find("This is a wild story.","Nova",null,Param)==null&&
              table.Find("Home of Jo.","Nova",null,Param)==null,"unknown or mismatched variables");
        var capped=new SveDialogue();
        for(int i=0;i<257;i++)capped.Add("Nova."+i,"I am visiting stop "+i+" with @.","我和@在第"+i+"站。");
        capped.Add("Nova.Ok","The library is open today!$1","今天图书馆开放！");
        Check(capped.Find("I am visiting stop 3 with June.",null,null,Param)==null&&
              capped.Find("The library is open today!",null,null,Param)=="今天图书馆开放！","isolated template limit");
        var all=new ModTextIndex();
        all.Add("Unrelated",new Dictionary<string,string>{{"Nova.Intro",en}},new Dictionary<string,string>{{"Nova.Intro",zh}});
        Check(all.Sve==null,"unrelated pack");
        all.Add(SveDialogue.Id,new Dictionary<string,string>{{"Nova.Intro",en}},new Dictionary<string,string>{{"Nova.Intro",zh}});
        Check(all.Sve!=null,"pack detection");all.DisableShared();
        Check(all.Sve==null,"partial scan");
        const string shared="These flowers grow in the winter.";
        box.isQuestion=false;box.responses=null;Line(shared);
        foreach(bool otherMod in new[]{true,false}){
            var collision=new ModTextIndex();
            collision.Add(SveDialogue.Id,new Dictionary<string,string>{{"a",shared}},new Dictionary<string,string>{{"a","冬天开花。"}});
            collision.Add(otherMod?"Other":SveDialogue.Id,new Dictionary<string,string>{{"b",otherMod?shared:shared+"$h"}},
                new Dictionary<string,string>{{"b","冬天生长。"}});
            Check(collision.Sve!.Resolve(shared,box,Param,collision)==null,"shared ambiguity");
        }
        Context();
        ItemTooltips();
        Letters();
        Console.WriteLine("SVE dialogue: pages, slots, responses, conditional branches, speaker and collision checks OK.");
        if(Environment.GetEnvironmentVariable("DEWWORDS_MOD_SAMPLES") is string root&&File.Exists(Path.Combine(root,"sve.jsonl")))
            Replay(root);
    }

    private static void Context()
    {
        var table=new SveDialogue();
        var box=Empty<DialogueBox>();
        var d=box.characterDialogue=Empty<Dialogue>();
        var npc=d.speaker=Empty<NPC>();
        typeof(Character).GetField("name")!.SetValue(npc,new Netcode.NetString("Nova"));
        DialogueLine Line(string text)=>new(text,()=>throw new Exception("dialogue advanced"));
        string? Get(string text)=>table.Resolve(text,box,Param);
        table.Add("Nova.Walk","Walk with @.$1#$b#Here we are.$2","和@散步。$1#$b#我们到了。$2");
        table.Add("Nova.Mine","Enter the cave.$1#$e#Here we are.$2","进入洞窟。$1#$e#就是这里。$2");
        table.Add("Nova.Mill","Here we are.$1#$b#The mill is open.","我们来啦。$1#$b#磨坊开门了。");
        table.Add("Nova.Rain","Hi, @!$2","你好，@！$2");
        table.Add("Nova.Sun","Hi, @!$1","嗨，@！$1");
        table.Add("Nova.Snow","Hi, @!$10","早，@！$10");
        table.Add("Nova.Dup","Hi, @!$1","嗨，@！$1");
        table.Add("Nova.Fall","Good day.$1","日安。$1");
        table.Add("Nova.Winter","Good day.$1","早上好。$1");
        table.Add("Nova.One","A gift.[44]$0#$e#For you.$1","一份礼物。[44]$0#$e#送给你。$1");
        table.Add("Nova.Two","A note.[44]$0#$e#For you.$1","一张纸条。[44]$0#$e#给你的。$1");
        table.Add("Nova.Ask","$q -1 null#What would you ask now?#$r -1 0 dog#Dogs?","$q -1 null#你现在想问什么？#$r -1 0 dog#狗？");
        table.Add("Robin.Ask","$q -1 null#What would you ask now?#$r -1 0 cat#Cats?","$q -1 null#你这次想问什么？#$r -1 0 cat#猫？");
        table.Add("Nova.Dawn","Mr. @!^Ms. @!#$b#Come in.$1","@先生！^@女士！#$b#请进。$1");
        table.Add("Nova.Night","Hey!#$b#Come in.$1","嘿！#$b#进来吧。$1");
        table.Add("Event.08","Nice day!$1","天气不错！$1","Nova");
        table.Add("Marlon.CharacterDialogue.07","Good luck!$0","祝你好运！$0");
        table.Add("Nova.P","Get 25% off today!$1","今天优惠25%！$1");
        table.Add("Nova.FixedRoommateDialogue.04","I've filled {0}'s water bowl!$1","我给{0}的水碗加满水了！$1");
        table.Add("Nova.Call","@!$1","@！（在叫你）$1");
        table.Add("Nova.Q","Get 25%tag now.$1","今天优惠25%tag！$1");
        table.Add("Nova.Action","Here you go.$1#$action AddMail Current Nova.Note","给你。$1#$action AddMail Current Nova.Note");
        table.Add("Nova.Bad","What now?$1#$action AddMail Current A","现在呢？$1#$action AddMail Current B");
        table.Add("Nova.BadBreak","Which road?#e#This road.","哪条路？#$e#这条路。");
        table.Add("DesertFestival_Nova_marriage","Shall we?$2","出发吗？$2");
        table.Add("String.03","@ {{FarmName}} Farm^> Market","@ {{FarmName}}农场^> 集市");
        table.Add("String.04","@ Mine^> Library","> 矿井^@ 图书馆");
        table.Add("String.05","Code example:^^if (a || b)^n > 2","代码示例：^^满足任一条件^数量大于二");
        table.Add("String.06","Invalid example:^^left | right","无效示例：^^左右");
        table.Add("String.07","Unsafe example:^^a || b#$action test","无效示例：^^操作");
        table.Add("String.08","{{FarmName}} Farm^^a || b","{{FarmName}}农场^^任一条件");
        table.Compact();
        Check(table.Find("Nice day!","Event",null,Param)==null&&table.Find("Nice day!","Nova",null,Param)=="天气不错！","speaker overrides event");
        Check(table.Find("Good luck!","MarlonFay",null,Param)=="祝你好运！"&&
              table.Find("Good luck!","Marlon",null,Param)==null,"internal NPC names");
        d.dialogues=new(){Line("Walk with Red Fox.{"),Line("Here we are.")};d.currentDialogueIndex=1;
        Check(Get("Here we are.")=="我们到了。"&&Get("Walk with Red Fox.")==null,"previous page with slots");
        d.dialogues[0]=Line("Enter the cave.");
        Check(Get("Here we are.")=="就是这里。","previous page changes");
        d.dialogues[0]=Line("Enter another cave.");
        Check(Get("Here we are.")==null,"unrelated context");
        d.currentDialogueIndex=0;
        d.dialogues=new(){Line("Here we are.{"),Line("The mill is open.")};
        Check(Get("Here we are.")=="我们来啦。"&&Get("The mill is open.")==null&&d.currentDialogueIndex==0,"selected page only");
        d.dialogues=new(){Line("Hi, June!")};
        Check(Get("Hi, June!")==null,"no explicit emotion");
        d.CurrentEmotion="$2";
        Check(Get("Hi, June!")=="你好，June！","dynamic emotion");
        d.CurrentEmotion="$1";
        Check(Get("Hi, June!")=="嗨，June！","same translation twice");
        d.CurrentEmotion="$10";
        Check(Get("Hi, June!")=="早，June！","two digit emotion");
        d.CurrentEmotion="$1";
        d.dialogues=new(){Line("Good day.")};
        Check(Get("Good day.")==null,"indistinguishable conversation");
        d.dialogues=new(){Line("A note."),Line("For you.")};d.currentDialogueIndex=1;
        Check(Get("For you.")=="给你的。","prior gift consumed");
        d.dialogues=new(){Line("Ms. June!"),Line("Come in.")};
        Check(Get("Come in.")=="请进。","one rendered variant");
        d.currentDialogueIndex=0;
        box.isQuestion=true;box.responses=new[]{new Response("dog","Dogs?")};
        d.dialogues=new(){Line("What would you ask now?")};
        Check(Get("What would you ask now?")=="你现在想问什么？","question scoped to visible answer");
        box.responses=new[]{new Response("other","Nothing")};
        Check(Get("What would you ask now?")==null,"unknown question context");
        box.isQuestion=false;box.responses=null;
        d.dialogues=new(){Line("Get 25% off today!")};
        Check(Get("Get 25% off today!")=="今天优惠25%！"&&table.Find("Get 25%tag now.","Nova",null,Param)==null,"literal percent");
        Check(table.Find("I've filled Spot's water bowl!","Nova",null,Param)=="我给Spot的水碗加满水了！","roommate pet name");
        Check(table.Find("Red Fox!","Nova",null,Param)=="Red Fox！（在叫你）"&&
              table.Find("Help!","Nova",null,Param)==null&&table.Find("June!","Other",null,Param)==null&&
              table.Find("June!",null,null,Param)==null,"calls need both speaker and actual player");
        Check(table.Find("Here you go.","Nova",null,Param)=="给你。"&&table.Find("What now?","Nova",null,Param)==null,"skip matching action only");
        Check(table.Find("This road.","Nova",null,Param)=="这条路。"&&table.Find("Shall we?","Nova",null,Param)=="出发吗？","page break and festival");
        box.characterDialogue=null;
        Check(Get("@ Green Hill Farm^> Market")=="@ Green Hill农场\n> 集市"&&Get("June Green Hill Farm^> Market")==null&&
              Get("@ Mine^> Library")==null&&Get("> Market")==null,"literal directions and farm");
        Check(Get("Code example:\n\nif (a || b)\nn > 2")=="代码示例：\n\n满足任一条件\n数量大于二"&&
              Get("if (a || b)")==null&&Get("Code example:^^if (a || b)^n > 3")==null,"whole static code plaque only");
        Check(Get("Invalid example:^^left | right")==null&&Get("Unsafe example:^^a || b#$action test")==null&&
              Get("Green Hill Farm^^a || b")==null,"no branches, commands or dynamic code plaques");
    }

    private static void Letters()
    {
        var index=new ModTextIndex();
        const string source="Dear @,^^Your new parcel has arrived.%item object 20 1 %%[#]A surprise";
        const string meaning="@，你好！^^你的包裹到了。%item object 20 1 %%[#]惊喜";
        index.Add(SveDialogue.Id,new Dictionary<string,string>{{"Mail.Gift",source}},
            new Dictionary<string,string>{{"Mail.Gift",meaning}});
        index.Complete();
        var letter=Empty<LetterViewerMenu>();
        letter.mailMessage=new(){"Dear June,^^Your new ","parcel has arrived."};
        var table=index.Sve!;
        string first=letter.mailMessage[0],last=letter.mailMessage[1];
        Check(table.Letter(first,letter,Param)=="全文\nJune，你好！ 你的包裹到了。","letter gift");
        Check(table.Letter(last,letter,Param)==null&&letter.page==0&&letter.mailMessage.Count==2,"current letter page");
        letter.mailMessage=new(){first+last};
        Check(table.Letter(first+last,letter,Param)=="June，你好！ 你的包裹到了。","full letter");
        Check(table.Find("Dear June, Your new parcel has arrived.",null,null,Param)==null,"not dialogue");
        var invalid=new SveDialogue();
        invalid.AddLetter(source,meaning.Replace("20 1","20 2"));
        invalid.AddLetter(source.Replace("%%",""),meaning.Replace("%%",""));
        Check(invalid.Letter(first+last,letter,Param)==null,"different or incomplete gifts");
        invalid.AddLetter("Dear @, your secret friend is %secretsanta.","@，你的秘密朋友是%secretsanta。");
        letter.mailMessage=new(){"Dear June, your secret friend is ???."};
        Check(invalid.Letter(letter.mailMessage[0],letter,Param)=="June，你的秘密朋友是???。","secret stays unknown");
        const string name="Mail.GuntherGaldoranReward";
        var en=new Dictionary<string,string>{{name+"2","1 %%[#]Reward"},{name+"1","Dear @,^^Your new parcel has arrived.%item object "}};
        var zh=new Dictionary<string,string>{{name+"1","@，你好！^^你的包裹到了。%item object "}};
        string? Split(){
            var split=new ModTextIndex();
            split.Add(SveDialogue.Id,en,zh);
            letter.mailMessage=new(){first+last};
            return split.Sve!.Letter(first+last,letter,Param);
        }
        Check(Split()==null,"missing second half");
        zh[name+"2"]="2 %%[#]礼物";
        Check(Split()==null,"different gift count");
        zh[name+"2"]="1 %%[textcolor brown][#]礼物";
        Check(Split()==null,"different stationery");
        zh[name+"2"]="1 %%[#]礼物";
        Check(Split()=="June，你好！ 你的包裹到了。","join by key regardless of file order");
        zh[name+"1"]=zh[name+"1"].Replace("object","bigobject");
        Check(Split()==null,"different gift type");
    }

    private static void Purchase(ModTextIndex index,string en,string zh,Artwork font)
    {
        var box=Empty<DialogueBox>();
        var d=box.characterDialogue=Empty<Dialogue>();
        var id=typeof(Dialogue).GetField(nameof(Dialogue.TranslationKey))!;
        id.SetValue(d,@"Data\ExtraDialogue:PurchasedItem_Teen");
        foreach(string item in new[]{"Parsnip","Blue Moon Wine"}){
            string line=Render(en.Replace("{2}",item),false);
            string expected=Render(zh.Replace("{2}",Param(SveDialogue.PurchaseKey,2,item)),true);
            d.dialogues=new(){new DialogueLine(line,()=>throw new Exception("unexpected shop action"))};
            Check(index.Sve!.Resolve(line,box,Param,index)==expected&&font.CanDisplay(expected),"visible purchase and farm");
            d.dialogues=null!;
            Check(index.Sve.Resolve(line.Replace("Green Hill","Elsewhere"),box,Param,index)==null&&
                  index.Sve.Resolve(line.Replace(item,"Unlisted"),box,Param,index)==null,"untrusted purchase values");
            id.SetValue(d,"Data/ExtraDialogue:Other");
            Check(index.Sve.Resolve(line,box,Param,index)==null&&index.Find(line)==null,"wrong purchase source");
            id.SetValue(d,"Data/ExtraDialogue:PurchasedItem_Teen");
        }
    }

    private static void ItemTooltips()
    {
        var index=new ModTextIndex();
        index.Add(SveDialogue.Id,new Dictionary<string,string>{{"object.orb.name","Orb"},{"object.orb.description","A bright orb."}},
            new Dictionary<string,string>{{"object.orb.name","宝珠"},{"object.orb.description","明亮的宝珠。"}});
        index.Complete();
        var tip=new MenuSection(Tip:1);
        var fields=new MenuField[]{new("Orb",tip),new("Mineral",tip),new("A bright\norb.",tip)};
        Check(index.Find("Orb")==null&&index.ItemDescription(fields)==2&&index.Find("Orb",SveDialogue.Id)=="宝珠","paired tooltip");
        Check(index.ItemDescription(fields.AsSpan(0,2))<0,"only title");
        fields[2]=new("A bright orb.",new(Tip:2));
        Check(index.ItemDescription(fields)<0,"different tooltips");
        fields[2]=new("Another orb.",tip);
        Check(index.ItemDescription(fields)<0,"different description");
        index.DisableShared();
        fields[2]=new("A bright orb.",tip);
        Check(index.ItemDescription(fields)<0,"incomplete mod scan");
    }

    // Never allow a neighbouring zh.json to improve the English-only result.
    private static ModTextIndex EnglishOnly(string root)
    {
        var temp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"DewWords-"+Guid.NewGuid().ToString("N")));
        try{
            var dir=temp.CreateSubdirectory("SVE");
            File.WriteAllText(Path.Combine(dir.FullName,"manifest.json"),JsonSerializer.Serialize(new{UniqueID=SveDialogue.Id}));
            File.Copy(Path.Combine(root,"StardewValleyExpanded","i18n","default.json"),
                Path.Combine(dir.CreateSubdirectory("i18n").FullName,"default.json"));
            return ModTranslations.Load(temp,new HashSet<string>{SveDialogue.Id},default,Notes);
        }
        finally{temp.Delete(true);}
    }

    // Dialogue placeholders only. A map's @ is a direction, never a player name.
    private static string Render(string s,bool chinese)=>MenuTranslation.Key(Regex.Replace(s.Trim(),@"\$(?:[hslauk]|\d+)|\[(?:[0-9 ]+|FlashShifter\.StardewValleyExpandedCP_\w+)\]|^%(?![a-z])|%noturn|%fork","")
        .Replace("\u200b","")
        .Replace("@","June").Replace("{{FarmName}}","Green Hill").Replace("%farm","Green Hill").Replace("{0}","Spot")
        .Replace("%pet","Spot").Replace("%kid1","Bo").Replace("%kid2","May")
        .Replace("%time",chinese?"下午3:10":"3:10 pm").Replace("%year","3"));

    private static void Replay(string root)
    {
        var en=new Dictionary<string,string>();
        foreach(string line in File.ReadLines(Path.Combine(root,"sve.jsonl"))){
            using var row=JsonDocument.Parse(line);
            en.Add(row.RootElement.GetProperty("key").GetString()!,row.RootElement.GetProperty("en").GetString()!);
        }
        var notes=File.ReadAllLines(Notes);
        var zh=new Dictionary<string,string>();
        var speakers=new Dictionary<string,string>();
        SveDialogue.Supplement(notes,en,zh,speakers);
        int meanings=0,bindings=0;
        var seen=new HashSet<string>();
        foreach(var row in notes){
            var columns=row.Split('\t');
            Check(columns.Length is 3 or 4&&seen.Add(columns[0]),"invalid or duplicate note");
            if(columns[2].Length>0)meanings++;
            if(columns.Length==4)bindings++;
        }
        Check(zh.Count==meanings&&meanings>0&&speakers.Count==bindings,"stale notes or speakers");
        string Actor(string key)=>speakers.GetValueOrDefault(key)??SveDialogue.Speaker(key);
        var time=Stopwatch.StartNew();
        var index=EnglishOnly(root);
        time.Stop();
        Check(index.Sve!=null,"failed to load SVE directory");
        var table=index.Sve!;
        var font=new Artwork("src/assets/type.bin",out _);
        Check(font.CanDisplay("机翻参考（机翻）"),"machine label glyphs");
        string installed=Path.Combine(root,"StardewValleyExpanded","i18n","zh.json");
        Scripts(en,zh,font,speakers,index,true);
        if(File.Exists(installed))Installed(installed,en,font,speakers);
        int fields=0,hits=0,lines=0,matched=0,choices=0,variables=0,independent=0,unscoped=0;
        var hints=new List<string>();
        int maps=0,plain=0,shared=0,automatic=0,letters=0,joined=0,purchases=0;
        char[] controls={'$','@','#','|','^','[','{','%'};
        string[] Parts(string s)=>s.Replace("#$b$","#$b#").Replace("#$b##$b#","#$b#").Split('#','|','^');
        foreach(var (key,meaning) in zh){
            if(meaning.Contains(SveDialogue.MachineNote))automatic++;
            string original=en[key];
            if(key.StartsWith("Mail.")){
                if(key is "Mail.SophiaThankYouLetter2" or "Mail.GuntherGaldoranReward2" or
                          "Mail.QiGoldenPIggyBankReward2" or "Mail.PurchasedItem2")continue;
                if(key=="Mail.PurchasedItem1"){
                    Purchase(index,original+"{2}"+en["Mail.PurchasedItem2"],meaning+"{2}"+zh["Mail.PurchasedItem2"],font);
                    purchases++;
                    continue;
                }
                string? gift=key switch {
                    "Mail.SophiaThankYouLetter1"=>"Aged_Blue_Moon_Wine",
                    "Mail.GuntherGaldoranReward1"=>"Galdoran_Gem",
                    "Mail.QiGoldenPIggyBankReward1"=>"Golden_Piggy_Bank",
                    _=>null
                };
                string target=meaning;
                if(gift!=null){
                    string next=key[..^1]+"2";
                    original+=SveDialogue.Id+"_"+gift+" "+en[next];
                    target+=SveDialogue.Id+"_"+gift+" "+zh[next];
                    joined++;
                }
                string Body(string t)=>MenuTranslation.Key(Regex.Replace(t.Split("[#]")[0],@"%item .*?%%|\[(?:letterbg|textcolor) [^]]+\]","")
                    .Replace("@","June").Replace("%secretsanta","Robin").Replace('^',' '));
                var letter=Empty<LetterViewerMenu>();
                letter.mailMessage=new(){Body(original)};
                var result=table.Letter(letter.mailMessage[0],letter,Param);
                Check(result==Body(target)&&font.CanDisplay(result),"English letter "+key);
                if(gift!=null){
                    string text=letter.mailMessage[0];
                    int cut=text.IndexOf(' ',text.Length/2)+1;
                    letter.mailMessage=new(){text[..cut],text[cut..]};
                    letter.page=1;
                    Check(table.Letter(text[cut..],letter,Param)=="全文\n"+result&&
                          table.Find(text,null,null,Param)==null,"split letter on second page "+key);
                }
                letters++;
                continue;
            }
            if(SveDialogue.IsSign(key,original)){
                string? sign=table.Resolve(original.Replace("{{FarmName}}","Green Hill"),Empty<DialogueBox>(),Param,index);
                Check(sign==meaning.Replace("{{FarmName}}","Green Hill").Replace('^','\n').Trim()&&font.CanDisplay(sign),"note sign "+key);
                maps++;
                continue;
            }
            if(original.IndexOfAny(controls)<0&&
               index.Find(original,SveDialogue.Id)==MenuTranslation.Key(meaning)){
                Check(font.CanDisplay(MenuTranslation.Key(meaning)),"static glyph "+key);
                if(index.Find(original)==MenuTranslation.Key(meaning))shared++;
                plain++;
                continue;
            }
            string[] a=Parts(original),b=Parts(meaning);
            if(key=="Linus.Event2.05"){
                var box=Empty<DialogueBox>();
                var d=box.characterDialogue=Empty<Dialogue>();
                var npc=d.speaker=Empty<NPC>();
                typeof(Character).GetField("name")!.SetValue(npc,new Netcode.NetString("Linus"));
                a=en[key][4..^1].Split('_');b=meaning[4..^1].Split('_');
                d.dialogues=new(){new DialogueLine(a[0],()=>throw new Exception("action"))};
                box.isQuestion=true;box.responses=new Response[a.Length/2];
                for(int i=1;i<a.Length;i+=2)box.responses[i/2]=new Response("quickResponse"+i,a[i]);
                for(int i=0;i<a.Length;i++){
                    Check(font.CanDisplay(Render(b[i],true)),"quick glyph");
                    if(i!=0&&i%2==0)continue;
                    Check(table.Resolve(a[i],box,Param)==b[i],"quick response "+i);
                    if(i!=0)choices++;
                    lines++;matched++;
                }
                fields++;hits++;continue;
            }
            Check(a.Length==b.Length,key);
            int n=0,ok=0;
            for(int i=0;i<a.Length;i++){
                if(a[i].StartsWith('$')||a[i].Length==0)continue;
                if(a[i].EndsWith('$')&&b[i].EndsWith('$')){a[i]=a[i][..^1];b[i]=b[i][..^1];}
                string? response=i>0&&a[i-1].StartsWith("$r ")?a[i-1].Split(' ',StringSplitOptions.RemoveEmptyEntries)[3]:null;
                if(key=="Wizard.8hearts.15")response="wizard_event3";
                if(key=="Wizard.8hearts.16")response="wizard_event4";
                if(i>0&&i+1<a.Length&&a[i-1].StartsWith("$q ")&&a[i+1].StartsWith("$r "))
                    response="?"+a[i+1].Split(' ',StringSplitOptions.RemoveEmptyEntries)[3];
                string shown=Render(a[i],false),expected=Render(b[i],true);
                if(!ModTextIndex.HasHan(expected))continue;
                Check(font.CanDisplay(expected),"missing glyph "+key);
                n++;
                if(table.Find(shown,null,response,Param)==expected)independent++;
                if(response==null&&table.Find(shown,null,null,Param)==expected)unscoped++;
                string? found=table.Find(shown,Actor(key),response,Param);
                if(found==null){if(hints.Count<8)hints.Add(key);continue;}
                Check(found==expected,"wrong segment "+key);
                if(response!=null&&!response.StartsWith('?'))choices++;
                if(a[i].Contains('@')||a[i].Contains('%')||a[i].Contains('{'))variables++;
                ok++;
            }
            if(n==0)continue;
            fields++;if(n==ok)hits++;lines+=n;matched+=ok;
        }
        Console.WriteLine($"English only: {plain} exact fields given SVE ID ({shared} also shared), {maps} signs, {letters} letters ({joined} joined), {purchases} shop patterns. {automatic} keys include machine reference.");
        Check(plain+maps+letters+joined+2*purchases+fields==meanings,"unverified notes");
        if(en.Count==11317){
            Check(meanings>=11167&&letters>=65&&joined==3&&purchases==1&&maps>=116&&matched>=13599,"English-only 1.15.11 coverage");
            Check(table.Find("Red Fox!","MarlonFay",null,Param)=="Red Fox！（在叫你）"&&
                  table.Find("June!?","Victor",null,Param)=="June！？（在叫你）"&&
                  table.Find("June!","Death",null,Param)==null,"event actors, not translation key prefixes");
            Check(zh["Abigail.12hearts.02"].Contains("豚鼠")&&zh["winterstar.Sophia.2"].Contains("甜点")
                &&zh["victor12hearts.02"].Contains("规范"),"pet, feast and bridge context");
            string pronouns=zh["Morgan.4hearts.Them.06"];
            Check(pronouns.Contains("they")&&pronouns.Contains("them"),"pronoun choice");
        }
        string first=Array.Find(notes,row=>row.Split('\t')[2].Length>0)!.Split('\t')[0];
        zh.Clear();zh[first]="本地译文";
        SveDialogue.Supplement(notes,en,zh);Check(zh[first]=="本地译文","local priority");
        zh.Clear();en[first]+="!";SveDialogue.Supplement(notes,en,zh);Check(!zh.ContainsKey(first),"revision mismatch");
        Console.WriteLine($"SVE notes: {meanings} of {en.Count} keys, {bindings} speaker bindings. Simulated speakers {hits}/{fields}, segments {matched}/{lines}, without actor or response ID {unscoped}, needs only response ID {independent-unscoped}, actor/quick {lines-independent}, answers {choices}, dynamic {variables}. Load {time.Elapsed.TotalMilliseconds:F2} ms. Unmatched keys: {string.Join(", ",hints)}");
        Check(hits==fields&&fields>0&&choices>0&&variables>0,"incomplete notes replay");
        // Stress a fully populated pack without distributing it or counting
        // synthetic pairs as translations. Keep scripts and original slots.
        zh.Clear();
        foreach(var (key,english) in en)zh[key]=Regex.Replace(english,@"(^|[#|])(?!\$|[#|]|$)","$1例");
        zh["probe"]="@，%farm今天怎么样？";en["probe"]="Hello @, how is %farm today?$0";
        time.Restart();
        var stress=new ModTextIndex();
        stress.Add(SveDialogue.Id,en,zh);
        stress.Complete();
        time.Stop();
        double load=time.Elapsed.TotalMilliseconds;
        const string probe="Hello June, how is Green Hill today?";
        var ready=stress.Sve!;
        Check(ready.Find(probe,null,null,Param)=="June，Green Hill今天怎么样？","full index capacity");
        long start=GC.GetAllocatedBytesForCurrentThread();
        time.Restart();
        for(int i=0;i<2000;i++){
            ready.Find(probe,null,null,Param);
            ready.Find("Not a line in either language.",null,null,Param);
        }
        time.Stop();
        long bytes=GC.GetAllocatedBytesForCurrentThread()-start;
        Console.WriteLine($"Synthetic SVE pairs: index {load:F2} ms. Alternating hits/misses: {time.Elapsed.TotalMilliseconds/4000:F5} ms, {bytes/4000} B/request.");
    }

    // Optional local translation-pack audit. Exclude the bundled study notes,
    // use literal sample names, and count actor-dependent matches separately.
    private static void Installed(string path,Dictionary<string,string> en,Artwork font,Dictionary<string,string> speakers)
    {
        using var data=JsonDocument.Parse(File.ReadAllText(path),
            new JsonDocumentOptions{AllowTrailingCommas=true,CommentHandling=JsonCommentHandling.Skip});
        var zh=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(var pair in data.RootElement.EnumerateObject())zh[pair.Name]=pair.Value.GetString()!;
        var table=new ModTextIndex();
        var time=Stopwatch.StartNew();
        table.Add(SveDialogue.Id,en,zh,speakers:speakers);
        table.Complete();
        time.Stop();
        Console.WriteLine($"Installed SVE index {time.Elapsed.TotalMilliseconds:F2} ms.");
        Scripts(en,zh,font,speakers,table,false);
    }

    // Keep the same raw-script sample even if a key has no study note.
    private static void Scripts(Dictionary<string,string> en,Dictionary<string,string> zh,Artwork font,
                                Dictionary<string,string> speakers,ModTextIndex table,bool englishOnly)
    {
        string Actor(string key)=>speakers.GetValueOrDefault(key)??SveDialogue.Speaker(key);
        var sve=table.Sve!;
        bool requireComplete=englishOnly&&en.Count==11317;
        int paired=0,han=0,entries=0,full=0,partial=0,lines=0,hits=0,actor=0,answers=0,options=0,missing=0;
        int contextual=0,questions=0,wrong=0,signs=0,translatedSigns=0,breaks=0;
        string[] Parts(string text,bool variants){
            text=text.Replace("#$b$","#$b#").Replace("#$b##$b#","#$b#");
            return (variants?text.Replace('^','#'):text).Split('#','|');
        }
        // The game removes #$b# and #$e# while forming its list of lines.
        // Never turn alternatives into neighbours. Replay each selected variant
        // separately and leave future tokens as written in the English pack.
        string? ReplayBox(string key,string[] parts,int part,string shown){
            var box=Empty<DialogueBox>();
            if(part>0&&part+1<parts.Length&&parts[part-1].StartsWith("$q ")&&parts[part+1].StartsWith("$r ")){
                var options=new List<Response>();
                for(int j=part+1;j+1<parts.Length&&parts[j].StartsWith("$r ");j+=2)
                    options.Add(new Response(parts[j].Split(' ',StringSplitOptions.RemoveEmptyEntries)[3],Render(parts[j+1],false)));
                box.isQuestion=true;box.responses=options.ToArray();
                return sve.Resolve(shown,box,Param,table);
            }
            if(en[key].Contains('|'))return null;
            if(en[key].Contains('^')){
                var pages=Parts(en[key],false);
                int selected=Array.FindIndex(pages,p=>p.Contains('^'));
                if(selected<0||pages.Length+1!=parts.Length)return null;
                pages[selected]=parts[part==selected+1?selected+1:selected];
                if(part>selected)part--;
                parts=pages;
            }
            if(part%2!=0||parts.Length%2==0)return null;
            var d=box.characterDialogue=Empty<Dialogue>();
            var npc=d.speaker=Empty<NPC>();
            typeof(Character).GetField("name")!.SetValue(npc,new Netcode.NetString(Actor(key)));
            d.dialogues=new();
            for(int j=0;j<parts.Length;j+=2){
                if(parts[j].Trim().StartsWith('$')||j>0&&parts[j-1] is not ("$b" or "$e"))return null;
                string text=j>part?parts[j]:Render(parts[j],false);
                if(j>=part&&j+1<parts.Length&&parts[j+1]=="$b")text+="{";
                d.dialogues.Add(new DialogueLine(text,()=>throw new Exception("side effect")));
            }
            d.currentDialogueIndex=part/2;
            var emote=Regex.Match(parts[part],@"\$(?:\d+|[hslau])");
            if(emote.Success)d.CurrentEmotion=emote.Value;
            return sve.Resolve(shown,box,Param,table);
        }
        foreach(var (key,text) in en){
            if(zh.TryGetValue(key,out string? meaning))paired++;
            else meaning="";
            if(ModTextIndex.HasHan(meaning))han++;
            bool scripted=!key.StartsWith("Mail.")&&(text.Contains('$')||text.Contains('@')||sve.IsChoice(key));
            if(SveDialogue.IsSign(key,text)){
                // Preserve both original samples. Overlapping signs contribute
                // one whole-sign check per metric, never a synthetic "June".
                bool map=text.Contains('^')&&(key.StartsWith("String.")||key.StartsWith("DarkShrine.")||key.StartsWith("Townhouse.String."));
                if(map)signs++;
                if(scripted){entries++;lines++;}
                string? sign=sve.Resolve(text.Replace("{{FarmName}}","Green Hill"),Empty<DialogueBox>(),Param,table);
                if(sign!=null){
                    Check(sign==meaning.Replace("{{FarmName}}","Green Hill").Replace('^','\n').Replace("\u200b","").Trim(),"wrong sign "+key);
                    if(!font.CanDisplay(sign)){missing++;continue;}
                    if(map)translatedSigns++;
                    if(scripted){hits++;full++;}
                }
                continue;
            }
            if(!scripted)continue;
            entries++;
            bool variants=!key.StartsWith("String.")&&!key.StartsWith("DarkShrine.")&&text.IndexOf('^')>0&&text.IndexOf('^')==text.LastIndexOf('^');
            var a=Parts(text,variants);var b=Parts(meaning,variants);
            if(a.Length!=b.Length)b=new string[a.Length];
            int count=0,ok=0;
            for(int i=0;i<a.Length;i++){
                if(a[i].TrimStart().StartsWith('$'))continue;
                // Align treats a stray #e# paired with #$e# as a page break, never a spoken word.
                if(i>0&&i+1<a.Length&&a[i]=="e"&&b[i]=="$e"){breaks++;continue;}
                string shown=Render(a[i],false),expected=Render(b[i]??"",true);
                if(shown.EndsWith('$')&&expected.EndsWith('$'))expected=expected[..^1];
                if(!Regex.IsMatch(shown,"[A-Za-z]"))continue;
                string? id=i>0&&a[i-1].StartsWith("$r ")?a[i-1].Split(' ',StringSplitOptions.RemoveEmptyEntries)[3]:null;
                if(key=="Wizard.8hearts.15")id="wizard_event3";
                if(key=="Wizard.8hearts.16")id="wizard_event4";
                if(id!=null)options++;
                lines++;count++;
                string? common=table.Find(shown,null,out bool conflict);
                if(expected.Length==0||conflict){
                    Check(!requireComplete,$"missing or conflicting study note {key} [{i}]");
                    continue;
                }
                bool prompt=i>0&&i+1<a.Length&&a[i-1].StartsWith("$q ")&&a[i+1].StartsWith("$r ");
                string? match=prompt?ReplayBox(key,a,i,shown):sve.Find(shown,null,id,Param,common);
                if(prompt&&match==expected)questions++;
                if(match==null&&!prompt){
                    match=sve.Find(shown,Actor(key),id,Param,common);
                    if(match==null&&id==null){
                        match=ReplayBox(key,a,i,shown);
                        if(match==expected)contextual++;
                    }
                    if(match==expected)actor++;
                }
                if(match!=expected)Check(!requireComplete,$"wrong or unresolved study note {key} [{i}]");
                if(match==null)continue;
                if(!font.CanDisplay(match)){missing++;continue;}
                if(match!=expected){wrong++;continue;}
                if(id!=null)answers++;
                hits++;ok++;
            }
            if(count>0&&ok==count)full++;
            else if(ok>0)partial++;
        }
        string mode=englishOnly?"English-only":"Installed";
        Console.WriteLine($"{mode} SVE: {paired} paired, {han} Han. $ or @ or linked choice excluding Mail: {entries} entries, {full} full, {partial} partial; {hits}/{lines} exact segments ({actor} require simulated actor), {answers}/{options} answers, {missing} glyph failures.");
        Console.WriteLine($"Of these, {contextual} required simulated conversation, {questions} required question context, {wrong} differed from target. Separate multiline sign and map text: {translatedSigns}/{signs}.");
        Check(hits>0&&missing==0,"installed language or glyph regression");
        if(requireComplete)
            Check(breaks==2&&lines==13260&&hits==lines&&wrong==0&&answers==211&&
                  signs==112&&translatedSigns==signs,"1.15.11 English-only scripts");
        if(!englishOnly&&paired==11317&&han==11205)
            Check(hits>=13200&&wrong==0&&answers==211&&translatedSigns>=109,"1.15.11 dialogue regression");
    }
}
