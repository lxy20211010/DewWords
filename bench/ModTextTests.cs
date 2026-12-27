using System;
using System.Collections.Generic;
using DewWords;

internal static class ModTextTests
{
    internal static void Run()
    {
        var index=new ModTextIndex();
        const string a="Sample.Chests",b="Sample.Automation";
        const string request="Please leave your extra fruit by the mill.";
        int checks=0;
        void Expect(string text,string? expected,string? mod=null)
        {
            checks++;
            if(index.Find(text,mod)!=expected)throw new Exception($"Mod translation mismatch at {checks}: {text[..Math.Min(36,text.Length)]}");
        }
        void Add(string mod,string en,string zh)=>index.Add(mod,
            new Dictionary<string,string>{{"label",en}},new Dictionary<string,string>{{"label",zh}});

        index.Add(a,new Dictionary<string,string>{{"first","Open"},{"second",request},{"missing","Lost"}},
            new Dictionary<string,string>{{"second","请把多余的水果放在磨坊旁。"},{"first","打开"},{"extra","额外"}});
        Expect("Open","打开","sample.chests");
        Expect("Open",null);
        Expect("Open",null,b);
        Expect("Lost",null,a);
        Expect("Please leave your\r\nextra   fruit by the mill. ","请把多余的水果放在磨坊旁。");
        Expect("Please leave your extra fruit by the mill!",null,a);
        Add(b,request,"请把多余的水果放在磨坊旁。");
        Expect(request,"请把多余的水果放在磨坊旁。");
        Add(b,request,"在磨坊旁边放些水果吧。");
        Expect(request,null);
        Expect(request,null,b);
        Expect(request,"请把多余的水果放在磨坊旁。",a);
        Add(b,"Open","营业");
        Expect("Open","营业",b);
        Add(a,"Mine level {{level}}","矿井第 {{level}} 层");
        Expect("Mine level 12","矿井第 12 层",a);
        Expect("Mine level 12",null);
        Expect("Mine level two",null,a);
        Expect("Mine level 12.5",null,a);
        Expect("Mine level 12345678901",null,a);
        Add(a,"There are {0} apples in this chest.","这个箱子里有 {0} 个苹果。");
        Expect("There are 25 apples in this chest.","这个箱子里有 25 个苹果。");
        Add(a,"Mine level 12","矿井十二层");
        Expect("Mine level 12",null,a);
        Add(a,"show {{count}} results","显示 {{total}} 条结果");
        Expect("show 9 results",null,a);
        Add(a,"Good morning, {{player}}!","早安，{{player}}！");
        Expect("Good morning, 123!",null,a);
        foreach(string bad in new[]{"English","早安，@！","你好$h","标题#下一行","任务[123]","你好，%name","你好 {{name}}","条件^分支","<b>加粗","一\u0001二"}){
            Add(a,"Test",bad);
            Expect("Test",null,a);
        }
        Add(a,"Too long",new string('长',4097));
        Expect("Too long",null,a);
        string unbounded=new('a',4097);
        Add(a,unbounded,"测试");
        Expect(unbounded,null,a);
        const string other="The new machine accepts fresh milk.";
        Add(a,other,"新机器可以放入鲜奶。");
        Expect(other,"新机器可以放入鲜奶。");
        var oversized=new Dictionary<string,string>();
        for(int i=0;i<50_001;i++)oversized.Add(i.ToString(),"Open");
        index.Add("Other",oversized,new Dictionary<string,string>{{"0","打开"}});
        Expect(other,null);
        Expect(other,"新机器可以放入鲜奶。",a);
        Expect("Open",null,"Other");
        for(int i=0;i<1000;i++)index.Find(request,a);
        long before=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<20000;i++)if(index.Find(request,a)==null)throw new Exception("Missing cached translation");
        if(GC.GetAllocatedBytesForCurrentThread()!=before)throw new Exception("Static mod text lookup allocated");
        Console.WriteLine($"Mod text: {checks} checks, IDs, conflicts, numeric tokens, controls, 20k static reads 0 B.");
    }
}
