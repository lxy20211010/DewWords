using System;
using System.IO;
using System.Linq;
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
                void Press(Area a)=>CheckThat(!view.Click(a.X+2,a.Y+2),"favorite buttons must not play a track");
                Press(view.FavoriteButton);
                view.Move(SButton.Tab);
                view.ChangeFavorite(false);
                CheckThat(saved.Items.Count==2&&saved.Items[0].English==line.English&&!saved.Items[0].IsWord&&
                          saved.Items[1].IsWord&&saved.Items[1].Day==day.Day,"save yesterday word and sentence");
                view.Move(SButton.DPadRight);
                CheckThat(view.Selected?.English==word.English,"saved words");
                view.ChangeFavorite(false);
                CheckThat(view.Selected==null&&saved.CanUndo&&saved.Items.Count==1,"remove last word");
                Press(view.UndoButton);
                CheckThat(view.Selected?.English==word.English&&!saved.CanUndo,"undo from empty tab");
                view.Click(view.Bounds.X+view.Bounds.W-38,view.Book.Y+50);
                CheckThat(view.Selected?.English==line.English&&view.Selected.Male,"click saved sentences");
                view.Move(SButton.DPadRight);
                CheckThat(view.Selected==word,"favorites wrap to yesterday");
                var longLine=new Favorite(false,new string('a',1024),new string('天',1024),false,111);
                saved.Toggle(longLine);
                view.Move(SButton.Left);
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
                var pic=new Check();
                var letters=ReadGlyphs();
                foreach(var (w,h) in new[]{(310,200),(320,228),(375,600),(592,426),(800,600),(1920,1080)}){
                    view.Resize(w,h);
                    CheckThat(view.Selected?.English==terms[^1].English,"keep last favorite after resize");
                    foreach(bool pad in new[]{true,false}){
                        view.Pad=pad;
                        pic.Cmd.Clear();
                        view.Draw(pic);
                        foreach(var c in pic.Cmd)
                            CheckThat(c[4]>=0&&c[5]>=0&&c[4]+c[6]<=w&&c[5]+c[7]<=h,"favorite layout overflow");
                        string text=new(pic.Cmd.Where(c=>c[1]>=32).Select(c=>letters[(c[0],c[1])]).ToArray());
                        CheckThat(!text.Contains('?')&&text.Contains("收藏词收藏句")&&text.Contains(pad?"RT取消收藏":"F取消收藏")
                            &&text.Contains($"{terms.Length}/{terms.Length}")&&text.Contains("/tɜːm/"),"favorite glyphs: "+text);
                    }
                }
                var sink=new Count();
                view.Draw(sink);
                long start=GC.GetAllocatedBytesForCurrentThread();
                for(int i=0;i<20000;i++)view.Draw(sink);
                CheckThat(GC.GetAllocatedBytesForCurrentThread()==start&&writes==data.Writes,"favorite draw allocated or wrote data");
                Console.WriteLine($"Favorite view OK: review, undo, continuation, {terms.Length} items, resize and 20k draws 0 B.");
            }finally{Directory.Delete(dir,true);}
        }
    }
}
