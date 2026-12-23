using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DewWords;

internal static class MacVoiceTests
{
    private static void Require(bool ok,string name){if(!ok)throw new Exception("Mac speech: "+name);}

    private sealed class Stub:ISpeechEngine
    {
        internal bool Error,Audible,Disposed;
        internal int Calls;
        public bool Play(string text,bool male,int volume,int rate,Func<bool> cancelled,Action started)
        {
            Require(!Disposed&&text=="quail"&&male&&volume==150&&rate==-4,"request changed");
            Calls++;
            if(Audible)started();
            if(Error)throw new InvalidOperationException("simulated engine failure");
            return !cancelled();
        }
        public void Dispose()=>Disposed=true;
    }

    internal static void Run()
    {
        Require(AppleSpeech.Rank("zh-CN",1,true)<0&&AppleSpeech.Rank("en-US",1,true)>AppleSpeech.Rank("en-US",2,true)
            &&AppleSpeech.Rank("en-GB",2,false)>AppleSpeech.Rank("en-US",0,false),"English voice preference");
        Require(AppleSpeech.Rate(-9)>0&&AppleSpeech.Rate(-4)<AppleSpeech.Rate(-1)&&AppleSpeech.Rate(4)<1,"rate");
        Audio();
        Routing();
        Console.WriteLine("Mac speech offline: PCM16/float, WAV length, gain, cancellation, fallback, worker OK.");
    }

    // Explicit, audible hardware check. Exercise both routes independently so
    // a working say command cannot hide a missing AVFoundation callback.
    private const string Core="/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    [DllImport(Core)] private static extern int CFRunLoopRunInMode(nint mode,double seconds,byte afterSource);
    internal static void Listen()
    {
        if(!OperatingSystem.IsMacOS())throw new PlatformNotSupportedException("This check needs a Mac.");
        Run();
        MacSayTests.Run();
        var test=Task.Run(()=>{
            using var apple=new AppleSpeech();
            using var say=new MacSay();
            int starts=0;
            void Check(ISpeechEngine engine,string text,bool male,int volume,int rate){
                int before=starts;
                Require(engine.Play(text,male,volume,rate,()=>false,()=>starts++)&&starts==before+1,text);
            }
            Check(apple,"Apple speech. Good morning!",false,75,-1);
            Check(apple,"Let's water the crops.",true,100,-4);
            bool stop=false;
            Require(!apple.Play("This phrase should stop right away.",false,60,0,()=>stop,()=>stop=true)&&stop,"interrupt");
            Check(apple,"Quail.",false,100,0);
            Check(say,"Quiet backup.",false,40,-1);
            Check(say,"Backup speech.",true,100,-4);
        });
        nint framework=NativeLibrary.Load(Core);
        try{
            nint mode=Marshal.ReadIntPtr(NativeLibrary.GetExport(framework,"kCFRunLoopDefaultMode"));
            long deadline=Environment.TickCount64+90000;
            while(!test.IsCompleted){
                if(Environment.TickCount64>=deadline)throw new TimeoutException("Mac audio check took over 90 seconds.");
                if(CFRunLoopRunInMode(mode,.02,0)==1)Thread.Sleep(10);
            }
        }finally{NativeLibrary.Free(framework);}
        test.GetAwaiter().GetResult();
        Console.WriteLine("Native and backup playback returned successfully. Verify the sound by ear.");
    }

    private static void Audio()
    {
        using var wave=new MacWave();
        void Reject(Action action){
            try{action();}catch(InvalidDataException){return;}
            throw new Exception("invalid speech input accepted");
        }
        Reject(()=>wave.Finish(100));
        var memory=Marshal.AllocHGlobal(4096*4);
        try{
            Reject(()=>wave.Append(memory,int.MaxValue,48000,false));
            var sample=new float[4096];
            sample[0]=1.2f;sample[1]=-1.5f;sample[2]=.2f;
            Marshal.Copy(sample,0,memory,sample.Length);
            wave.Append(memory,sample.Length,24000,true);
            Reject(()=>wave.Append(memory,100,22050,true));
            var tail=new short[]{1234,-999,500};
            Marshal.Copy(tail,0,memory,tail.Length);
            wave.Append(memory,tail.Length,24000,false);
            wave.Finish(200);
            var b=wave.Bytes;
            Require(Encoding.ASCII.GetString(b,0,4)=="RIFF"&&Encoding.ASCII.GetString(b,8,8)=="WAVEfmt "&&
                Encoding.ASCII.GetString(b,36,4)=="data"&&BitConverter.ToInt32(b,24)==24000&&
                BitConverter.ToInt32(b,4)==wave.Length-8&&BitConverter.ToInt32(b,40)==8198,"WAV header");
            var pcm=MemoryMarshal.Cast<byte,short>(b.AsSpan(44,wave.Length-44));
            Require(pcm[0]>0&&pcm[1]<0&&pcm[^3]>1234&&pcm[^2]<0,"sample conversion and gain");
            foreach(short n in pcm)Require(Math.Abs((int)n)<=30500,"peak");
        }finally{Marshal.FreeHGlobal(memory);}
    }

    private static void Routing()
    {
        int starts=0,warnings=0;
        bool Play(MacVoice voice,bool cancel=false)=>voice.Play("quail",true,150,-4,()=>cancel,()=>starts++);
        var apple=new Stub{Audible=true};
        var say=new Stub{Audible=true};
        using(var backend=new MacVoice(_=>warnings++,()=>apple,()=>say)){
            Require(!Play(backend,true)&&apple.Calls==0&&say.Calls==0,"pre-cancel");
            Require(Play(backend)&&starts==1&&say.Calls==0&&warnings==0,"prefer native");
            apple.Error=true;
            Require(!Play(backend)&&apple.Disposed&&starts==2&&say.Calls==0,"no double playback");
            Require(Play(backend)&&starts==3&&say.Calls==1&&warnings==1,"sticky fallback");
        }
        Require(say.Disposed,"release fallback");
        using(var fail=new MacVoice(_=>warnings++,()=>throw new DllNotFoundException(),()=>new Stub{Audible=true}))
            Require(Play(fail)&&starts==4&&warnings==2,"missing framework fallback");
        using(var fail=new MacVoice(_=>warnings++,()=>new Stub{Error=true},()=>new Stub{Audible=true}))
            Require(Play(fail)&&starts==5&&warnings==3,"render fallback");
        var worker=new Voice(()=>new MacVoice(_=>{},()=>new Stub{Error=true},()=>new Stub{Error=true})){Speed=-1,Volume=150};
        worker.Say("quail",true,true);
        Require(SpinWait.SpinUntil(()=>worker.TakeError()=="simulated engine failure",3000)
            &&worker.State==Voice.Playback.Idle,"both engines failed");
    }
}
