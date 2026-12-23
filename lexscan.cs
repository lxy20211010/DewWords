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
        var counts=new Dictionary<string,int>();
        void Add(string s)
        {
            s=Regex.Replace(s,@"\{[^}]*\}|\[[^\]]*\]|\$\w+|%\w+|\b\w*_\w*\b"," ");
            foreach(Match m in Regex.Matches(s.ToLowerInvariant().Replace('’','\'').Replace('‘','\''),@"[a-z]+(?:['-][a-z]+)*"))
                counts[m.Value]=counts.GetValueOrDefault(m.Value)+1;
        }
        foreach(string name in new[]{"Objects","BigCraftables","Tools","Weapons","FarmAnimals","NPCNames","Quests","SpecialOrderStrings","StringsFromCSFiles","SimpleNonVillagerDialogues","SpeechBubbles","1_6_Strings"})
        {
            string path=Path.Combine(game,"Content","Strings",name+".xnb");
            if(!File.Exists(path))continue;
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
                if(name=="StringsFromCSFiles"&&!key.Contains("Quest",StringComparison.OrdinalIgnoreCase))continue;
                Add(val);
            }
            if(args.Length>1){
                File.WriteAllLines(Path.Combine(args[1],name+".tsv"),counts.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>$"{p.Key}\t{p.Value}"));
                counts.Clear();
            }
        }
        if(args.Length==1)File.WriteAllLines("extraforms.tsv",counts.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>$"{p.Key}\t{p.Value}"));
    }
}
