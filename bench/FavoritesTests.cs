using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using DewWords;

sealed partial class Check
{
    private static class FavoritesTests
    {
        internal static void Run()
        {
            string dir=Path.Combine(Path.GetTempPath(),"DewWords-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(dir,"global"));
            try{
                var data=new TestData(dir);
                var warnings=new List<string>();
                Favorites Open(ulong game=21,long player=17)=>new(data,game,player,warnings.Add);
                var saved=Open();
                var word=new Favorite(true,"Jack-o’-lantern","南瓜灯",false,110,null,"Emily","I carved a jack-o’-lantern.");
                var other=word with{English="jack‑o'-lantern",Day=111,Context=null,Speaker=null,Ipa=null};
                var line=new Favorite(false,"How are you?","你好吗？",true,111);
                var sense=word with{Chinese="鬼火"};
                CheckThat(data.Writes==0&&!saved.ReadOnly&&saved.Items.Count==0&&!saved.CanUndo,"empty favorites");
                saved.Toggle(word);
                CheckThat(saved.Contains(other)&&!saved.Contains(sense)&&!saved.Contains(other with{IsWord=false}),"favorites identity");
                saved.Toggle(sense);
                saved.Toggle(line);
                saved=Open();
                CheckThat(saved.Items.SequenceEqual(new[]{line,sense,word})&&warnings.Count==0,"favorites SMAPI round trip");
                CheckThat(Open(22).Items.Count==0&&Open(21,18).Items.Count==0,"favorites player and save isolation");
                var one=new Favorite(true,"it's","它是",true,111,"ɪts");
                var second=Open(21,18);
                second.Toggle(one);
                CheckThat(Open(21,18).Items.Single()==one,"favorites IPA round trip");
                second.Toggle(one);
                CheckThat(Open(21,18).Items.Count==0,"empty revision supersedes old list");
                second.Toggle(one);
                CheckThat(!second.CanUndo,"re-adding consumes the pending undo");
                saved.Toggle(other);
                saved.Toggle(line with{Chinese="你还好吗？"});
                CheckThat(saved.CanUndo&&saved.Items.Count==3&&!saved.Contains(word),"one entry per sense");
                data.FailBackup=true;
                saved.Undo();
                saved.Toggle(line);
                CheckThat(saved.CanUndo&&saved.Items.SequenceEqual(Open().Items)&&warnings.Count==2,"favorites write rollback");
                data.FailBackup=false;
                CheckThat(saved.Undo()=="已撤销"&&saved.Items.Count==4&&!saved.CanUndo&&saved.Items[^1]==word,
                          "restore original metadata and position");
                int before=data.Writes;
                foreach(var invalid in new[]{"", " ",new string('a',ListeningDay.TextLimit+1)})
                    saved.Toggle(word with{English=invalid});
                CheckThat(data.Writes==before,"reject invalid favorites");

                string file=Path.Combine(dir,"global","favorites-21-17-backup.json");
                foreach(string bad in new[]{"{","{}",@"{""FormatVersion"":2,""Revision"":7,""Items"":[]}",
                    @"{""FormatVersion"":1,""Revision"":8,""Items"":[null]}"}){
                    File.WriteAllText(file,bad);
                    saved=Open();
                    saved.Toggle(word);
                    CheckThat(saved.ReadOnly&&saved.Items.Count==3&&File.ReadAllText(file)==bad&&data.Writes==before,
                              "recover previous revision without overwriting broken or newer favorites");
                }

                var full=Enumerable.Range(1,Favorites.Limit).Select(i=>word with{English="word "+i}).ToArray();
                data.WriteGlobalData("favorites-22-17",new{FormatVersion=1,Revision=1,Items=full});
                var timer=Stopwatch.StartNew();
                saved=Open(22);
                double ms=timer.Elapsed.TotalMilliseconds;
                before=data.Writes;
                saved.Toggle(line);
                CheckThat(data.Writes==before&&saved.Items.Count==Favorites.Limit,"capacity preserves all favorites");
                timer.Restart();
                saved.Toggle(full[full.Length/2]);
                timer.Stop();
                CheckThat(saved.CanUndo&&saved.Items.Count==Favorites.Limit-1,"remove at capacity");
                saved.Undo();
                CheckThat(Open(22).Items.SequenceEqual(full),"undo at capacity");
                long start=GC.GetAllocatedBytesForCurrentThread();
                for(int i=0;i<20000;i++)CheckThat(saved.Contains(full[i%full.Length]),"indexed lookup");
                CheckThat(GC.GetAllocatedBytesForCurrentThread()==start,"favorite lookup allocations");
                Console.WriteLine($"Favorites OK: {full.Length} entries, load {ms:F2} ms, remove + persist {timer.Elapsed.TotalMilliseconds:F2} ms, 20k indexed checks 0 B.");
            }finally{Directory.Delete(dir,true);}
        }
    }
}
