using System;
using System.Linq.Expressions;
using Microsoft.Xna.Framework.Audio;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace DewWords;

// Only touched on the game thread. Never write the player's volume preferences.
internal sealed class BackgroundMix
{
    private const float Reduced=.5011872f; // -6 dB
    private AudioEngine? engine;
    private Channel music,ambient;
    private float amount;

    // MonoGame has a public setter but no getter. Compile one read-only accessor on first use.
    internal static Func<AudioCategory,float> VolumeReader()
    {
        var category=Expression.Parameter(typeof(AudioCategory));
        return Expression.Lambda<Func<AudioCategory,float>>(Expression.Field(category,"_volume"),category).Compile();
    }

    private struct Channel
    {
        private static readonly Func<AudioCategory,float> Read=VolumeReader();
        private readonly AudioCategory category;
        private float baseline,applied;

        internal Channel(AudioCategory category)
        {
            this.category=category;
            baseline=applied=Read(category);
        }

        internal void Apply(float multiplier)
        {
            float current=Read(category);
            // Respect native fades, mute and changes from the player or another mod.
            if(current!=applied)baseline=current;
            applied=baseline*multiplier;
            if(applied!=current)category.SetVolume(applied);
        }
    }

    internal bool Update(AudioEngine? next,Voice.Playback state,int elapsedMs,int volume=100)
    {
        if(next?.IsDisposed==true)next=null;
        if(engine!=next)Restore();
        if(state==Voice.Playback.Playing)amount=Math.Min(1f,amount+elapsedMs/110f);
        else if(state==Voice.Playback.Idle)amount=Math.Max(0f,amount-elapsedMs/580f);
        if(amount<=0f){
            Restore();
            return state!=Voice.Playback.Idle;
        }
        if(next!=null){
            if(engine==null){
                music=new Channel(next.GetCategory("Music"));
                ambient=new Channel(next.GetCategory("Ambient"));
                engine=next;
            }
            // At +6 dB, give the voice another 6 dB of room without raising its peak.
            float floor=Reduced*100f/Math.Clamp(volume,100,Voice.MaxVolume);
            float factor=1f-(1f-floor)*amount;
            music.Apply(factor);
            ambient.Apply(factor);
        }
        return true;
    }

    internal void Restore()
    {
        amount=0;
        try{
            if(engine is {IsDisposed:false}){
                try{music.Apply(1);}
                finally{ambient.Apply(1);}
            }
        }finally{engine=null;music=ambient=default;}
    }
}

// The request starts on the main thread. The speech worker publishes only its playback state.
internal sealed class SpeechMixer
{
    private readonly BackgroundMix mix=new();
    private readonly Voice voice;
    private readonly IGameLoopEvents events;
    private readonly IMonitor log;
    private long last;
    private bool active;

    internal SpeechMixer(Voice voice,IGameLoopEvents events,IMonitor log)
    {
        this.voice=voice;this.events=events;this.log=log;
        voice.Requested+=Start;
        events.ReturnedToTitle+=(_,_)=>{voice.Stop();Reset();};
    }

    private void Start()
    {
        if(active)return;
        last=Environment.TickCount64;
        events.UpdateTicked+=Tick;
        active=true;
    }

    private void Tick(object? sender,UpdateTickedEventArgs e)
    {
        try{
            long now=Environment.TickCount64;
            if(OperatingSystem.IsMacOS()&&voice.TakeFallback() is string reason)
                log.LogOnce("Using macOS say for speech. "+reason,LogLevel.Warn);
            var engine=Game1.audioEngine;
            if(Context.IsSplitScreen||!mix.Update(engine is {IsDisposed:false}?engine.Engine:null,
                voice.State,(int)Math.Min(now-last,1000),voice.RequestedVolume))Reset();
            last=now;
        }catch(Exception ex){
            voice.Requested-=Start;
            log.LogOnce("Automatic background volume unavailable. "+ex.Message,LogLevel.Warn);
            Reset();
        }
    }

    private void Reset()
    {
        if(!active)return;
        events.UpdateTicked-=Tick;
        active=false;
        try{mix.Restore();}
        catch(Exception ex){log.LogOnce("Could not restore background volume. "+ex.Message,LogLevel.Warn);}
    }
}
