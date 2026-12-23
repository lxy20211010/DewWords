using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace DewWords;

// Emergency backend, used only by the speech worker. Direct say playback
// uses the system output level. Never change the user's mixer.
internal sealed class MacSay:ISpeechEngine
{
    internal delegate bool Execute(ProcessStartInfo info,string? text,Func<bool> cancelled,Action? started,out string listing);
    private readonly Execute run;
    private readonly Func<string> createFolder;
    private (string Female,string Male)? voices;

    internal MacSay():this(Run,PrivateFolder){ }
    internal MacSay(Execute run,Func<string> createFolder){this.run=run;this.createFolder=createFolder;}

    public bool Play(string text,bool male,int volume,int rate,Func<bool> cancelled,Action started)
    {
        if(volume<=0||string.IsNullOrWhiteSpace(text)||cancelled())return false;
        if(voices==null){
            if(!run(Command(null,0),null,cancelled,null,out var list))return false;
            voices=SelectVoices(list);
        }
        string voice=male?voices.Value.Male:voices.Value.Female;
        var speech=Command(voice,rate);
        if(volume>=100)return run(speech,text,cancelled,started,out _);

        // say has no per-utterance volume flag. Never retry at full volume.
        string folder=createFolder();
        string file=Path.Combine(folder,"voice.aiff");
        try{
            speech.ArgumentList.Add("-o");
            speech.ArgumentList.Add(file);
            if(!run(speech,text,cancelled,null,out _)||cancelled())return false;
            var player=new ProcessStartInfo("/usr/bin/afplay"){
                UseShellExecute=false,ArgumentList={"-v",(volume/100m).ToString("0.00",CultureInfo.InvariantCulture),file}
            };
            return run(player,text,cancelled,started,out _);
        }finally{
            try{File.Delete(file);}
            finally{Directory.Delete(folder);}
        }
    }

    // .NET 6 lacks Directory.CreateTempSubdirectory. Create atomically with mode 0700.
    [DllImport("/usr/lib/libSystem.B.dylib",EntryPoint="mkdir",SetLastError=true)]
    private static extern int MakeDirectory([MarshalAs(UnmanagedType.LPUTF8Str)] string path,ushort mode);
    private static string PrivateFolder()
    {
        string folder=Path.Combine(Path.GetTempPath(),"DewWords-"+Guid.NewGuid().ToString("N"));
        if(MakeDirectory(folder,0x1c0)!=0)throw new IOException("Cannot create private audio folder, errno "+Marshal.GetLastPInvokeError());
        return folder;
    }

    // say lists localized, sometimes multi-word names, a locale and a sample.
    // It exposes no gender metadata. Prefer known English voices, then share one.
    internal static (string Female,string Male) SelectVoices(string listing)
    {
        using var lines=new StringReader(listing);
        string? female=null,male=null,first=null;
        while(lines.ReadLine() is string line){
            int sample=line.IndexOf('#');
            if(sample<0)continue;
            string header=line[..sample].Trim();
            int split=Math.Max(header.LastIndexOf(' '),header.LastIndexOf('\t'));
            if(split<=0)continue;
            string locale=header[(split+1)..];
            if(!locale.StartsWith("en_",StringComparison.OrdinalIgnoreCase)&&
               !locale.StartsWith("en-",StringComparison.OrdinalIgnoreCase))continue;
            string name=header[..split].TrimEnd();
            if(name.StartsWith('-')||name=="?")continue;
            first??=name;
            switch(name.Split(' ',2)[0]){
                case "Samantha":female=name;break;
                case "Victoria":case "Karen":case "Moira":case "Serena":case "Ava":female??=name;break;
                case "Alex":male=name;break;
                case "Daniel":case "Tom":case "Aaron":case "Nathan":case "Reed":male??=name;break;
            }
        }
        if(first==null)throw new InvalidOperationException("No English voice found by macOS say.");
        return (female??male??first,male??female??first);
    }

    internal static ProcessStartInfo Command(string? voice,int rate)
    {
        var info=new ProcessStartInfo("/usr/bin/say"){
            UseShellExecute=false,RedirectStandardInput=true,StandardInputEncoding=new UTF8Encoding(false),
            RedirectStandardOutput=voice==null,ArgumentList={"-v",voice??"?"}
        };
        if(voice!=null){
            info.ArgumentList.Add("-r");
            info.ArgumentList.Add((180+10*Math.Clamp(rate,-9,4)).ToString(CultureInfo.InvariantCulture));
        }
        return info;
    }

    // Keep dialogue off the command line and disable embedded [[speech commands]].
    internal static string PlainText(string text)=>text.Replace('[',' ').Replace(']',' ').Replace('\0',' ');

    internal static bool Run(ProcessStartInfo info,string? text,Func<bool> cancelled,Action? started,out string listing)
    {
        listing="";
        if(cancelled())return false;
        using var process=Process.Start(info)??throw new InvalidOperationException("Can't start "+info.FileName);
        try{
            var output=info.RedirectStandardOutput?process.StandardOutput.ReadToEndAsync():null;
            if(cancelled())return false;
            if(info.RedirectStandardInput){
                if(text!=null)process.StandardInput.Write(PlainText(text));
                process.StandardInput.Close();
            }
            if(cancelled())return false;
            started?.Invoke();
            long deadline=Environment.TickCount64+5000+(text?.Length??0)*250L;
            while(!process.WaitForExit(20)){
                if(cancelled())return false;
                if(Environment.TickCount64>=deadline)throw new TimeoutException(info.FileName+" timed out.");
            }
            if(cancelled())return false;
            if(process.ExitCode!=0)throw new InvalidOperationException(info.FileName+" failed with exit code "+process.ExitCode);
            if(output!=null)listing=output.GetAwaiter().GetResult();
            return true;
        }finally{
            if(!process.HasExited){
                process.Kill();
                process.WaitForExit(1000);
            }
        }
    }

    public void Dispose(){ } // Each invocation owns and closes its own process.
}
