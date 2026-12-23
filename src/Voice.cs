using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace DewWords;

internal interface ISpeechEngine:IDisposable
{
    bool Play(string text,bool male,int volume,int rate,Func<bool> cancelled,Action started);
}

// One worker per active session. New requests replace the current job.
// Engines are opened lazily and retire after 25 seconds of inactivity.
internal sealed class Voice
{
    private readonly object gate=new();
    private readonly AutoResetEvent signal=new(false);
    private bool alive;
    private volatile string? pending;
    private bool pendingMale;
    private int pendingRate,pendingVolume;
    private string? failure;
    public const int DefaultVolume=150, MaxVolume=200;
    internal enum Playback { Idle, Preparing, Playing }
    private volatile Playback state;
    internal Playback State=>state;
    internal int RequestedVolume=>pendingVolume;
    internal event Action? Requested;
    private readonly Func<ISpeechEngine>? open;
    private string? fallback;
    internal string? TakeFallback()=>Interlocked.Exchange(ref fallback,null);
    public Voice(){}
    internal Voice(Func<ISpeechEngine> open)=>this.open=open;

    public int Speed {get;set;}
    public int Volume {get;set;}=DefaultVolume;
    public void Configure(ModOptions options)
    {
        Speed=Math.Clamp(options.SpeechRate,-6,4);
        Volume=Math.Clamp(options.SpeechVolume,0,MaxVolume);
    }
    internal void Preview(int volume,int rate)=>
        Submit("Good morning! Let's water the crops.",false,Math.Clamp(rate,-6,4),volume);
    public string? TakeError()=>Interlocked.Exchange(ref failure,null);
    internal int Rate(bool slow)=>Math.Clamp(Speed,-6,4)-(slow?3:0);
    public void Say(string text,bool slow=false,bool male=false)=>Submit(text,male,Rate(slow),Volume);
    private void Submit(string text,bool male,int rate,int volume)
    {
        if(volume<=0){Stop();return;}
        if(!OperatingSystem.IsWindows()&&!OperatingSystem.IsMacOS()&&open==null){
            failure="Speech is supported on Windows and macOS.";return;
        }
        if(string.IsNullOrWhiteSpace(text))return;
        lock(gate){
            if(!alive){
                var t=new Thread(Worker){IsBackground=true,Name="DewWords voice"};
                if(OperatingSystem.IsWindows())t.SetApartmentState(ApartmentState.STA);
                alive=true;
                try{t.Start();}catch{alive=false;throw;}
            }
            pending=text;pendingMale=male;
            pendingRate=rate;pendingVolume=Math.Min(MaxVolume,volume);
            state=Playback.Preparing;
            signal.Set();
        }
        // All Submit callers are on the game thread.
        Requested?.Invoke();
    }

    public void Stop()
    {
        lock(gate){
            if(state==Playback.Idle)return;
            state=Playback.Idle;
            pending="";
            signal.Set();
        }
    }
    private static object? Call(object obj,string name,BindingFlags how,params object[] parameters)
        =>obj.GetType().InvokeMember(name,how,null,obj,parameters);
    private const BindingFlags Method=BindingFlags.InvokeMethod,Put=BindingFlags.SetProperty;
    private static void Release(object? item){if(item!=null&&Marshal.IsComObject(item))Marshal.FinalReleaseComObject(item);}
    // Synthesize and play on the same STA, with independent SAPI output streams.
    internal sealed class Engine:ISpeechEngine
    {
        private const int AsyncText=19, AsyncStream=3; // purge old requests, plain text only
        private const int SampleRate=22050;
        private static object Create(string id)=>Activator.CreateInstance(Type.GetTypeFromProgID(id,true)!)!;
        private readonly object synth=Create("SAPI.SpVoice");
        internal object Player {get;}
        private readonly object? list;
        private readonly int zira,david;
        private int current=-1;
        public Engine(){
            try{
                Player=Create("SAPI.SpVoice");
                list=Call(synth,"GetVoices",Method,"","")!;
                int count=(int)Call(list,"Count",BindingFlags.GetProperty)!;
                int first=-1,z=-1,d=-1;
                for(int i=0;i<count;i++){
                    var token=Call(list,"Item",Method,i)!;
                    try{
                        string lang=(string)Call(token,"GetAttribute",Method,"Language")!;
                        if(!int.TryParse(lang.Split(';')[0],System.Globalization.NumberStyles.HexNumber,null,out int code)||(code&1023)!=9)continue;
                        if(first<0)first=i;
                        string id=(string)Call(token,"Id",BindingFlags.GetProperty)!;
                        if(id.Contains("Zira",StringComparison.OrdinalIgnoreCase))z=i;
                        if(id.Contains("David",StringComparison.OrdinalIgnoreCase))d=i;
                    }finally{Release(token);}
                }
                if(first<0)throw new InvalidOperationException("No English SAPI voice is installed.");
                zira=z<0?first:z;
                david=d<0?zira:d;
            }catch{Dispose();throw;}
        }
        private void Configure(bool male,int volume,int rate)
        {
            int index=male?david:zira;
            if(index!=current){
                var token=Call(list!,"Item",Method,index)!;
                try{Call(synth,"Voice",Put,token);current=index;}
                finally{Release(token);}
            }
            Call(synth,"Volume",Put,Math.Min(volume,100));
            Call(synth,"Rate",Put,rate);
        }

