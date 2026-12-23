using System;
using System.IO;
using DewWords;

internal static class PronunciationTests
{
    private sealed class Metrics:IMetrics
    {
        public int Height=>16;
        public float Step(string s,int i)=>8;
        public bool Wrap(string s,int i,int x,int width)=>false;
    }

    public static void Run()
    {
        const string path="src/assets/lex.bin";
        var lex=new Lexicon(path);
        var font=new Metrics();
        if(lex.Sounds==null)throw new Exception("IPA dictionary not loaded");
        Page Read(string text)=>new(text,0,0,1024,font,lex);
        void Check(string line,int index,string word,string expected)
        {
            var page=Read(line);
            var hit=page.Lookup(index);
            if(hit.Head!=word||hit.Ipa!=expected||!ReferenceEquals(hit.Ipa,page.Lookup(index).Ipa)||
               page.VoiceText.Contains('/')||hit.Meaning.Contains('/'))
                throw new Exception($"IPA: {line}, expected {word} {expected}, got {hit.Head} {hit.Ipa}");
        }
        Check("QUAIL",0,"QUAIL","/kweɪl/");
        Check("quails",0,"quails","/kweɪlz/");
        Check("quail’s egg",0,"quail’s egg","/kweɪlz ɛɡ/");
        Check("The eggs",1,"eggs","/ɛɡz/");
        Check("Please drop\noff two eggs.",1,"drop off","/drɑːp ɔːf/");
        Check("Watering Can",0,"Watering Can","/ˈwɔːtərɪŋ kæn/");
        Check("Current Funds",0,"Current Funds","/ˈkɝənt fʌndz/");
        Check("Iridium Rod",0,"Iridium","/ɪˈrɪdiəm/");
        Check("Iridium Rod",1,"Rod","/rɑːd/");
        Check("Use in the water to catch fish.",0,"Use","/juːz/");
        Check("I can read.",2,"read","/riːd/");
        Check("I’ve read it.",1,"read","/rɛd/");
        Check("I read.",1,"read","");
        Check("can^read",1,"read","");
        Check("can, read",1,"read","");
        Check("Largemouth Bass",1,"Bass","/bæs/");
        Check("bass guitar",0,"bass","/beɪs/");
        Check("bass",0,"bass","");
        Check("a record",1,"record","/ˈrɛkɚd/");
        Check("to record",1,"record","/rɪˈkɔːrd/");
        Check("The wind",1,"wind","/wɪnd/");
        Check("wind up",0,"wind","/waɪnd/");
        Check("I used to swim.",1,"used to","/juːst tə/");
        Check("Used to water crops.",0,"Used to","");
        Check("Shane",0,"Shane","");
        Check("No use in waiting.",1,"use","");
        Check("Qi",0,"Qi","");
        Check("zzzzzoovark",0,"zzzzzoovark","");

        var sample=Read("A quail, eggs, and I read.");
        for(int i=0;i<sample.Marks.Count;i++)sample.Lookup(i);
        long before=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<200000;i++)sample.Lookup(i%sample.Marks.Count);
        long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
        if(allocated!=0)throw new Exception("IPA cache allocated: "+allocated);

        string folder=Path.Combine(Path.GetTempPath(),"DewWords-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string ipa=Path.Combine(folder,"ipa.bin"),dictionary=Path.Combine(folder,"lex.bin"),context=Path.Combine(folder,"context.bin");
        try{
            File.Copy(path,dictionary);
            File.Copy("src/assets/context.bin",context);
            int warnings=0;
            foreach(var bad in new byte[]?[]{null,new byte[]{68,87,73,49},new byte[24]}){
                if(bad!=null)File.WriteAllBytes(ipa,bad);
                var degraded=new Lexicon(dictionary,_=>warnings++);
                var entry=new Page("quail",0,0,1024,font,degraded).Lookup(0);
                if(!entry.Meaning.Contains("鹌鹑")||!string.IsNullOrEmpty(entry.Ipa)||degraded.Context==null)
                    throw new Exception("IPA fallback changed dictionary behavior");
            }
            if(warnings!=3)throw new Exception("Expected a single warning per missing/broken IPA resource");
        }finally{
            File.Delete(ipa);
            File.Delete(dictionary);
            File.Delete(context);
            Directory.Delete(folder);
        }
        Console.WriteLine($"IPA: {lex.Sounds.Count} index records, words, inflections, phrases, contextual readings and fallback OK. 200k repeated lookups: {allocated} bytes");
    }
}
