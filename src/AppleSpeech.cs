using System;
using System.Runtime.InteropServices;
using System.Threading;
using static DewWords.AppleAudio;

namespace DewWords;

// AVFoundation on macOS only. All Objective-C objects belong to the voice
// worker. Only the two selected voice references outlive their pools.
internal sealed class AppleSpeech:ISpeechEngine
{
    private nint female,male;
    private readonly nint synthType,playerType,utteranceType;

    internal AppleSpeech()
    {
        nint pool=PushPool();
        try{
            synthType=Class("AVSpeechSynthesizer");
            playerType=Class("AVAudioPlayer");
            utteranceType=Class("AVSpeechUtterance");
            var (woman,man)=Voices();
            female=Send(woman,Sel("retain"));
            male=Send(man,Sel("retain"));
        }finally{PopPool(pool);}
    }

    // Prefer an installed US voice of the requested gender, then any English voice.
    internal static int Rank(string? language,int gender,bool male)
    {
        if(language==null||!(language=="en"||language.StartsWith("en-",StringComparison.OrdinalIgnoreCase)))return -1;
        int match=gender==(male?1:2)?4:gender==0?2:0;
        return match+(language.Equals("en-US",StringComparison.OrdinalIgnoreCase)?1:0);
    }

    private static (nint,nint) Voices()
    {
        nint voices=Send(Class("AVSpeechSynthesisVoice"),Sel("speechVoices"));
        nint count=Send(voices,Sel("count")),woman=0,man=0;
        int bestFemale=-1,bestMale=-1;
        nint item=Sel("objectAtIndex:"),locale=Sel("language"),gender=Sel("gender"),utf8=Sel("UTF8String");
        nint traits=Sel("voiceTraits");
        for(nint i=0;i<count;i++){
            nint voice=Send(voices,item,i);
            if(Responds(voice,traits)&&Send(voice,traits)!=0)continue; // personal or novelty voices
            string? lang=Marshal.PtrToStringUTF8(Send(Send(voice,locale),utf8));
            int sex=Responds(voice,gender)?(int)Send(voice,gender):0;
            int f=Rank(lang,sex,false),m=Rank(lang,sex,true);
            if(f>bestFemale){bestFemale=f;woman=voice;}
            if(m>bestMale){bestMale=m;man=voice;}
        }
        if(woman==0||man==0)throw new InvalidOperationException("No English Apple voice found.");
        return (woman,man);
    }

    internal static float Rate(int speed)=>Math.Clamp(.5f+speed*.035f,.2f,.7f);

    public bool Play(string text,bool male,int volume,int rate,Func<bool> cancelled,Action started)
    {
        if(cancelled()||volume<=0)return false;
        nint scope=PushPool();
        try{
            nint utterance=Send(utteranceType,Sel("speechUtteranceWithString:"),StringValue(text));
            if(utterance==0)throw new InvalidOperationException("Cannot create Apple utterance.");
            SetVoice(utterance,Sel("setVoice:"),male?this.male:female);
            SetFloat(utterance,Sel("setRate:"),Rate(rate));
            // Keep full precision during synthesis. Apply attenuation at the player.
            using var wave=new MacWave();
            nint synth=Send(synthType,Sel("new"));
            try{
                if(!AppleBuffers.Render(synth,utterance,wave,cancelled)||cancelled())return false;
            }finally{Release(synth);}
            wave.Finish(volume);
            return Listen(wave,volume,cancelled,started);
        }finally{PopPool(scope);}
    }

