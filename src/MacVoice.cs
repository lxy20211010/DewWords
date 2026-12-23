using System;

namespace DewWords;

// Called only from Voice's worker. A failed native engine stays retired until
// the worker expires. Never replay an utterance that has already started.
internal sealed class MacVoice:ISpeechEngine
{
    private readonly Action<string> notify;
    private readonly Func<ISpeechEngine> primary,backup;
    private ISpeechEngine? engine;
    private bool usingBackup;

    internal MacVoice(Action<string> notify):this(notify,()=>new AppleSpeech(),()=>new MacSay()){}
    internal MacVoice(Action<string> notify,Func<ISpeechEngine> primary,Func<ISpeechEngine> backup)
    {
        this.notify=notify;
        this.primary=primary;
        this.backup=backup;
    }

    public bool Play(string text,bool male,int volume,int rate,Func<bool> cancelled,Action started)
    {
        if(volume<=0||cancelled())return false;
        if(!usingBackup){
            bool audible=false;
            try{
                engine??=primary();
                return engine.Play(text,male,volume,rate,cancelled,()=>{audible=true;started();});
            }catch(Exception error) when(error is not OutOfMemoryException){
                engine?.Dispose();
                engine=null;
                if(cancelled())return false;
                usingBackup=true;
                notify(error.GetBaseException().Message);
                if(audible)return false;
            }
        }
        engine??=backup();
        return !cancelled()&&engine.Play(text,male,volume,rate,cancelled,started);
    }

    public void Dispose()=>engine?.Dispose();
}
