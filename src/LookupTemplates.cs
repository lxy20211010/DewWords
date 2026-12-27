using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace DewWords;

// Only used for a known Lookup Anything menu. Parse the installed language pair
// once. Literal text is never used as a regular expression or executed as code.
internal sealed class LookupTemplates
{
    private const int MaxRules=192,MaxFields=5,MaxLength=512;
    private static readonly Regex Token=new(@"\{\{ *([A-Za-z]{1,32}) *\}\}");
    private static readonly char[] Unsafe={'{','}','#','$','@','¦','^','|','<','>','\\','[',']'};
    private sealed record Rule(string[] Source,string[] Target,int[] Order);
    private readonly List<Rule> rules=new();
    private bool overflow;

    internal void Add(string key,string en,string zh)
    {
        if(overflow||en is not {Length:>0 and <=MaxLength}||zh is not {Length:>0 and <=MaxLength}||
           !en.Contains("{{",StringComparison.Ordinal))return;
        // These two language entries normally show just the raw internal tag.
        // Explain the field while preserving the identifier verbatim.
        zh=(key,en,zh) switch {
            ("condition.raw-context-tag","context tag \"{{tag}}\"","‘{{tag}}’")=>"上下文标签“{{tag}}”",
            ("condition.raw-condition","query \"{{tag}}\"","{{tag}}")=>"条件查询“{{tag}}”",
            _=>zh
        };
        // Both languages must use the same fields once each. Normalize the
        // explicit line-break slot just as the reader normalizes wrapped text.
        if(en.Contains("{{lineBreak}}")!=zh.Contains("{{lineBreak}}"))return;
        var source=Token.Split(MenuTranslation.Key(en.Replace("{{lineBreak}}"," ")));
        var target=Token.Split(MenuTranslation.Key(zh.Replace("{{lineBreak}}"," ")));
        int count=source.Length/2;
        if(count is 0 or >MaxFields||target.Length!=source.Length)return;
        bool bracketed=key=="conditions-summary"&&en[0]=='['&&zh[0]=='['&&en[^1]==']'&&zh[^1]==']';
        int letters=0;
        bool han=false;
        var order=new int[count];
        for(int i=0;i<source.Length;i+=2){
            if(i>0&&i<source.Length-1&&source[i].Length==0)return;
            if(!Literal(source[i],bracketed,i==0,i==source.Length-1)||
               !Literal(target[i],bracketed,i==0,i==source.Length-1))return;
            foreach(char c in source[i]){
                if(c is >= 'A' and <= 'Z' or >= 'a' and <= 'z')letters++;
                if(c>127&&char.IsLetter(c))return;
            }
            foreach(char c in target[i])if(c is >= '\u3400' and <= '\u9fff')han=true;
            if(i==0)continue;
            int at=1;
            while(at<source.Length&&source[at]!=target[i-1])at+=2;
            if(at>=source.Length||Array.IndexOf(order,at)>=0)return;
            order[i/2-1]=at;
        }
        // A bare value or punctuation-only pair cannot identify a template.
        if(letters<2&&!(key=="generic.price-for-quality"&&count==2&&source[1]=="price"&&source[3]=="quality"))return;
        if(!han){
            if(key is not ("generic.ratio" or "generic.percent-ratio"))return;
            for(int i=1;i<source.Length;i+=2){
                if(source[i]=="value")source[i]="number";
                else if(source[i] is not ("max" or "percent"))return;
            }
        }
        if(rules.Count>=MaxRules){overflow=true;rules.Clear();return;}
        rules.Add(new(source,target,order));
    }

    private static bool Literal(ReadOnlySpan<char> part,bool bracketed,bool first,bool last)
    {
        if(bracketed&&first)part=part[1..];
        if(bracketed&&last)part=part[..^1];
        if(part.IndexOfAny(Unsafe)>=0)return false;
        foreach(char c in part)if(char.IsControl(c))return false;
        int percent=part.IndexOf('%');
        return percent<0||!first&&percent==0&&part.LastIndexOf('%')==0&&(part.Length==1||!char.IsLetter(part[1]));
    }

    // No wildcard matching, backtracking or recursive lookups. Only store
    // offsets until all fields pass and the entire label has matched.
    internal string? Find(string shown)
    {
        if(shown is not {Length:>0 and <=MaxLength}||rules.Count==0)return null;
        Span<Range> captures=stackalloc Range[MaxFields];
        string? result=null;
        foreach(var rule in rules){
            var source=rule.Source;
            if(!shown.StartsWith(source[0],StringComparison.Ordinal)||
               !shown.EndsWith(source[^1],StringComparison.Ordinal)||!Match(shown,source,captures))continue;
            var text=new StringBuilder(rule.Target[0]);
            for(int i=0;i<rule.Order.Length;i++)
                text.Append(shown.AsSpan()[captures[rule.Order[i]/2]]).Append(rule.Target[2*i+2]);
            string value=text.ToString();
            if(result!=null&&result!=value)return null;
            result=value;
        }
        return result;
    }

