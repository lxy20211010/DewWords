using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using DewWords;
using StardewModdingAPI;

sealed partial class Check
{
    private static class FavoriteViewTests
    {
        internal static void Run(Artwork art)
        {
            string dir=Path.Combine(Path.GetTempPath(),"DewWords-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(dir,"global"));
            try{
                var data=new TestData(dir);
                Favorites Open()=>new(data,21,17,s=>throw new Exception(s));
                var saved=Open();
                var word=new Track("company","陪伴",false,3);
                var line=new Track("I could use some company.","我想有人陪。",true,2);
                var day=new RecordSide(111,new[]{word},new[]{line});
                var view=new RecordView(art,day,true,false,saved);
                view.Resize(1280,720);
                var pic=new Check();
                var letters=ReadGlyphs();
                string Draw(string? preview=null)
                {
                    pic.Cmd.Clear();
                    view.Draw(pic);
                    if(preview!=null)File.WriteAllText("art/"+preview+".json",JsonSerializer.Serialize(new{view.Bounds,pic.Cmd}));
                    return new string(pic.Cmd.Where(c=>c[1]>=32).Select(c=>letters[(c[0],c[1])]).ToArray());
                }
                void Click(char glyph)
                {
                    var c=pic.Cmd.First(c=>c[1]>=32&&letters[(c[0],c[1])]==glyph);
                    CheckThat(!view.Click(c[4]+2,c[5]+2),"non-audio target "+glyph);
                }
                void Press(Area a)=>CheckThat(a.W>0&&!view.Click(a.X+2,a.Y+2),"favorite buttons must not play a track");
                CheckThat(view.Selected==null&&Draw("notebook-empty").Contains("还没有收藏的单词")
                    &&view.FavoriteButton.W==0&&view.ReadButton.W==0,"open blank notebook before yesterday");
                Click('导');
                CheckThat(view.Selected==null&&data.Writes==0,"export reserved only");
                Click('去');
                CheckThat(view.Selected==word&&Draw().Contains("3次"),"empty page shortcut opens yesterday");
                Press(view.FavoriteButton);
                view.Move(SButton.Right);
                view.ChangeFavorite(false);
                CheckThat(saved.Items.Count==2&&saved.Items[0].English==line.English&&!saved.Items[0].IsWord&&
                          saved.Items[1].IsWord&&saved.Items[1].Day==day.Day,"save yesterday word and sentence");
                view.Move(SButton.LeftShoulder);
                CheckThat(view.Selected?.English==line.English,"open the newly saved sentence");
                view.Move(SButton.Left);
                CheckThat(view.Selected?.English==word.English,"saved words");
                view.ChangeFavorite(false);
                CheckThat(view.Selected==null&&saved.CanUndo&&saved.Items.Count==1,"remove last word");
                Press(view.UndoButton);
                CheckThat(view.Selected?.English==word.English&&!saved.CanUndo,"undo from empty tab");
                Draw();Click('句');
                CheckThat(view.Selected?.English==line.English&&view.Selected.Male,"click saved sentences");
                view.Move(SButton.Tab);
                CheckThat(view.Selected==line,"remember yesterday category");
                view.Move(SButton.DPadLeft);
                CheckThat(view.Selected==word,"yesterday words");
                var longLine=new Favorite(false,new string('a',1024),new string('天',1024),false,111);
                saved.Toggle(longLine);
                view.Move(SButton.PageUp);
                for(int n=0;n<5;n++)view.Move(SButton.Down);
                CheckThat(view.Selected?.English==longLine.English,"continuation replays the full sentence");
                view.ChangeFavorite(false);
                CheckThat(!saved.Contains(longLine)&&view.Selected?.English==line.English,"continuation removes the whole item");

                var terms=Enumerable.Range(1,Favorites.Limit).Select(n=>new Favorite(true,"term "+n,"词",false,110,"/tɜːm/")).ToArray();
                data.WriteGlobalData("favorites-21-17",new{FormatVersion=1,Revision=21,Items=terms});
                saved=Open();
                int writes=data.Writes;
                var full=new FavoriteButton(saved,new Favorite(true,"full","满",false,110));
                full.Toggle();
                foreach(int width in new[]{14,28,70,160}){
                    var notice=new Check();
                    full.Layout(art,"A",width);
                    full.Place(10,24);
                    full.Draw(notice,art);
                    CheckThat(notice.Cmd.Count>0&&notice.Cmd.All(c=>c[4]>=10&&c[4]+c[6]<=10+full.Bounds.W),
                        "full favorites message must stay inside star button");
                }
                view=new RecordView(art,null,true,true,saved);
                view.Resize(1280,720);
                view.Move(SButton.Left);
                CheckThat(view.Selected==null,"empty sentence tab");
                view.Move(SButton.Left);
                foreach(var term in terms){
                    CheckThat(view.Selected?.English==term.English,"multi-page favorite order");
                    view.Move(SButton.Down);
                }
                CheckThat(view.Selected?.English==terms[0].English,"wrap past last page");
                view.Move(SButton.Up);
                foreach(var (w,h) in new[]{(310,200),(320,228),(375,600),(592,426),(800,600),(1920,1080)}){
                    view.Resize(w,h);
                    CheckThat(view.Selected?.English==terms[^1].English,"keep last favorite after resize");
                    foreach(bool pad in new[]{true,false}){
                        view.Pad=pad;
                        string text=Draw();
                        foreach(var c in pic.Cmd)
                            CheckThat(c[4]>=0&&c[5]>=0&&c[4]+c[6]<=w&&c[5]+c[7]<=h,"favorite layout overflow");
                        var title=pic.Cmd.First(c=>c[1]>=32&&letters[(c[0],c[1])]=='机');
                        CheckThat(title[4]+title[6]<=view.Settings.X,"title overlaps settings");
                        CheckThat(!text.Contains('?')&&text.Contains("单词本昨日常查单词1000句子0")&&text.Contains("取消收藏")
                            &&text.Contains("/tɜːm/")&&text.Contains(w<=320?"1000/1000":w==592?"500/500":"334/334"),"favorite glyphs: "+text);
                    }
                }
                var sink=new Count();
                view.Draw(sink);
                long start=GC.GetAllocatedBytesForCurrentThread();
                for(int i=0;i<20000;i++)view.Draw(sink);
                CheckThat(GC.GetAllocatedBytesForCurrentThread()==start&&writes==data.Writes,"favorite draw allocated or wrote data");
                var samples=new Favorite[]{
                    new(true,"angler","钓鱼人，垂钓者",true,85,"/ˈæŋɡlər/","威利","Every angler has a favorite spot."),
                    new(true,"crystal fruit","水晶果",false,85),
                    new(true,"drop off","顺路送到",false,84,Speaker:"玛妮"),
                    new(true,"harvest","收获",false,83),
                    new(false,"I could use some company today.","今天真想有人陪我。",false,85,Speaker:"莉亚"),
                    new(false,"Could you drop off two eggs?","你能顺路把两个鸡蛋送来吗？",false,84,Speaker:"玛妮"),
                    new(false,"The first snow is always special.","初雪总是格外特别。",true,79),
                    new(false,"Good morning!",null,false,79)
                };
                data.WriteGlobalData("favorites-21-17",new{FormatVersion=1,Revision=22,Items=samples});
                saved=Open();
                var yesterday=new RecordSide(85,new[]{word,new Track("angler","钓鱼人，垂钓者",true,2),new Track("do","做",true,1)},new[]{line});
                view=new RecordView(art,yesterday,true,false,saved);
                writes=data.Writes;
                view.Resize(1280,720);
                string first=Draw("notebook");
                CheckThat(first.Contains("单词4句子4")&&first.Contains("Everyanglerhasafavoritespot.")&&first.Contains("冬2日")&&first.Contains("Shift+Space慢读")
                    &&first.Contains("F取消收藏")&&first.Contains("1/2"),"expanded word: "+first);
                Click('导');
                CheckThat(Draw()==first,"export ignores clicks even with data");
                int right=view.Bounds.X+view.Bounds.W-34,y=view.ReadButton.Y+8;
                CheckThat(!view.Click(right,y)&&view.Selected?.English==samples[3].English&&Draw().Contains("2/2"),"next notebook page");
                CheckThat(!view.Click(right-100,y)&&view.Selected?.English==samples[0].English,"previous notebook page");
                Click('句');
                CheckThat(Draw("notebook-sentence").Contains("今天真想有人陪我。"),"saved sentence");
                view.Move(SButton.Down);
                view.Move(SButton.DPadLeft);
                view.Move(SButton.Down);
                CheckThat(view.Selected?.English==samples[1].English&&!Draw().Contains("Everyangler"),"collapse previous word");
                view.Move(SButton.PageDown);
                view.Pad=true;
                string daily=Draw("yesterday");
                CheckThat(daily.Contains("单词3句子1")&&daily.Contains("RT收藏")&&!daily.Contains("导出"),"yesterday: "+daily);
                view.Move(SButton.Down);
                CheckThat(Draw().Contains("RT取消收藏")&&data.Writes==writes,"matching favorite on yesterday, no browsing writes");
                view.Move(SButton.RightShoulder);
                CheckThat(view.Selected?.English==samples[1].English,"restore selected word");
                view.Move(SButton.DPadRight);
                CheckThat(view.Selected?.English==samples[5].English&&Open().Items.SequenceEqual(samples),"restore sentence and original data");
                view.Move(SButton.DPadLeft);
                view.Move(SButton.Up);
                view.Pad=false;
                view.Resize(375,600);
                Draw("notebook-small");
                view.Resize(1280,720);
                for(int n=0;n<1000;n++){view.Move(SButton.Down);view.Move(SButton.Up);view.Draw(sink);}
                start=GC.GetAllocatedBytesForCurrentThread();
                for(int n=0;n<20000;n++){view.Move(SButton.Down);view.Move(SButton.Up);view.Draw(sink);}
                CheckThat(GC.GetAllocatedBytesForCurrentThread()==start&&writes==data.Writes,"selection allocated or wrote data");
                view.Move(SButton.Down);
                view.Move(SButton.PageDown);
                view.ChangeFavorite(false);
                view.Move(SButton.PageUp);
                CheckThat(view.Selected?.English==samples[1].English,"removing an earlier word from yesterday keeps the selected entry");
                view.ChangeFavorite(true);
                CheckThat(view.Selected?.English==samples[0].English,"undo restores original position");
                var button=view.FavoriteButton;
                Press(button);
                Press(button);
                CheckThat(saved.Items.Count==samples.Length-1&&view.Selected?.English==samples[1].English,"double click removes only one favorite");
                Press(view.UndoButton);
                CheckThat(Open().Items.SequenceEqual(samples),"undo preserves the original speaker, date, context and audio");
                // A failed edit may not advance the selection, drop a star or change the order.
                int warnings=0;
                saved=new Favorites(data,21,17,_=>warnings++);
                view=new RecordView(art,yesterday,false,false,saved);
                view.Resize(800,600);
                writes=data.Writes;
                data.FailBackup=true;
                Press(view.FavoriteButton);
                string failed=Draw();
                CheckThat(warnings==1&&data.Writes==writes&&failed.Contains("收藏未保存")&&failed.Contains("F取消收藏")
                    &&view.Selected?.English==samples[0].English&&saved.Items.SequenceEqual(samples),"failed removal rollback");
                CheckThat(view.ReadButton.W==0&&view.SlowButton.W==0&&!failed.Contains("慢读"),"no hidden speech actions");
                data.FailBackup=false;
                data.WriteGlobalData("favorites-21-17-backup",new{FormatVersion=2,Revision=100,Items=samples});
                saved=new Favorites(data,21,17,_=>warnings++);
                writes=data.Writes;
                view=new RecordView(art,yesterday,true,false,saved);
                view.Resize(800,600);
                view.ChangeFavorite(false);
                CheckThat(saved.ReadOnly&&view.Selected!=null&&view.FavoriteButton.W==0&&Draw().Contains("收藏只读")
                    &&data.Writes==writes,"browse last valid notebook without overwriting an unknown version");
                Console.WriteLine($"Favorite view OK: 2 pages, undo, continuation, {terms.Length} items, resize, 20k draws + 20k selection cycles 0 B.");
            }finally{Directory.Delete(dir,true);}
        }
    }
}
