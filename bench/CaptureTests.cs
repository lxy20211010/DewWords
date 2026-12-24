using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using DewWords;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

sealed partial class Check
{
    // Exercise the observers offline without installing process-wide detours in the test runner.
    static void CaptureTests()
    {
        static T Empty<T>()=>(T)FormatterServices.GetUninitializedObject(typeof(T));
        static T Hook<T>(string name) where T:Delegate=>typeof(MenuCapture)
            .GetMethod(name,BindingFlags.NonPublic|BindingFlags.Static)!.CreateDelegate<T>();
        var pixel=Hook<Action<SpriteBatch,string,int,int,int,float,bool,Color?>>("PixelText");
        var plain=Hook<Action<SpriteBatch,SpriteFont,object,Vector2,Color>>("PlainText");
        var scaled=Hook<Action<SpriteBatch,SpriteFont,object,Vector2,Color,Vector2,Vector2>>("ScaledText");
        var tip=Hook<Action<SpriteBatch>>("EnterTip");
        var finish=Hook<Action<SpriteBatch>>("ExitTip");

        var batch=Empty<SpriteBatch>();
        var font=Empty<SpriteFont>();
        font.LineSpacing=24;
        var capture=new MenuCapture();
        void Draw(string text,int count=int.MaxValue)=>pixel(batch,text,2,2,count,1,false,null);
        capture.Begin(batch,640,480);
        Draw("I'd like a pumpkin.^-Caroline");
        Draw("Carving Pumpkins");
        Draw("Carving Pumpkins");
        Draw("Spirit's Eve!",8);
        Draw("10,771");Draw("10,771g");Draw("125G");
        Draw("鱼饵");
        Draw("...");
        Draw(@"Strings\UI:Missing");
        Draw("Strings/UI:Missing");
        Draw("Unrevealed",0);
        pixel(batch,"Faded",1,2,5,0,false,null);
        pixel(batch,"Glyphs",1,2,6,1,true,null);
        pixel(Empty<SpriteBatch>(),"Other screen",1,2,12,1,false,null);
        plain(batch,font,"Faded",Vector2.One,Color.Transparent);
        plain(batch,font,"Offscreen",new Vector2(650,0),Color.White);
        plain(batch,font,"Hidden\nVisible",new Vector2(0,-24),Color.White);
        scaled(batch,font,"Last line\nBelow",new Vector2(660,460),Color.White,new Vector2(20,0),new Vector2(2,2));
        capture.End();
        Draw("Late");
        CheckThat(capture.Lines.Select(f=>f.Text).SequenceEqual(new[]{"I'd like a pumpkin.\n-Caroline","Carving Pumpkins","Spirit's","Visible","Last line"}),"letter, journal, clipping and partial text");

        capture.Begin(batch,640,480);
        Draw("Funds");
        Draw("Bait");
        tip(batch);
        var label=new StringBuilder("Bait");
        plain(batch,font,label,Vector2.One,Color.White);
        plain(batch,font,label,Vector2.Zero,Color.White);
        label.Clear().Append("Causes fish to bite\r\nfaster.");
        scaled(batch,font,label,Vector2.One,Color.White,Vector2.Zero,Vector2.One);
        label.Clear();
        finish(batch);
        Draw("Farm");
        capture.End();
        CheckThat(capture.Lines.Count(f=>f.Section.IsTip)==2&&capture.Lines.Select(f=>f.Text).SequenceEqual(new[]{"Bait","Causes fish to bite\nfaster.","Funds","Bait","Farm"}),"tooltip priority, shadows and mutable text");

        capture.Begin(batch,640,480);
        for(int i=0;i<200;i++)Draw("Label "+i);
        tip(batch);
        Draw("Hover");
        finish(batch);
        capture.End();
        CheckThat(capture.Lines.Count<=80&&capture.Lines[0].Text=="Hover","bounded capture and focused item");
        capture.Begin(batch,640,480);
        Draw(new string('x',10000));
        CheckThat(capture.Lines.Single().Text.Length<=4096,"bounded strings");
        capture.Clear();
        Draw("Cancelled");
        CheckThat(capture.Lines.Count==0,"cancelled frame");
        var probe=new MenuCapture();
        probe.Probe(batch,640,480);
        Draw("X");Draw("10,771g");Draw("A B");Draw("汉字");Draw("Bait",1);
        Draw(@"Strings\UI:Missing");
        Draw("strings/UI:Missing");
        pixel(batch,"Faded",1,2,5,0,false,null);
        pixel(batch,"Glyphs",1,2,6,1,true,null);
        plain(batch,font,"Faded",Vector2.Zero,Color.Transparent);
        plain(batch,font,"Outside",new Vector2(640,0),Color.White);
        plain(batch,font,"Above\n123",new Vector2(0,-24),Color.White);
        plain(batch,font,"123\nBelow",new Vector2(0,456),Color.White);
        probe.End();
        CheckThat(!probe.HasText,"hidden, numeric, one-letter or clipped hint");
        probe.Probe(batch,640,480);
        Draw("Bait",2);
        Draw("Ignore later labels");
        probe.End();
        CheckThat(probe.HasText&&probe.Lines.Count==0,"pixel hint stopped without capture");
        probe.Clear();
        CheckThat(!probe.HasText,"stale hint");
        probe.Probe(batch,640,480);
        capture.Begin(batch,640,480);
        probe.Probe(batch,640,480);
        probe.End();
        Draw("Explicit lookup");
        capture.End();
        CheckThat(!probe.HasText&&capture.Lines.Single().Text=="Explicit lookup","passive hint stole active lookup");
        var visible=Hook<Func<object,int,bool,float,float,Rectangle,bool>>("VisibleWord");
        var clip=new Rectangle(0,24,120,24);
        CheckThat(!visible("Above^1^Below",100,true,0,24,clip)&&visible("1^Visible^2",100,true,0,24,clip),
            "hint scissor clipping");
        // Robin's left preview clips its own batch. The deferred batch for
        // the right panel hasn't yet applied its new state to the device.
        static void Field<T>(T obj,string name,object value)=>typeof(T)
            .GetField(name,BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(obj,value);
        var device=Empty<GraphicsDevice>();
        GC.SuppressFinalize(device);
        var split=Empty<SpriteBatch>();
        GC.SuppressFinalize(split);
        Field<GraphicsResource>(split,"graphicsDevice",device);
        Field(device,"_viewport",new Viewport(0,0,1280,960));
        Field(device,"_scissorRectangle",new Rectangle(0,0,640,960));
        var clipped=new RasterizerState{ScissorTestEnable=true};
        var full=RasterizerState.CullNone;
        foreach(var oldState in new[]{clipped,full})
        foreach(var state in new[]{clipped,full}){
            Field(device,"_rasterizerState",oldState);
            Field(split,"_rasterizerState",state);
            void Right()=>plain(split,font,"Coop",new Vector2(420,150),Color.White);
            probe.Probe(split,640,480);
            Right();probe.End();
            CheckThat(probe.HasText==!state.ScissorTestEnable,"current batch hint");
            capture.Begin(split,640,480);
            Right();
            plain(split,font,"Left",new Vector2(50,150),Color.White);
            capture.End();
            CheckThat(capture.Lines.Count==(state.ScissorTestEnable?1:2)&&capture.Lines[^1].Text=="Left",
                "current batch scissor and UI scale");
        }
        clipped.Dispose();
        label.Append("Bait");
        void ProbeFrame()
        {
            probe.Probe(batch,640,480);
            Draw("123g");
            tip(batch);
            scaled(batch,font,label,Vector2.One,Color.White,Vector2.Zero,Vector2.One);
            finish(batch);
            Draw("Later");
            probe.End();
        }
        for(int i=0;i<10000;i++)ProbeFrame();
        long ticks=Stopwatch.GetTimestamp();
        long baseline=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<20000;i++)ProbeFrame();
        long allocated=GC.GetAllocatedBytesForCurrentThread()-baseline;
        ticks=Stopwatch.GetTimestamp()-ticks;
        CheckThat(allocated==0&&probe.HasText&&probe.Lines.Capacity==0,"passive probe bytes "+allocated);
        Console.WriteLine($"Capture hints: 20000 probes, {allocated} B, {ticks*1000.0/Stopwatch.Frequency:F3} ms.");
        label.Clear();
        void Idle()
        {
            Draw("Idle");
            plain(batch,font,"Idle",Vector2.One,Color.White);
            scaled(batch,font,label,Vector2.One,Color.White,Vector2.Zero,Vector2.One);
        }
        // Exclude one-off allocations from the runtime's tiered compilation.
        long bytes=long.MaxValue;
        for(int pass=0;pass<3;pass++)
        {
            long start=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<10000;i++)Idle();
            bytes=Math.Min(bytes,GC.GetAllocatedBytesForCurrentThread()-start);
        }
        CheckThat(bytes==0,"idle capture allocation "+bytes);
        Console.WriteLine("Capture: letter, journal, item, clipping, limits and idle allocations OK.");
    }
}