    private static bool Match(ReadOnlySpan<char> text,string[] source,Span<Range> captures)
    {
        int start=source[0].Length;
        for(int i=1;i<source.Length;i+=2){
            string next=source[i+1];
            bool last=i+2==source.Length;
            var rest=text[start..];
            int length=last?rest.Length-next.Length:rest.IndexOf(next,StringComparison.Ordinal);
            if(length is <=0 or >160||!Valid(source[i],rest[..length],next))return false;
            // A repeated delimiter inside free text can imply different assignments.
            if(!last&&!char.IsDigit(rest[0])&&rest[(length+next.Length)..].Contains(next,StringComparison.Ordinal))return false;
            captures[i/2]=start..(start+length);
            start+=length+next.Length;
        }
        return start==text.Length;
    }

    private static bool Valid(string name,ReadOnlySpan<char> s,string next)
    {
        if(s.Length!=s.Trim().Length||s.IndexOfAny(Unsafe)>=0)return false;
        foreach(char c in s)if(char.IsControl(c)||c=='%')return false;
        switch(name){
            case "amount":case "speed":case "shownSpeed":case "actualSpeed":
                return Number(s,true,true);
            case "multiplier":case "percent":case "chance":
                return Number(s,true);
            case "price":
                return Number(s[^1]=='g'&&!next.StartsWith('g')?s[..^1]:s,false);
            case "x":case "y":return Number(s,false,true);
            case "number":case "count":case "filled":case "level":case "days":case "min":case "max":
            case "step":case "hayCount":case "maxHayInLocation":case "maxHayInBuilding":
            case "daysToFirstHarvest":case "daysToNextHarvests":case "baseCount":case "milliseconds":
            case "requiredCount":case "expNeeded":case "index":
                return Number(s,false);
            case "date":
                return s.Length<=40&&char.IsDigit(s[^1]);
            case "time":case "times":
                return s.Length<=80&&char.IsDigit(s[0]);
            case "relativeDate":
                return s.SequenceEqual("today")||s.SequenceEqual("tomorrow")||s.SequenceEqual("yesterday")||
                       s.Length is >3 and <=40&&s.StartsWith("in ",StringComparison.Ordinal)&&char.IsDigit(s[3]);
            case "quality":
                return s.Equals("normal",StringComparison.OrdinalIgnoreCase)||s.Equals("silver",StringComparison.OrdinalIgnoreCase)||
                       s.Equals("gold",StringComparison.OrdinalIgnoreCase)||s.Equals("iridium",StringComparison.OrdinalIgnoreCase);
            case "name":case "itemName":case "fruitName":case "locationName":case "baseName":
                // Short suffixes such as an item status should not swallow
                // arbitrary sentences. Accept title-case names conservatively.
                if(!char.IsUpper(s[0]))return false;
                for(int i=1;i<s.Length;i++)
                    if(s[i-1]==' '&&char.IsLower(s[i])&&!s[i..].StartsWith("of ")&&
                       !s[i..].StartsWith("the ")&&!s[i..].StartsWith("and "))return false;
                goto case "label";
            case "label":case "item":case "stage":case "stageName":case "nextLabel":case "layer":
                return s.Length<=64&&char.IsLetter(s[0])&&char.IsLetterOrDigit(s[^1])&&s.IndexOfAny('(',')',':')<0;
            case "tag":case "value":case "id":case "conditions":case "tags":case "itemList":case "season":case "seasons":
            case "bundles":case "recipes":case "quests":case "itemId":case "qualifiedItemId":case "locations":
            case "search":case "tilesheetId":case "tilesheetPath":
                return !s.Contains('"');
            default:return false;
        }
    }

    private static bool Number(ReadOnlySpan<char> value,bool fraction,bool signed=false)
    {
        if(value.Length is 0 or >16)return false;
        if(signed&&value[0] is '-' or '+')value=value[1..];
        int digits=0,total=0;
        bool grouped=false,decimalPoint=false;
        foreach(char c in value){
            if(c is >= '0' and <= '9'){digits++;total++;continue;}
            if(digits==0||grouped&&digits!=3)return false;
            if(c==','&&!decimalPoint&&digits<=3)grouped=true;
            else if(c=='.'&&fraction&&!decimalPoint){decimalPoint=true;grouped=false;}
            else return false;
            digits=0;
        }
        return digits>0&&total<=10&&(!grouped||digits==3);
    }
}
