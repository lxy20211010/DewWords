using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using DewWords;

sealed partial class Check
{
    static void SpeechStateTests()
    {
        var limits=new Voice();
        limits.Configure(new ModOptions{SpeechRate=int.MinValue,SpeechVolume=int.MinValue});
        CheckThat(limits.Rate(false)==-6&&limits.Rate(true)==-9&&limits.Volume==0,"slow offset after rate floor");
        limits.Configure(new ModOptions{SpeechRate=int.MaxValue,SpeechVolume=int.MaxValue});
        CheckThat(limits.Rate(false)==4&&limits.Rate(true)==1&&limits.Volume==200,"slow offset after rate cap");
        string text=new string('a',320)+"\n"+new string('b',318)+"🐓 long page.";
        for(int offset=0;offset<text.Length;){
            var span=text.AsSpan(offset);
            int n=Voice.ChunkLength(span);
            CheckThat(n>0&&n<=320&&n<=span.Length&&!char.IsHighSurrogate(span[n-1]),"speech chunk");
            offset+=n;
        }
        int requests=0;
        var voice=new Voice(()=>throw new InvalidOperationException("simulated SAPI failure")){Volume=0};
        voice.Requested+=()=>requests++;
        voice.Say("quail");voice.Preview(0,-1);
        CheckThat(voice.State==Voice.Playback.Idle&&requests==0,"silent requests started a worker");
        if(!OperatingSystem.IsWindows())return;
        voice.Preview(95,-1);
        CheckThat(SpinWait.SpinUntil(()=>voice.TakeError()=="simulated SAPI failure",3000)
                  &&requests==1&&voice.State==Voice.Playback.Idle,"failed engine left background ducked");
        Console.WriteLine("Speech state: mute, long text, failed engine OK.");
    }

    // The voice suite routes every playback stream to memory or a file, never to speakers.
    static object MemoryOutput(WindowsVoice engine)
    {
        var stream=Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpMemoryStream",true)!)!;
        var format=stream.GetType().InvokeMember("Format",BindingFlags.GetProperty,null,stream,null)!;
        format.GetType().InvokeMember("Type",BindingFlags.SetProperty,null,format,new object[]{22});
        Marshal.FinalReleaseComObject(format);
        engine.Player.GetType().InvokeMember("AudioOutputStream",BindingFlags.SetProperty,null,engine.Player,new[]{stream});
        return stream;
    }

    static void VerifyVoiceOutput(WindowsVoice engine)
    {
        int starts=0;
        foreach(bool male in new[]{false,true}){
            var output=MemoryOutput(engine);
            try{
                const string line="Good morning! Let's water the crops.";
                CheckThat(engine.Play(line,male,95,-1,()=>false,()=>starts++),"no preview");
                var bytes=(byte[])output.GetType().InvokeMember("GetData",BindingFlags.InvokeMethod,null,output,null)!;
                var samples=MemoryMarshal.Cast<byte,short>(bytes);
                int peak=0;
                foreach(short s in samples)peak=Math.Max(peak,Math.Abs((int)s));
                CheckThat(peak>1000&&peak<=30500,"bad output level");
                int tail=0;
                while(tail<samples.Length&&samples[^(tail+1)]==0)tail++;
                CheckThat(tail<=1110,"SAPI trailing silence was not trimmed");
                File.WriteAllBytes("sound/"+(male?"David":"Zira")+"-95.pcm",bytes);
            }finally{Marshal.FinalReleaseComObject(output);}
        }
        CheckThat(starts==2,"missed playback start");
        var sink=MemoryOutput(engine);
        try{
            CheckThat(!engine.Play("Cancelled",true,95,-1,()=>true,()=>starts++)&&starts==2,"cancel during synthesis");
            bool interrupt=false;
            CheckThat(!engine.Play("Good morning",false,95,-1,()=>interrupt,()=>interrupt=true)&&interrupt,
                      "cancel during playback");
        }finally{Marshal.FinalReleaseComObject(sink);}

        var worker=new Voice(()=>{
            var e=new WindowsVoice();
            Marshal.FinalReleaseComObject(MemoryOutput(e));
            return e;
        });
        worker.Say(new string('a',650),true);
        worker.Say("seeds",false,true);
        worker.Stop();
        CheckThat(worker.State==Voice.Playback.Idle,"stop state");
        worker.Preview(95,-1);
        CheckThat(SpinWait.SpinUntil(()=>worker.State==Voice.Playback.Idle,6000),"worker timeout");
        string? error=worker.TakeError();
        CheckThat(error==null,error??"voice failure");
        Console.WriteLine("In-memory SAPI: two voices, protected previews, preemption, stop and replay OK.");
    }
}
