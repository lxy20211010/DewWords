using System;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Text.Json;
using StardewModdingAPI;
using DewWords;

sealed partial class Check
{
    static Dictionary<(int,int),char> ReadGlyphs()
    {
        // Decode emitted glyphs from the actual sheet, so a fallback '?' or stale shortcut fails the test.
        var letters=new Dictionary<(int,int),char>();
        using(var f=new BinaryReader(File.OpenRead("src/assets/type.bin"))){
            int count=f.ReadInt32();
            for(int i=0;i<count;i++){
                letters[(i%64*16,32+i/64*16)]=(char)f.ReadUInt16();
                f.BaseStream.Position+=33;
            }
        }
        return letters;
    }
    static void ManualTests(Artwork art)
    {
        var pic=new Check();
        var letters=ReadGlyphs();
        int layouts=0;
        var custom=new ModOptions{PreviewKey=SButton.F2,ToggleKey=SButton.F12,MenuKey=SButton.F4,VoiceEnabled=false,
            Bindings=new StudyBindings{
                Gamepad=StudyBindings.Default.Gamepad.Bind(StudyAction.Toggle,SButton.LeftTrigger)
                    .Bind(StudyAction.Word,SButton.ControllerY).Bind(StudyAction.Previous,SButton.RightShoulder),
                Keyboard=new StudyKeys{Toggle=SButton.F11,Word=SButton.MouseRight,Translate=SButton.MouseLeft,
                    Page=SButton.OemOpenBrackets,Previous=SButton.PageDown,Next=SButton.PageUp}
            }};
        foreach(var options in new[]{new ModOptions(),custom}){
            var book=new ManualView(art,options,false,310,200);
            foreach(var (w,h) in new[]{(310,200),(375,660),(448,258),(603,383),(604,384),(800,600),
                (879,499),(880,500),(1280,720),(1536,880),(1920,1080),(3840,2160)}){
                book.Resize(w,h);
                Area a=book.Bounds;
                CheckThat(a.X>=0&&a.Y>=0&&a.X+a.W<=w&&a.Y+a.H<=h,"manual bounds");
                foreach(var button in new[]{book.Previous,book.Next,book.Close})
                    CheckThat(a.Hit(button.X,button.Y)&&a.Hit(button.X+button.W-1,button.Y+button.H-1),"button bounds");
                foreach(bool pad in new[]{true,false}){
                    book.Turn(-1,pad);
                    CheckThat(book.Page==7&&book.Pad==pad,"previous page wraps, correct device");
                    for(int page=0;page<8;page++){
                        book.Turn(1,pad);
                        CheckThat(book.Page==page&&book.Pad==pad,"manual navigation");
                        pic.Cmd.Clear();book.Draw(pic);
                        var text=new System.Text.StringBuilder();
                        foreach(var c in pic.Cmd){
                            CheckThat(c[4]>=a.X&&c[5]>=a.Y&&c[4]+c[6]<=a.X+a.W&&c[5]+c[7]<=a.Y+a.H,"manual text bounds");
                            text.Append(letters[(c[0],c[1])]);
                        }
                        string shown=text.ToString();
                        CheckThat(!shown.Contains('?')||shown.Replace("eggs?","").IndexOf('?')<0,"missing manual glyph");
                        string Key(StudyAction action)=>StudyControls.Label(options.Bindings,pad,action).Replace(" ","");
                        if(page is 0 or 4){
                            string entry=Key(StudyAction.Toggle);
                            if(page==0&&entry=="R3")entry+="按下右摇杆";
                            if(page==4&&entry=="LT")entry="R3(宝箱LT)";
                            CheckThat(shown.Contains(entry+"切换查词"),"lookup toggle");
                            CheckThat(shown.Contains(Key(StudyAction.Translate)+(page==0?"翻译或翻页":"整段翻译")),"translate");
                        }
                        if(page==0){
                            CheckThat(shown.Contains(pad?"十字键左右":"鼠标悬停"),"word selection");
                            CheckThat(shown.Contains((pad?"B":"Esc")+"先收起翻译再返回"),"layered back");
                        }
                        if(page==1){
                            CheckThat(shown.Contains(Key(StudyAction.Word)+"朗读当前词"),"read word");
                            CheckThat(shown.Contains(Key(StudyAction.Page)+"朗读整页"),"read page");
                            CheckThat(shown.Contains(Key(StudyAction.Slow)+"慢读上次内容"),"slow replay");
                        }
                        if(page==2){
                            CheckThat(shown.Contains((pad?"LT":"Shift+Space")+"慢读"),"record slow stays fixed");
                            CheckThat(shown.Contains((pad?"LB/RB":"PgUp/PgDn")+"切换主页")
                                &&shown.Contains((pad?"十字键左右":"左右")+"切换词和句"),"record tabs");
                            CheckThat(shown.Contains("语音已关闭")==!options.VoiceEnabled,"voice state");
                        }
                        if(page==3){
                            string notice=!pad?options.MenuKey.ToString():options==custom?"冲突时R3查词LT慢读":"再按查词键退出查词";
                            CheckThat(shown.Contains(options.PreviewKey+"打开练习")&&shown.Contains(options.ToggleKey+"开关谷语")
                                &&shown.Contains(notice),"custom bindings and fallback");
                        }
                        if(page==4)CheckThat(shown.Contains((pad?"":"滚轮上或")+Key(StudyAction.Previous)+"上一页"+
                            (pad?"":"滚轮下或")+Key(StudyAction.Next)+"下一页"),"page order");
                        if(page==5)CheckThat(shown.Contains(pad?"LB/RB翻页":"滚轮翻页"),"manual page shortcuts");
                        if(page==6)CheckThat(shown.Contains((pad?"X":"O")+"设置里改键")
                            &&shown.Contains("恢复默认按两次"+(pad?"A":"Enter")),"bindings and restore");
                        if(page==7)CheckThat(shown.Contains(Key(StudyAction.Favorite)+"翻译时收藏句")
                            &&shown.Contains((pad?"L3":"Z")+"撤销上次取消"),"favorite keys");
                        if(options.VoiceEnabled&&(w==1280||w==604))
                            File.WriteAllText($"art/book-{w}-{pad}-{page}-{options.VoiceEnabled}.json",
                                JsonSerializer.Serialize(new{book.Bounds,book.Source.X,book.Source.Y,book.Source.Width,book.Source.Height,pic.Cmd}));
                        layouts++;
                    }
                    book.Turn(1,pad);
                }
            }
        }
        var view=new ManualView(art,new ModOptions(),true,1280,720);
        var sink=new Count();
        for(int n=0;n<1000;n++){view.Turn(1,n%2==0);view.Draw(sink);}
        long before=GC.GetAllocatedBytesForCurrentThread(),start=Stopwatch.GetTimestamp();
        for(int n=0;n<20000;n++){
            view.Turn(1,(n&4)==0);
            view.Draw(sink);
        }
        long elapsed=Stopwatch.GetTimestamp()-start,alloc=GC.GetAllocatedBytesForCurrentThread()-before;
        Console.WriteLine($"Guide {layouts} layouts. 20k turns + text draws {elapsed*1000d/Stopwatch.Frequency:F2} ms {alloc} B.");
        CheckThat(alloc==0&&sink.N!=0,"guide allocation");
    }
}
