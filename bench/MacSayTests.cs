using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using DewWords;

internal static class MacSayTests
{
    internal static void Run()
    {
        static void Require(bool value,string name){
            if(!value)throw new Exception("Mac say: "+name);
        }
        const string first="Thomas       fr_FR   # Bonjour\n"+
            "Reed (English (US))   en_US   # Hello!\r\n"+
            "Karen\ten_AU\t# Hi.\n";
        Require(MacSay.SelectVoices(first)==("Karen","Reed (English (US))"),"multi-word names and tabs");
        Require(MacSay.SelectVoices(first+"Samantha en_US # Hi\nAlex en_US # Hi")==
            ("Samantha","Alex"),"preferred voices");
        Require(MacSay.SelectVoices("Sam New en-GB # Hi")==("Sam New","Sam New"),"single voice");
        bool missing=false;
        try{MacSay.SelectVoices("Nadia fr_FR # en_US\nmalformed\n? en_US #\n-n en_US #");}
        catch(InvalidOperationException){missing=true;}
        Require(missing,"missing English voices");

        var list=MacSay.Command(null,0);
        Require(list.FileName=="/usr/bin/say"&&list.RedirectStandardOutput&&
            list.ArgumentList.SequenceEqual(new[]{"-v","?"}),"enumeration");
        const string name="Reed (English (US))";
        var speech=MacSay.Command(name,-1);
        Require(!speech.UseShellExecute&&speech.RedirectStandardInput&&speech.Arguments.Length==0&&
            speech.ArgumentList.SequenceEqual(new[]{"-v",name,"-r","170"}),"literal arguments");
        Require(MacSay.Command(name,-4).ArgumentList[3]=="140"&&MacSay.Command(name,-9).ArgumentList[3]=="90"&&
            MacSay.Command(name,4).ArgumentList[3]=="220","speech rates");
        Require(MacSay.PlainText("-v $10 [[rate 999]] Let's fish!\0")=="-v $10   rate 999   Let's fish! ","plain input");
        using var engine=new MacSay();
        int started=0;
        Require(!engine.Play("Skip",false,0,-1,()=>false,()=>started++)&&
                !engine.Play("Skip",true,100,-1,()=>true,()=>started++)&&started==0,"mute and cancellation");
        QuietPlayback();
        Console.WriteLine("Mac say: voices, literal input, speech rates, volume, cancellation and cleanup OK.");
    }

    private static void QuietPlayback()
    {
        int starts=0,direct=0,rendered=0,played=0,volume=0;
        string folder="";
        bool cancel=false,fail=false;
        static void Check(bool ok){if(!ok)throw new Exception("Mac say: quiet playback");}
        string Create()=>folder=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"))).FullName;
        bool Mock(ProcessStartInfo info,string? text,Func<bool> cancelled,Action? started,out string listing){
            listing="Samantha en_US # Hi";
            var args=info.ArgumentList;
            if(text==null){Check(started==null);return true;}
            if(info.FileName=="/usr/bin/say"){
                if(!args.Contains("-o")){
                    Check(volume>=100);
                    direct++;started!();return true;
                }
                Check(started==null&&args[^2]=="-o"&&args[^1]==Path.Combine(folder,"voice.aiff"));
                File.WriteAllText(args[^1],"fixture");
                rendered++;
                return !cancel;
            }
            Check(info.FileName=="/usr/bin/afplay"&&!info.UseShellExecute&&!info.RedirectStandardInput&&
                args.SequenceEqual(new[]{"-v","0."+volume.ToString("00",CultureInfo.InvariantCulture),Path.Combine(folder,"voice.aiff")})&&
                File.Exists(args[^1]));
            if(fail)throw new IOException("simulated playback failure");
            played++;started!();return true;
        }
        using var engine=new MacSay(Mock,Create);
        bool Play()=>engine.Play("test",false,volume,-1,()=>false,()=>starts++);
        var culture=CultureInfo.CurrentCulture;
        try{
            var decimalComma=(CultureInfo)culture.Clone();
            decimalComma.NumberFormat.NumberDecimalSeparator=",";
            CultureInfo.CurrentCulture=decimalComma;
            foreach(int n in new[]{100,200,1,50,99}){
                volume=n;
                Check(Play()&&!Directory.Exists(folder));
            }
            cancel=true;
            Check(!Play()&&!Directory.Exists(folder));
            cancel=false;fail=true;
            try{Play();throw new Exception("Expected playback failure");}
            catch(IOException e) when(e.Message=="simulated playback failure"){Check(!Directory.Exists(folder));}
            Check(starts==5&&direct==2&&rendered==5&&played==3);
        }finally{CultureInfo.CurrentCulture=culture;}
    }
}
