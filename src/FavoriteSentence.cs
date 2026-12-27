using System;
using System.Collections.Generic;

namespace DewWords;

// Work on the original field only on a deliberate save. Wrapping can both
// replace a space and insert a break inside an unusually long word.
internal static class FavoriteSentence
{
    internal static int SourcePosition(ReadOnlySpan<char> display,int position,string source)
    {
        if((uint)position>=display.Length||char.IsWhiteSpace(display[position]))return -1;
        int j=0;
        for(int i=0;i<=position;i++){
            if(char.IsWhiteSpace(display[i]))continue;
            while(j<source.Length&&char.IsWhiteSpace(source[j]))j++;
            if(j==source.Length||display[i]!=source[j++])return -1;
        }
        return j-1;
    }

    internal static (string English,string? Chinese) Select(string english,int position,string? chinese)
    {
        if((uint)position>=english.Length)return ("",null);
        var parts=Split(english);
        int index=parts.FindIndex(p=>position>=p.Start&&position<p.End);
        if(index<0)return ("",null);
        string line=parts[index].Read(english);
        // A quest summary, whole letter or word-by-word hint is not a translation of this sentence.
        chinese=chinese?.TrimStart();
        if(string.IsNullOrWhiteSpace(chinese)||chinese.StartsWith("任务摘要",StringComparison.Ordinal)||
            chinese.StartsWith(MenuTranslation.GlossNote,StringComparison.Ordinal)||
            chinese.StartsWith("全文\n",StringComparison.Ordinal)||chinese.StartsWith("未匹配官方译文",StringComparison.Ordinal)||
            chinese.StartsWith("部分文字暂无译文",StringComparison.Ordinal))return (line,null);
        if(parts.Count==1)return (line,Translation(MenuTranslation.Key(chinese.Replace('^',' '))));
        var translated=Split(chinese);
        if(parts.Count!=translated.Count)return (line,null);
        for(int i=0;i<parts.Count;i++)
            if(parts[i].Question!=translated[i].Question)return (line,null);
        string? result=Translation(translated[index].Read(chinese));
        if(index>0&&result!=null&&chinese.StartsWith(SveDialogue.MachineNote,StringComparison.Ordinal))
            result=SveDialogue.MachineNote+result;
        return (line,result);
    }

    private static string? Translation(string text)
    {
        foreach(char c in text)
            if(c is >= '\u3400' and <= '\u9fff')return text;
        return null;
    }

    private readonly record struct Part(int Start,int End,bool Question)
    {
        internal string Read(string text)=>MenuTranslation.Key(text[Start..End]);
    }

    private static List<Part> Split(string text)
    {
        var parts=new List<Part>();
        int start=0;
        void Finish(int end,bool question=false)
        {
            if(!text.AsSpan(start,end-start).Trim().IsEmpty)parts.Add(new(start,end,question));
            start=end;
        }
        for(int i=0;i<text.Length;){
            char c=text[i++];
            if(c=='^'||c=='\n'&&i<text.Length&&text[i] is '\n' or '\r'){
                Finish(i-1);
                start=i;
                continue;
            }
            if(c is not ('.' or '!' or '?' or '。' or '！' or '？'))continue;
            // A pause in "Um... Have you ever seen a fairy?" belongs to the question.
            if(c=='.'&&i<text.Length&&text[i]=='.'){
                while(i<text.Length&&text[i]=='.')i++;
                continue;
            }
            if(c=='.'&&InternalPeriod(text,i-1))continue;
            bool question=c is '?' or '？';
            while(i<text.Length&&text[i] is '!' or '?' or '！' or '？')question|=text[i++] is '?' or '？';
            int stop=i;
            while(i<text.Length&&text[i] is '"' or '\'' or '”' or '’' or ')' or '）' or '」')i++;
            var next=text.AsSpan(i).TrimStart();
            if(i>stop&&!next.IsEmpty&&char.IsLower(next[0]))continue; // "Really?" she asked.
            Finish(i,question);
        }
        Finish(text.Length);
        return parts;
    }

    private static bool InternalPeriod(string text,int at)
    {
        if(at==0||at+1==text.Length)return false;
        if(char.IsDigit(text[at-1])&&char.IsDigit(text[at+1]))return true;
        if(at+2<text.Length&&char.IsLetter(text[at+1])&&text[at+2]=='.')return true;
        int start=at;
        while(start>0&&char.IsLetter(text[start-1]))start--;
        if(text[start..at] is "Mr" or "Mrs" or "Ms" or "Dr" or "Prof" or "St")return true;
        if(start!=at-1)return false;
        var next=text.AsSpan(at+1).TrimStart();
        if(next.IsEmpty)return false;
        if(start>=2&&text[start-1]=='.')return !char.IsUpper(next[0])||text[(start-2)..at] is "e.g" or "i.e";
        return char.IsUpper(text[start])&&char.IsUpper(next[0])&&(start==0||text[start-1]=='^');
    }
}
