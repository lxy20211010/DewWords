using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DewWords;

// One immutable index per dictionary. A line override needs both an asset key
// and the exact segment selected by the game, including the branch's text.
internal sealed class ContextIndex
{
    internal sealed record Rule(string Target,string Tag,string Meaning,string? Other,string? Note,
        string[] Before,string[] After)
    {
        public readonly int Words=CountWords(Target);
        private static int CountWords(string text)
        {
            int words=1;
            foreach(char c in text)if(c==' ')words++;
            return words;
        }
        public bool Fits(ReadOnlySpan<char> before,ReadOnlySpan<char> after) =>
            Allows(Before,before) && Allows(After,after);

        private static bool Allows(string[] alternatives,ReadOnlySpan<char> word)
        {
            if(alternatives.Length==0)return true;
            foreach(string value in alternatives)
                if(word.SequenceEqual(value))return true;
            return false;
        }
    }

    private readonly Dictionary<int,List<Rule>> general=new();
    private readonly Dictionary<(string,ulong),List<Rule>> overrides=new();

    internal ContextIndex(string path,Func<string,bool>? isLoaded=null)
    {
        using var reader=new BinaryReader(File.OpenRead(path),new UTF8Encoding(false,true));
        if(reader.ReadUInt32()!=0x31435744)throw new InvalidDataException("Invalid DWC1 header");
        int count=reader.ReadInt32();
        if(count is <1 or >50000)throw new InvalidDataException("Invalid context record count");
        // Most rules have a distinct dialogue key. Avoid growing and copying
        // the largest table repeatedly while the first dialogue opens.
        overrides.EnsureCapacity(count);
        string? Optional()=>reader.ReadString() is {Length:>0} value?value:null;
        string[] Choices()=>reader.ReadString().Split('|',StringSplitOptions.RemoveEmptyEntries);
        for(int i=0;i<count;i++){
            string key=reader.ReadString();
            ulong signature=key.Length==0?0:reader.ReadUInt64();
            var rule=new Rule(reader.ReadString(),reader.ReadString(),reader.ReadString(),
                Optional(),Optional(),Choices(),Choices());
            if(rule.Target.Length==0||rule.Words>MaxWords||rule.Meaning.Length==0)
                throw new InvalidDataException("Invalid expression");
            if(key.Length==0){
                // Resolve mod-specific name hints once, never while hovering a word.
                if(rule.Before.Length==1&&rule.Before[0].StartsWith('@')){
                    if(isLoaded?.Invoke(rule.Before[0][1..])!=true)continue;
                    rule=rule with{Before=Array.Empty<string>()};
                }
                var target=rule.Target.AsSpan();
                int space=target.IndexOf(' ');
                Add(general,string.GetHashCode(space<0?target:target[..space]),rule);
            }else Add(overrides,(key,signature),rule);
        }
        if(reader.BaseStream.Position!=reader.BaseStream.Length)throw new InvalidDataException("Trailing context data");
    }

    internal const int MaxWords=4;
    private static void Add<T>(Dictionary<T,List<Rule>> map,T key,Rule rule) where T:notnull
    {
        if(!map.TryGetValue(key,out var list))map.Add(key,list=new List<Rule>(1));
        list.Add(rule);
    }

    // Bucket by the first word without allocating a substring per token. Page.Match
    // always checks the entire target, including when two words share a hash.
    internal List<Rule>? StartingWith(int firstWordHash)=>general.GetValueOrDefault(firstWordHash);

    // FNV-1a on UTF-16 code units matches the offline builder. Do not fold case
    // or punctuation here: altered wording should fall back to the general rules.
    private static ulong Signature(ReadOnlySpan<char> line)
    {
        ulong value=14695981039346656037UL;
        foreach(char c in line.Trim().TrimEnd('{').TrimEnd())
            value=unchecked((value^c)*1099511628211UL);
        return value;
    }

    internal List<Rule>? ForLine(string? key,string? line,string page,string? playerName=null)
    {
        if(key==null||string.IsNullOrWhiteSpace(line)||!line.Contains(page.Trim(),StringComparison.Ordinal))return null;
        key=key.Replace('/','\\');
        if(overrides.TryGetValue((key,Signature(line)),out var rules))return rules;
        if(!string.IsNullOrEmpty(playerName)&&line.Contains(playerName,StringComparison.Ordinal))
            return overrides.GetValueOrDefault((key,Signature(line.Replace(playerName,"@"))));
        return null;
    }
}
