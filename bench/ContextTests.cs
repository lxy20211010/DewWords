using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using DewWords;

internal static class ContextTests
{
    private sealed class Metrics:IMetrics
    {
        public int Height=>16;
        public bool Wrap(string text,int i,int x,int width)=>false;
        public float Step(string text,int i)=>8;
    }
    private static readonly Metrics Font=new();
    private const string DictionaryPath="src/assets/lex.bin";

    private static void Require(bool ok,string label)
    {
        if(!ok)throw new Exception("Context: "+label);
    }
    private static Page Read(Lexicon lex,string text,string? key=null,string? line=null)=>
        new(text,0,0,1200,Font,lex,lex.Context?.ForLine(key,line,text,"Sky"));

    private static Entry Get(Page p,string word)
    {
        int offset=p.Text.IndexOf(word,StringComparison.OrdinalIgnoreCase);
        int n=p.Marks.FindIndex(m=>m.Start==offset);
        Require(n>=0&&p.Visible(n,int.MaxValue),"word or phrase missed: "+word);
        return p.Lookup(n);
    }

    public static void Run(string? file)
    {
        var lex=new Lexicon(DictionaryPath);
        Require(lex.Context!=null,"context.bin could not be read");
        foreach(var (text,word,sense) in new[]{
            ("What kind of tree is it?","what kind of","种类"),
            ("It's kind of chilly.","kind of","有点"),
            ("That was kind of you.","kind of you","体贴"),
            ("I used to fish.","used to","过去"),
            ("I’m used to waking up early.","used to","习惯"),
            ("A tool is used to cut grass.","used to","被用来"),
            ("We'll get used to it.","get used to","习惯"),
            ("Getting used to it!","getting used to","习惯"),
            ("I feel like fishing.","feel like","想要"),
            ("I feel like I'm home.","feel like","觉得"),
            ("I wonder if you play.","i wonder if","不知道"),
            ("She could use it later.","could use","使用"),
            ("Would you mind?","would you mind","介意"),
            ("I saw a saw.","saw","看见"),
            ("He has a watering can.","watering can","洒水壶"),
            ("A natural talent.","natural","自然"),
            ("Can you water the crops?","water","浇水")
        }){
            var result=Get(Read(lex,text),word);
            Require(result.Head.Equals(word,StringComparison.OrdinalIgnoreCase)&&result.Meaning.Contains(sense),text);
        }
        Require(Get(Read(lex,"Tools^-- Journal"),"Journal").Meaning=="任务日志","new label starts a context");
        Require(Get(Read(lex,"Watering Can^Used to water crops."),"Used to").Meaning=="用于，用来","separate tool description");
        Require(Get(Read(lex,"I\nused to water crops."),"used to").Meaning.Contains("过去"),"soft wrap preserves context");
        var account=Read(lex,"Sky Farm\nCurrent Funds: 10,771g\nTotal Earnings: 32,084g\nDay 21 of Fall, Year 1");
        Require(Get(account,"Current") is {Head:"Current Funds",Tag:"n.",Meaning:"当前资金"},"inventory current funds");
        Require(Get(account,"Total") is {Head:"Total Earnings",Tag:"n.",Meaning:"总收入"},"inventory total earnings");
        Require(Get(Read(lex,"A strong current."),"current") is {Head:"current",Tag:"n."},"unrelated current stays a noun");
        var ordinary=Get(Read(lex,"A potato."),"potato");
        Require(ordinary.Note==null&&ordinary.Other==null,"ordinary word should be compact");
        var board=Read(lex,"What kind\nof flower?");
        Require(board.Hit(4,5,11)<0&&board.Hit(4,5,12)==0&&board.Hit(2,20,100)==0,"wrap and reveal");
        Require(board.StepWord(0,1,100)==3&&board.StepWord(3,-1,100)==0,"one pad step per phrase");
        Require(Get(board,"what").Head=="What kind of","read only selected phrase");
        Require(Get(Read(lex,"What? Kind of!"),"what").Last==0,"punctuation boundary");
        Require(Get(Read(lex,"What^kind of!"),"what").Last==0,"control boundary");
        Require(Get(Read(lex,"What kind of a day?"),"what").Note!=null,"tooltip cue");
        var basic=TestDegradation();
        Require(Get(Read(basic,"A potato."),"potato").Meaning==ordinary.Meaning,"basic fallback");
        Require(Get(Read(basic,"A quail egg."),"quail egg").Meaning=="鹌鹑蛋","base phrases intact");
        Console.WriteLine("Context rules: contrastive phrases, grouping, typewriter, voice text and fallback OK");
        if(file!=null)Replay(lex,basic,file);
    }

