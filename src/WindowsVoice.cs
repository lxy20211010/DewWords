using System;
using System.Reflection;
using System.Runtime.InteropServices;

namespace DewWords;

// Synthesize and play on the same STA, with independent SAPI output streams.
internal sealed class WindowsVoice:ISpeechEngine
{
    private static object? Call(object obj,string name,BindingFlags how,params object[] parameters)
        =>obj.GetType().InvokeMember(name,how,null,obj,parameters);
    private const BindingFlags Method=BindingFlags.InvokeMethod,Put=BindingFlags.SetProperty;
    private static void Release(object? item){if(item!=null&&Marshal.IsComObject(item))Marshal.FinalReleaseComObject(item);}

    private const int AsyncText=19, AsyncStream=3; // purge old requests, plain text only
    private const int SampleRate=22050;
    private static object Create(string id)=>Activator.CreateInstance(Type.GetTypeFromProgID(id,true)!)!;
    private readonly object synth=Create("SAPI.SpVoice");
    internal object Player {get;}
    private readonly object? list;
    private readonly int zira,david;
    private int current=-1;
    public WindowsVoice(){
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
