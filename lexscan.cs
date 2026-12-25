using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

// Run offline once with the installed game path. Writes only word frequencies.
// The content files and intermediate word lists stay out of the mod package.
static class LexScan
{
    static void Main(string[] args)
    {
        string game=args[0];
        var lzx=Assembly.LoadFrom(Path.Combine(game,"MonoGame.Framework.dll"))
            .GetType("MonoGame.Framework.Utilities.LzxDecoderStream",true)!;
        Dictionary<string,int> counts=new();
        void Add(string s)
        {
            // $y separates visible questions, options and responses with underscores.
            if(s.Contains("$y "))s=s.Replace('_',' ');
            s=Regex.Replace(s,@"%item\b.*?%%|\{[^}]*\}|\[[^\]]*\]|\$\w+|%(?:noturn|farm|name|kid\d*|firstnameletter|secretsanta)\b|\b\w*_\w*\b"," ");
            s=s.ToLowerInvariant().Replace('’','\'').Replace('‘','\'').Replace('\u2010','-').Replace('\u2011','-');
            // Don't count the cut-off syllables in "B...But" or "ste-...stego-...".
            s=Regex.Replace(s,@"\b([a-z]|[a-z]+(?=-))-?\.{3}\s*(?=\1[a-z])"," ");
            foreach(Match m in Regex.Matches(s,@"[a-z]+(?:(?:'-|['-])[a-z]+)*"))
                counts[m.Value]=counts.GetValueOrDefault(m.Value)+1;
        }
        void Save(string name)
        {
            string dir=args.Length>1?args[1]:".";
            File.WriteAllLines(Path.Combine(dir,name+".tsv"),counts.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>$"{p.Key}\t{p.Value}"));
            counts.Clear();
        }
        void Scan(string path)
        {
            string name=Path.GetFileNameWithoutExtension(path);
            string folder=Path.GetFileName(Path.GetDirectoryName(path))!;
            bool festival=folder=="Festivals";
            using var f=File.OpenRead(path);
            using var head=new BinaryReader(f);
            head.ReadBytes(5);int flags=head.ReadByte();int len=head.ReadInt32();
            using var r=new BinaryReader((flags&128)==0?f:(Stream)Activator.CreateInstance(lzx,f,head.ReadInt32(),len-14)!);
            int types=r.Read7BitEncodedInt();
            for(int j=0;j<types;j++){r.ReadString();r.ReadInt32();}
            r.Read7BitEncodedInt();r.Read7BitEncodedInt();
            int n=r.ReadInt32();
            for(int j=0;j<n;j++){
                r.Read7BitEncodedInt();
                string key=r.ReadString();
                if(r.Read7BitEncodedInt()==0)continue;
                string val=r.ReadString();
                // The coded note and the untranslated dwarf speech aren't English.
                if(name=="Notes"&&key=="20"||name=="StringsFromCSFiles"&&key=="GameLocation.cs.8214")continue;
                if(festival&&(key=="conditions"||key.StartsWith("shop",StringComparison.Ordinal)))continue;
                // Extract quoted speech only. Script commands, actor names and item IDs aren't dialogue.
                if(folder=="Events"||festival&&val.Contains('/')||val.Contains("/speak ")){
                    foreach(Match m in Regex.Matches(val,@"(?:^|/)(?:speak|splitSpeak|message|textAboveHead|question|quickQuestion)\b[^/""]*""([^""]*)"""))
                        Add(m.Groups[1].Value);
                }else if(name is "hats" or "Boots"){
                    foreach(string field in val.Split('/').Take(2))Add(field);
                }else if(name=="CookingChannel"){
                    Add(val.Split('/')[1]);
                }else Add(val);
            }
            if(args.Length>1&&!festival)Save(name);
        }
        string content=Path.Combine(game,"Content");
        IEnumerable<string> English(string dir)=>Directory.EnumerateFiles(Path.Combine(content,dir),"*.xnb")
            .Where(p=>!Path.GetFileNameWithoutExtension(p).Contains('.'));
        foreach(string path in English("Strings"))
            if(Path.GetFileNameWithoutExtension(path) is not ("credits" or "animationDescriptions"))Scan(path);
        foreach(string name in new[]{"mail","ExtraDialogue","EngagementDialogue","hats","Boots"})Scan(Path.Combine(content,"Data",name+".xnb"));
        foreach(string path in English("Data/TV").Concat(English("Data/Events")))Scan(path);
        if(args.Length==1)Save("extraforms");
        foreach(string path in English("Data/Festivals"))
            if(Path.GetFileNameWithoutExtension(path)!="FestivalDates")Scan(path);
        Save("festivalforms");
    }
}