    private static Lexicon TestDegradation()
    {
        string dir=Path.Combine(Path.GetTempPath(),"DewWords-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path=Path.Combine(dir,"lex.bin"),notes=Path.Combine(dir,"context.bin");
        try{
            File.Copy(DictionaryPath,path);
            File.Copy("src/assets/ipa.bin",Path.Combine(dir,"ipa.bin"));
            int warnings=0;
            var fallback=new Lexicon(path,_=>warnings++);
            File.WriteAllText(notes,"DWC1");
            var corrupt=new Lexicon(path,_=>warnings++);
            Require(warnings==2&&fallback.Context==null&&corrupt.Context==null,"missing/truncated context");
            return fallback;
        }finally{
            File.Delete(notes);
            File.Delete(Path.Combine(dir,"ipa.bin"));
            File.Delete(path);
            Directory.Delete(dir);
        }
    }

    private static void Replay(Lexicon lex,Lexicon basic,string path)
    {
        var cases=new List<(string Key,string Text)>();
        using var json=JsonDocument.Parse(File.ReadAllBytes(path));
        int hits=0,names=0,changed=0;
        bool company=false,literal=false;
        foreach(var row in json.RootElement.EnumerateArray()){
            string key=row[0].GetString()!,raw=row[1].GetString()!;
            string line=raw.Replace("@","Sky");
            var rules=lex.Context!.ForLine(key,line,line,"Sky");
            if(row[2].GetArrayLength()!=0){
                Require(rules!=null,key+" signature");
                if(raw!=line)names++;
                var page=Read(lex,line,key,line);
                var altered=line+"!";
                Require(lex.Context.ForLine(key,altered,altered,"Sky")==null,key+" changed line");
                Require(lex.Context.ForLine(key+"__modded",line,line,"Sky")==null,key+" changed key");
                Require(lex.Context.ForLine(key,line,"Unrelated sentence.", "Sky")==null,key+" mismatched page");
                changed++;
                foreach(var target in row[2].EnumerateArray()){
                    string term=target.GetString()!;
                    var rule=rules!.Single(r=>r.Target==term);
                    bool found=false;
                    for(int i=0;i<page.Marks.Count;i++){
                        if(!page.Visible(i,int.MaxValue))continue;
                        var value=page.Lookup(i);
                        if(value.Head.Replace('’','\'').Replace('‘','\'').ToLowerInvariant()!=term)continue;
                        Require(value.Meaning==rule.Meaning&&value.Note==rule.Note&&value.Other==rule.Other,key+" sense "+term);
                        found=true;
                    }
                    Require(found,key+" exact expression hidden: "+term);
                    if(key.EndsWith("Elliott:summer_Sun4")&&term=="company")
                        company=rule.Meaning.Contains("陪伴")&&rule.Other!.Contains("公司")&&rule.Note!=null;
                    if(key.EndsWith("Alex:AcceptGift_(O)289")&&term=="could use")
                        literal=rule.Meaning.Contains("用")&&!rule.Meaning.Contains("需");
                    hits++;
                }
            }
            cases.Add((key,line));
        }
        Require(company&&literal&&hits>500&&names>0,"NPC senses or name substitution");
        Console.WriteLine($"Context replay {cases.Count} segments, {hits} annotations, {changed} changed segments rejected, {names} named lines");
        long before=GC.GetAllocatedBytesForCurrentThread();
        var index=new ContextIndex("src/assets/context.bin");
        Console.WriteLine($"Context cold managed allocation (includes temporary data) {GC.GetAllocatedBytesForCurrentThread()-before:N0} B");
        GC.KeepAlive(index);
        Benchmark(cases,basic,"base only");
        Benchmark(cases,lex,"with context");
    }

    private static void Benchmark(List<(string Key,string Text)> rows,Lexicon lex,string name)
    {
        var ticks=new long[rows.Count];
        long begin=0;
        for(int pass=0;pass<2;pass++){
            begin=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<rows.Count;i++){
                var (key,text)=rows[i];
                long start=Stopwatch.GetTimestamp();
                var page=Read(lex,text,key,text);
                ticks[i]=Stopwatch.GetTimestamp()-start;
                GC.KeepAlive(page);
            }
        }
        long bytes=(GC.GetAllocatedBytesForCurrentThread()-begin)/rows.Count;
        Array.Sort(ticks);
        double P(int percent)=>ticks[percent*rows.Count/100]*1000.0/Stopwatch.Frequency;
        Console.WriteLine($"{name}: p50 {P(50):F5} ms, p95 {P(95):F5} ms, p99 {P(99):F5} ms, {bytes} B/page");
    }
}
