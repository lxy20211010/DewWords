using System;
using System.Collections.Generic;
using System.IO;
using StardewModdingAPI;

namespace DewWords;

internal sealed record Favorite(bool IsWord,string English,string? Chinese,bool Male,int Day,
    string? Ipa=null,string? Speaker=null,string? Context=null)
{
    internal bool Valid=>Day>=0&&!string.IsNullOrWhiteSpace(English)&&English.Length<=ListeningDay.TextLimit&&
        Chinese?.Length is not >ListeningDay.TextLimit&&Context?.Length is not >ListeningDay.TextLimit&&
        Ipa?.Length is not >128&&Speaker?.Length is not >128;
}

// Construct on first use only. Keep the original spelling, voice and context for replay.
internal sealed class Favorites
{
    internal const int Limit=1000;
    private const int Version=1;
    private sealed record Snapshot(int FormatVersion,long Revision,Favorite[] Items);
    private readonly IDataHelper data;
    private readonly Action<string> warn;
    private readonly string key;
    private Snapshot current=new(Version,0,Array.Empty<Favorite>());
    private HashSet<Favorite> index=new(new Identity());
    private Favorite? removed;
    private int removedAt;
    internal IReadOnlyList<Favorite> Items=>current.Items;
    internal bool ReadOnly {get;private set;}
    internal bool CanUndo=>removed!=null&&Items.Count<Limit;
    internal Favorite? UndoItem=>CanUndo?removed:null;
    internal bool Contains(Favorite item)=>index.Contains(item);

    internal Favorites(IDataHelper data,ulong game,long player,Action<string> warn)
    {
        this.data=data;this.warn=warn;
        key=$"favorites-{game}-{player}";
        Read(key);
        Read(key+"-backup");
    }

    // Alternate full snapshots. One write per edit leaves the last good revision intact.
    // Never overwrite either file if a newer format or a broken copy is encountered.
    private void Read(string slot)
    {
        try{
            var snapshot=data.ReadGlobalData<Snapshot>(slot);
            if(snapshot==null)return;
            if(snapshot.FormatVersion!=Version||snapshot.Revision is <=0 or long.MaxValue||
               snapshot.Items is not {Length:<=Limit})
                throw new InvalidDataException("Unsupported favorites file.");
            var entries=new HashSet<Favorite>(snapshot.Items.Length,index.Comparer);
            foreach(var item in snapshot.Items)
                if(item is not {Valid:true}||!entries.Add(item))
                    throw new InvalidDataException("Invalid or duplicate favorite.");
            if(snapshot.Revision>current.Revision){current=snapshot;index=entries;}
        }catch(Exception ex){
            ReadOnly=true;
            warn("Favorites opened read-only. "+ex.Message);
        }
    }

    internal string Toggle(Favorite item)
    {
        if(ReadOnly)return "收藏只读";
        if(!item.Valid)return "不能收藏";
        if(index.TryGetValue(item,out var stored))
            return Change(stored,Array.IndexOf(current.Items,stored),false);
        return Items.Count==Limit?"收藏已满":Change(item,0,true);
    }

    internal string Undo()
    {
        if(!CanUndo)return "无法撤销";
        string status=Change(removed!,removedAt,true);
        return removed==null?"已撤销":status;
    }

    private string Change(Favorite item,int position,bool add)
    {
        var items=new Favorite[Items.Count+(add?1:-1)];
        Array.Copy(current.Items,items,position);
        if(add)items[position]=item;
        int target=position+(add?1:0);
        Array.Copy(current.Items,position+(add?0:1),items,target,items.Length-target);
        var next=new Snapshot(Version,current.Revision+1,items);
        try{data.WriteGlobalData(next.Revision%2==1?key:key+"-backup",next);}
        catch(Exception ex){
            warn("Could not save favorites. "+ex.Message);
            return "收藏未保存";
        }
        current=next;
        if(!add){
            index.Remove(item);
            removed=item;
            removedAt=position;
            return "已取消收藏";
        }
        index.Add(item);
        if(removed!=null){
            if(index.Contains(removed))removed=null;
            else removedAt++;
        }
        return "已收藏";
    }

    // Match the lookup tokenizer's punctuation variants without allocating on each check.
    // An identical spelling can carry a different meaning in another conversation.
    private sealed class Identity:IEqualityComparer<Favorite>
    {
        private static char Fold(char ch)=>ch switch{
            '’' or '‘'=>'\'','‐' or '‑'=>'-',_=>char.ToUpperInvariant(ch)
        };
        public bool Equals(Favorite? a,Favorite? b)
        {
            if(ReferenceEquals(a,b))return true;
            if(a==null||b==null||a.IsWord!=b.IsWord||a.Chinese!=b.Chinese||a.English.Length!=b.English.Length)return false;
            for(int i=0;i<a.English.Length;i++)if(Fold(a.English[i])!=Fold(b.English[i]))return false;
            return true;
        }
        public int GetHashCode(Favorite item)
        {
            var hash=new HashCode();
            hash.Add(item.IsWord);
            hash.Add(item.Chinese);
            foreach(char c in item.English)hash.Add(Fold(c));
            return hash.ToHashCode();
        }
    }
}
