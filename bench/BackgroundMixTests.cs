using System;
using System.IO;
using System.Reflection;
using DewWords;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Playback=DewWords.Voice.Playback;

sealed partial class Check
{
    static void BackgroundMixTests(string game)
    {
        // Load only the real category definitions. No sound bank, playback or player settings.
        var location=typeof(TitleContainer).GetProperty("Location",BindingFlags.Static|BindingFlags.NonPublic)!;
        var previous=location.GetValue(null);
        try{
            location.SetValue(null,Path.GetFullPath(Path.Combine(game,"Content","XACT")));
            using var audio=new AudioEngine("FarmerSounds.xgs");
            var music=audio.GetCategory("Music");
            var ambient=audio.GetCategory("Ambient");
            var sounds=audio.GetCategory("Sound");
            var steps=audio.GetCategory("Footsteps");
            var level=BackgroundMix.VolumeReader();
            const float duck=.5011872f;
            static bool Near(float actual,float expected)=>Math.Abs(actual-expected)<.00001f;
            var mix=new BackgroundMix();
            music.SetVolume(.8f);ambient.SetVolume(.6f);
            sounds.SetVolume(.51f);steps.SetVolume(.37f);
            CheckThat(!mix.Update(audio,Playback.Idle,1000),"idle mix still ticking");
            CheckThat(mix.Update(audio,Playback.Preparing,1000),"stopped waiting for speech");
            CheckThat(level(music)==.8f&&level(ambient)==.6f,"ducked before speech started");
            CheckThat(mix.Update(audio,Playback.Playing,55),"stopped during attack");
            CheckThat(level(music)<.8f&&level(music)>.8f*duck,"missing attack fade");
            mix.Update(audio,Playback.Playing,55);
            CheckThat(Near(level(music),.8f*duck)&&Near(level(ambient),.6f*duck),"music or ambient gain");
            CheckThat(level(sounds)==.51f&&level(steps)==.37f,"game effects changed");
            mix.Update(audio,Playback.Preparing,1000);
            CheckThat(Near(level(music),.8f*duck),"volume jumped between requests");

            // The base game can fade music and mute ambient sound during a sentence.
            music.SetVolume(.25f);ambient.SetVolume(0);
            for(int i=0;i<1000;i++)mix.Update(audio,Playback.Playing,16);
            long before=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<20000;i++)mix.Update(audio,Playback.Playing,16);
            long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
            CheckThat(allocated==0,"steady background mix allocated");
            CheckThat(Near(level(music),.25f*duck)&&level(ambient)==0,"gain compounded or unmuted");
            CheckThat(mix.Update(audio,Playback.Idle,290),"stopped during release");
            CheckThat(level(music)>.25f*duck&&level(music)<.25f,"missing release fade");
            mix.Update(audio,Playback.Playing,110);
            CheckThat(Near(level(music),.25f*duck),"restart during release");
            CheckThat(!mix.Update(audio,Playback.Idle,580),"release did not finish");
            CheckThat(level(music)==.25f&&level(ambient)==0,"stale baselines after release");
            mix.Update(audio,Playback.Playing,110,200);
            CheckThat(Near(level(music),.25f*duck/2)&&level(ambient)==0&&level(sounds)==.51f,"boosted mix");
            mix.Update(audio,Playback.Idle,580,200);
            CheckThat(level(music)==.25f&&level(ambient)==0,"boosted mix restored");

            ambient.SetVolume(.45f);
            mix.Update(audio,Playback.Playing,1000);
            music.SetVolume(.17f);
            mix.Restore();
            mix.Restore();
            CheckThat(level(music)==.17f&&level(ambient)==.45f,"restore overwrote another writer");

            using var next=new AudioEngine("FarmerSounds.xgs");
            var replacement=next.GetCategory("Music");
            var original=level(replacement);
            mix.Update(audio,Playback.Playing,1000);
            mix.Update(next,Playback.Playing,1000);
            CheckThat(level(music)==.17f&&level(ambient)==.45f,"old engine left ducked");
            CheckThat(Near(level(replacement),original*duck),"replacement engine not ducked");
            mix.Update(null,Playback.Playing,1000);
            CheckThat(level(replacement)==original,"disconnect did not restore original level");
            using(var removed=new AudioEngine("FarmerSounds.xgs"))
                mix.Update(removed,Playback.Playing,1000);
            mix.Update(audio,Playback.Playing,1000);
            CheckThat(Near(level(ambient),.45f*duck),"reconnect failed");
            mix.Restore();
            CheckThat(level(sounds)==.51f&&level(steps)==.37f,"effects changed during restore");
            Console.WriteLine($"Background mix: fades, replacement, mute, external volume, effects OK. 20k ticks {allocated} B.");
        }finally{location.SetValue(null,previous);}
    }
}
