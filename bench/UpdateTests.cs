using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.Json;
using DewWords;
using StardewModdingAPI;
using StardewModdingAPI.Toolkit.Framework.Clients.WebApi;

sealed partial class Check
{
    static void UpdateTests(Artwork art,RecordSide record)
    {
        string dir=Path.Combine(Path.GetTempPath(),"DewWords-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir,"global"));
        try{
            var data=new TestData(dir);
            var trace=new List<string>();
            var updates=new UpdateNotices(trace.Add);
            // Exercise the real registry entry and the real update models without a network request.
            var type=typeof(IModInfo).Assembly.GetType("StardewModdingAPI.Framework.ModLoading.ModMetadata",true)!;
            var info=(IModInfo)FormatterServices.GetUninitializedObject(type);
            var current=new SemanticVersion("1.1.2");
            UpdateNotice? Read()=>updates.Check(info,current,data);
            CheckThat(Read()==null&&updates.Check(null,current,data)==null,"unavailable or pending result");
            var model=new ModEntryModel("DewWords.ValleyEnglish");
            type.GetMethod("SetUpdateData")!.Invoke(info,new[]{model});
            void Suggest(string next)=>model.SuggestedUpdate=new ModEntryVersionModel(new SemanticVersion(next),"https://example.invalid");
            CheckThat(Read()==null,"no suggested update");
            foreach(string v in new[]{"1.1.2","1.1.2+build","1.0.9","1.2.0-beta.1"}){
                Suggest(v);
                CheckThat(Read()==null,"ignore "+v);
            }
            CheckThat(data.Writes==0&&trace.Count==0,"no update writes or errors");
            Suggest("1.1.3");
            var notice=Read()!;
            CheckThat(notice is {Highlight:true,Current:"1.1.2",Latest:"1.1.3"}&&data.Writes==1,"new stable release");
            CheckThat(Read() is {Highlight:false},"same release across farms");
            updates=new UpdateNotices(trace.Add);
            CheckThat(Read() is {Highlight:false}&&data.Writes==1,"same release across sessions");
            Suggest("1.1.3+repack");
            CheckThat(Read() is {Highlight:false}&&data.Writes==1,"repack of the same release");
            Suggest("1.1.10");
            CheckThat(Read() is {Highlight:true}&&Read() is {Highlight:false}&&data.Writes==2,"numeric version order");
            data.FailBackup=true;
            Suggest("1.2.0");
            CheckThat(Read() is {Highlight:true}&&Read() is {Highlight:false}&&trace.Count==1,"read-only marker session");
            data.FailBackup=false;
            var favorites=new Favorites(data,21,17,trace.Add);
            favorites.Toggle(new Favorite(false,"I need some wood.","我需要木材。",true,110));
            favorites.Toggle(new Favorite(false,"I could use some company.","我想有人陪。",false,111));
            var visits=new List<UpdateSite>();
            bool Visit(UpdateSite site){visits.Add(site);return site==UpdateSite.Nexus;}
            var pic=new Check();
            var letters=ReadGlyphs();
            string Draw(RecordView album)
            {
                pic.Cmd.Clear();
                album.Draw(pic);
                var a=album.Bounds;
                foreach(var c in pic.Cmd)
                    CheckThat(c[4]>=a.X&&c[5]>=a.Y&&c[4]+c[6]<=a.X+a.W&&c[5]+c[7]<=a.Y+a.H+4,"update layout overflow");
                string text=new(pic.Cmd.Where(c=>c[1]>=32).Select(c=>letters[(c[0],c[1])]).ToArray());
                CheckThat(!text.Contains('?'),"update glyphs "+text);
                return text;
            }
            void Preview(string name,RecordView album)=>File.WriteAllText("art/"+name+".json",
                JsonSerializer.Serialize(new{album.Bounds,pic.Cmd}));
            int writes=data.Writes;
            foreach(var (w,h) in new[]{(310,200),(375,600),(592,426),(800,600),(1280,720)})
            foreach(bool pad in new[]{false,true})
            foreach(bool yesterday in new[]{false,true}){
                var update=new UpdateView(art,notice,Visit);
                var view=new RecordView(art,record,true,pad,favorites,update:update);
                view.Resize(w,h);
                if(yesterday)view.Move(SButton.PageDown);
                view.Move(SButton.Down);
                var selected=view.Selected;
                CheckThat(selected!=null&&Draw(view).Contains("单词本昨日常查有新版"),"notice after study tabs");
                if(w==1280&&!pad&&!yesterday)Preview("notice",view);
                var tab=pic.Cmd.First(c=>c[1]>=32&&letters[(c[0],c[1])]=='新');
                var next=yesterday?SButton.RightShoulder:SButton.LeftShoulder;
                if(pad)view.Move(next);
                else CheckThat(!view.Click(tab[4]+5,tab[5]+3),"click update tab");
                CheckThat(view.ActiveUpdate==update&&view.Selected==null&&!update.Highlight,"isolated optional page");
                string text=Draw(view);
                CheckThat(text.Contains("当前版本1.1.2新版1.1.3")&&text.Contains("打开NexusMods打开GitHub暂不更新"),"version & destinations");
                if(!pad&&!yesterday&&w is 310 or 1280)Preview("updates-"+w,view);
                view.ChangeFavorite(false);view.ChangeFavorite(true);
                var later=pic.Cmd.Single(c=>c[8]==0x486332&&c[5]>tab[5]+tab[7]);
                int x=later[4]+later[6]/2,y=later[5]+later[7]/2;
                if(pad)update.Confirm();
                else CheckThat(!view.Click(x,y),"defer by mouse");
                CheckThat(view.RepeatedBack(x+1,y+1)&&!view.Click(x+1,y+1)&&view.Selected==selected,
                    "second press cannot select or play the row behind defer");
                CheckThat(view.Selected==selected&&view.ActiveUpdate==null&&!Draw(view).Contains("有新版"),"safe default, selection restored");
                foreach(var target in new[]{view.FavoriteButton,view.UndoButton}){
                    int left=Math.Max(target.X,later[4]),top=Math.Max(target.Y,later[5]);
                    int right=Math.Min(target.X+target.W,later[4]+later[6]),bottom=Math.Min(target.Y+target.H,later[5]+later[7]);
                    if(left>=right||top>=bottom)continue;
                    view.Move(next);
                    view.Click(left,top);
                    view.Click(left,top);
                    CheckThat(view.ActiveUpdate==null&&view.Selected==selected&&data.Writes==writes,"defer over favorite controls");
                }
                view.Move(next);
                CheckThat(view.ActiveUpdate==update,"reopen updates from the original tab");
                view.SetUpdate(null);
                CheckThat(view.ActiveUpdate==null&&view.Selected==selected&&!Draw(view).Contains("更新"),"disable in place");
            }
            CheckThat(visits.Count==0&&data.Writes==writes,"no browser, marker or study writes");
            var large=new UpdateView(art,notice with {Latest="1.1.4+"+new string('x',150)},Visit);
            var small=new RecordView(art,null,false,false,update:large);
            small.Resize(310,200);small.Move(SButton.Tab);
            CheckThat(Draw(small).Contains("发现新版"),"oversize metadata in a compact window");
            var panel=new UpdateView(art,notice,Visit);
            var menu=new RecordMenu(new ModEntry(),art,null,null,new ModOptions(),false,panel);
            var screen=(RecordView)typeof(RecordMenu).GetField("view",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(menu)!;
            screen.Resize(1280,720);
            menu.Command(SButton.LeftShoulder);
            menu.Command(SButton.ControllerA);
            CheckThat(!panel.Active&&visits.Count==0,"default A returns");
            menu.Command(SButton.PageUp);
            menu.Command(SButton.DPadUp);
            var inputType=typeof(Mod).Assembly.GetType("StardewModdingAPI.Framework.Input.SInputState")!;
            var state=Activator.CreateInstance(inputType)!;
            var input=InputFor(state);
            var map=(IDictionary<SButton,SButtonState>)inputType.GetProperty("ButtonStates")!.GetValue(state)!;
            foreach(var key in new[]{SButton.LeftAlt,SButton.RightAlt,SButton.RightControl,SButton.LeftShift,SButton.LeftWindows}){
                map[key]=SButtonState.Held;
                CheckThat(menu.PassThrough(SButton.Enter,input),"preserve system shortcuts "+key);
                map.Clear();
            }
            CheckThat(!menu.PassThrough(SButton.Enter,input),"allow deliberate Enter");
            menu.Command(SButton.Space);menu.Command(SButton.LeftTrigger);
            CheckThat(panel.Active&&visits.Count==0,"speech shortcuts never browse");
            menu.Command(SButton.ControllerA);
            CheckThat(Draw(screen).Contains("无法打开网页")&&visits.Single()==UpdateSite.GitHub,"failure stays on page");
            var github=pic.Cmd.Last(c=>c[8]==0xf3ad53&&c[6]==352);
            menu.receiveLeftClick(github[4]+5,github[5]+3);
            CheckThat(visits.Count==1,"controller confirm then mouse must not request the same site twice");
            var nexus=pic.Cmd.First(c=>c[8]==0xf3ad53&&c[6]==352);
            menu.receiveLeftClick(nexus[4]+5,nexus[5]+3);
            menu.receiveLeftClick(nexus[4]+6,nexus[5]+4);
            CheckThat(Draw(screen).Contains("已请求打开网页")&&visits.Count==2&&visits[1]==UpdateSite.Nexus,"mouse opens once");
            menu.receiveLeftClick(screen.Settings.X+3,screen.Settings.Y+3);
            var settings=(SettingsView)typeof(RecordMenu).GetField("settings",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(menu)!;
            var back=settings.Back;
            menu.receiveLeftClick(back.X+back.W/2,back.Y+back.H/2);
            menu.receiveLeftClick(back.X+back.W/2,back.Y+back.H/2);
            CheckThat(panel.Active&&visits.Count==2,"double click settings back returns only to updates");
            menu.Command(SButton.ControllerB);
            CheckThat(!panel.Active,"back to original tab");
            menu.Command(SButton.PageDown);
            CheckThat(panel.Active,"reopen updates with PageDown");
            var sink=new Count();
            for(int i=0;i<1000;i++)screen.Draw(sink);
            long before=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<20000;i++)screen.Draw(sink);
            CheckThat(GC.GetAllocatedBytesForCurrentThread()==before&&data.Writes==writes&&visits.Count==2,"draw allocated or did I/O");
            var mod=new ModEntry();
            var options=new ModOptions{VoiceEnabled=false,SpeechVolume=85,PendingBindingHint=true};
            void Set(string name,object value)=>typeof(ModEntry).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(mod,value);
            Set("config",options);
            Set("settings",new PlayerSettings(data,dir,trace.Add));
            Set("voice",new Voice());
            var draft=new SettingsView(art,options,800,600);
            draft.Move(SButton.Up);draft.Move(SButton.Left);
            data.FailLocal=true;
            CheckThat(!mod.SaveSettings(draft)&&options.UpdateHint&&options.PendingBindingHint,"failed save keeps live options");
            data.FailLocal=false;
            CheckThat(mod.SaveSettings(draft)&&!options.UpdateHint&&!options.PendingBindingHint&&mod.GetUpdate(art)==null&&
                options.SpeechVolume==85&&options==data.ReadGlobalData<ModOptions>("settings"),"disabled skips registry and preserves preferences");
            Console.WriteLine("Updates: SMAPI metadata, versions, persistence, write failure, both study pages, links, 20 layouts and 20k draws 0 B.");
        }finally{Directory.Delete(dir,true);}
    }
}