    private bool Listen(MacWave wave,int volume,Func<bool> cancelled,Action started)
    {
        if(cancelled())return false;
        nint data=Data(Class("NSData"),Sel("dataWithBytes:length:"),wave.Bytes,wave.Length);
        nint player=Init(Send(playerType,Sel("alloc")),Sel("initWithData:error:"),data,0);
        if(player==0)throw new InvalidOperationException("Cannot open speech audio.");
        try{
            if(cancelled())return false;
            SetFloat(player,Sel("setVolume:"),Math.Min(100,volume)/100f);
            if(!Flag(player,Sel("play")))throw new InvalidOperationException("Cannot start speech audio.");
            started();
            long deadline=Environment.TickCount64+wave.DurationMs+5000;
            nint playing=Sel("isPlaying");
            while(Flag(player,playing)){
                if(cancelled())return false;
                if(Environment.TickCount64>=deadline)throw new TimeoutException("Speech playback timed out.");
                Thread.Sleep(15);
            }
            return !cancelled();
        }finally{Command(player,Sel("stop"));Release(player);}
    }

    public void Dispose()
    {
        if(female!=0){Release(female);female=0;}
        if(male!=0){Release(male);male=0;}
    }
}

// objc_msgSend must use a fixed ABI for each parameter list, especially floats
// on Apple silicon. No Apple library is loaded until native speech is requested.
internal static class AppleAudio
{
    private const string ObjC="/usr/lib/libobjc.A.dylib",Msg="objc_msgSend";
    static AppleAudio()=>NativeLibrary.Load("/System/Library/Frameworks/AVFoundation.framework/AVFoundation");

    [DllImport(ObjC,EntryPoint="objc_autoreleasePoolPush")] internal static extern nint PushPool();
    [DllImport(ObjC,EntryPoint="objc_autoreleasePoolPop")] internal static extern void PopPool(nint pool);
    [DllImport(ObjC,EntryPoint="objc_getClass")] private static extern nint Find(string name);
    [DllImport(ObjC,EntryPoint="sel_registerName")] internal static extern nint Sel(string selector);
    [DllImport(ObjC,EntryPoint=Msg)] internal static extern nint Send(nint self,nint sel);
    [DllImport(ObjC,EntryPoint=Msg)] internal static extern nint Send(nint self,nint sel,nint arg);
    [DllImport(ObjC,EntryPoint=Msg)] internal static extern nint Init(nint self,nint sel,nint data,nint error);
    [DllImport(ObjC,EntryPoint=Msg)] internal static extern nint Data(nint self,nint sel,[In] byte[] data,nint length);
    [DllImport(ObjC,EntryPoint=Msg)] private static extern nint String(nint self,nint sel,[MarshalAs(UnmanagedType.LPUTF8Str)] string text);
    [DllImport(ObjC,EntryPoint=Msg)] internal static extern void SetVoice(nint self,nint sel,nint voice);
    [DllImport(ObjC,EntryPoint=Msg)] internal static extern void SetFloat(nint self,nint sel,float value);
    [DllImport(ObjC,EntryPoint=Msg)] internal static extern void Write(nint self,nint sel,nint utterance,nint block);
    [DllImport(ObjC,EntryPoint=Msg)] internal static extern void Command(nint self,nint sel);
    [DllImport(ObjC,EntryPoint=Msg)] internal static extern double Number(nint self,nint sel);
    [DllImport(ObjC,EntryPoint=Msg)] internal static extern uint Count(nint self,nint sel);
    [DllImport(ObjC,EntryPoint=Msg)] [return:MarshalAs(UnmanagedType.I1)] internal static extern bool Flag(nint self,nint sel);
    [DllImport(ObjC,EntryPoint=Msg)] [return:MarshalAs(UnmanagedType.I1)] internal static extern bool Flag(nint self,nint sel,nint arg);

    internal static bool Responds(nint value,nint selector)=>Flag(value,Sel("respondsToSelector:"),selector);
    internal static void Release(nint value)=>Command(value,Sel("release"));
    internal static nint StringValue(string text)=>String(Class("NSString"),Sel("stringWithUTF8String:"),text);
    internal static nint Class(string name)
    {
        nint result=Find(name);
        return result!=0?result:throw new PlatformNotSupportedException(name+" is unavailable.");
    }
}