        private static object MemoryStream()
        {
            var stream=Create("SAPI.SpMemoryStream");
            try{
                var format=Call(stream,"Format",BindingFlags.GetProperty)!;
                try{Call(format,"Type",Put,22);} // SAFT22kHz16BitMono
                finally{Release(format);}
                return stream;
            }catch{Release(stream);throw;}
        }

        private static bool Wait(object speaker,Func<bool> cancelled,int timeoutMs)
        {
            long deadline=Environment.TickCount64+timeoutMs;
            while(!cancelled()){
                if((bool)Call(speaker,"WaitUntilDone",Method,25)!)return true;
                if(Environment.TickCount64>=deadline){
                    Call(speaker,"Speak",Method,"",AsyncText);
                    throw new TimeoutException("Speech device did not complete the request.");
                }
            }
            Call(speaker,"Speak",Method,"",AsyncText);
            return false;
        }

        private static byte[] Prepare(byte[] pcm,int volume)
        {
            // SAPI can append ~800 ms of silence. Keep 50 ms after the last audible sample.
            var samples=MemoryMarshal.Cast<byte,short>(pcm);
            int end=samples.Length;
            while(end>0&&samples[end-1]==0)end--;
            if(end==0)return Array.Empty<byte>();
            int count=Math.Min(samples.Length,end+SampleRate/20);
            SpeechGain.Apply(samples[..count],volume);
            if(count<samples.Length)Array.Resize(ref pcm,count*2);
            return pcm;
        }

        private byte[] Render(string text,Func<bool> cancelled,int volume)
        {
            var stream=MemoryStream();
            try{
                Call(synth,"AudioOutputStream",Put,stream);
                Call(synth,"Speak",Method,text,AsyncText);
                if(!Wait(synth,cancelled,15000)||cancelled())return Array.Empty<byte>();
                return Prepare((byte[])Call(stream,"GetData",Method)!,volume);
            }finally{Release(stream);}
        }

        // SAPI SetData overwrites bytes without truncating a longer stream.
        public bool Play(string text,bool male,int volume,int rate,Func<bool> cancelled,Action started)
        {
            Configure(male,volume,rate);
            byte[] pcm=Render(text,cancelled,volume);
            if(pcm.Length==0||cancelled())return false;
            var stream=MemoryStream();
            try{
                Call(stream,"SetData",Method,pcm);
                if(cancelled())return false;
                Call(Player,"SpeakStream",Method,stream,AsyncStream);
                started();
                return Wait(Player,cancelled,5000+(int)(pcm.Length*1000L/(SampleRate*sizeof(short))));
            }finally{Release(stream);}
        }

        public void Dispose(){Release(Player);Release(list);Release(synth);}
    }

    // Bound the in-memory recording and time to first speech on long pages.
    internal static int ChunkLength(ReadOnlySpan<char> text)
    {
        const int limit=320;
        if(text.Length<=limit)return text.Length;
        int cut=text[..limit].LastIndexOfAny('.','!','?');
        if(cut<limit/2)cut=text[..limit].LastIndexOfAny(' ','\n','\t');
        if(cut>=0)return cut+1;
        return char.IsHighSurrogate(text[limit-1])?limit-1:limit;
    }

    private void Worker()
    {
        ISpeechEngine? engine=null;
        Func<bool> cancelled=()=>pending!=null;
        Action started=()=>{lock(gate){if(pending==null)state=Playback.Playing;}};
        try{
            while(true){
                bool signaled=signal.WaitOne(25000);
                string? text;bool male;int rate,volume;
                lock(gate){
                    if(!signaled&&pending==null){alive=false;return;}
                    text=pending;male=pendingMale;pending=null;
                    rate=pendingRate;volume=pendingVolume;
                }
                if(string.IsNullOrEmpty(text))continue;
                engine??=open?.Invoke()??(OperatingSystem.IsMacOS()
                    ?new MacVoice(reason=>Interlocked.Exchange(ref fallback,reason)):new Engine());
                for(int i=0;i<text.Length&&!cancelled();){
                    int length=ChunkLength(text.AsSpan(i));
                    string part=text.Substring(i,length);
                    i+=length;
                    if(!string.IsNullOrWhiteSpace(part)&&!engine.Play(part,male,volume,rate,cancelled,started))break;
                }
                lock(gate){if(pending==null)state=Playback.Idle;}
            }
        }
        catch(Exception ex){
            lock(gate){alive=false;pending=null;state=Playback.Idle;}
            Interlocked.Exchange(ref failure,ex.GetBaseException().Message);
        }
        finally{engine?.Dispose();}
    }
}
