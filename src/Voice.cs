using System;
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
    internal const int MinRate=-6,MaxRate=4;
    internal static int ClampRate(int value)=>Math.Clamp(value,MinRate,MaxRate);
    internal static int ClampVolume(int value)=>Math.Clamp(value,0,MaxVolume);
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
        Speed=ClampRate(options.SpeechRate);
        Volume=ClampVolume(options.SpeechVolume);
    }
    internal void Preview(int volume,int rate)=>
        Submit("Good morning! Let's water the crops.",false,ClampRate(rate),volume);
    public string? TakeError()=>Interlocked.Exchange(ref failure,null);
    internal int Rate(bool slow)=>ClampRate(Speed)-(slow?3:0);
    public void Say(string text,bool slow=false,bool male=false)=>Submit(text,male,Rate(slow),Volume);
    private void Submit(string text,bool male,int rate,int volume)
    {
        volume=ClampVolume(volume);
        if(volume==0){Stop();return;}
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
            pendingRate=rate;pendingVolume=volume;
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
                    ?new MacVoice(reason=>Interlocked.Exchange(ref fallback,reason)):new WindowsVoice());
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
