using System;
using System.Diagnostics;
using StardewModdingAPI;

namespace DewWords;

internal sealed record UpdateNotice(string Current,string Latest,bool Highlight);
internal enum UpdateSite { Nexus, GitHub }

// SMAPI 4.5.2 exposes the completed check on the registry entry, but not on IModInfo.
// Probe only our own entry when the album opens. Never poll, fetch, or execute a returned URL.
internal sealed class UpdateNotices
{
    private const string Key="update-notice";
    private sealed record Seen(string Version);
    private readonly Action<string> trace;
    private ISemanticVersion? seen;

    internal UpdateNotices(Action<string> trace)=>this.trace=trace;

    internal UpdateNotice? Check(IModInfo? info,ISemanticVersion current,IDataHelper data)
    {
        static object? Read(object? source,string name)=>source?.GetType().GetProperty(name)?.GetValue(source);
        ISemanticVersion latest;
        try{
            var suggestion=Read(Read(info,"UpdateCheckData"),"SuggestedUpdate");
            if(Read(suggestion,"Version") is not ISemanticVersion version||version.IsPrerelease()||
                !version.IsNewerThan(current))return null;
            latest=version;
        }catch(Exception ex){
            trace("SMAPI update result unavailable: "+ex.Message);
            return null;
        }

        // One marker across farms, independent of config and study data. Keep the session
        // marker even when the global data folder is read-only.
        bool highlight=seen==null||latest.IsNewerThan(seen);
        if(highlight){
            bool first=seen==null;
            seen=latest;
            try{
                if(first&&data.ReadGlobalData<Seen>(Key) is { } prior&&
                    SemanticVersion.TryParse(prior.Version,out var saved)&&!latest.IsNewerThan(saved)){
                    seen=saved;
                    highlight=false;
                }else data.WriteGlobalData(Key,new Seen(latest.ToString()));
            }catch(Exception ex){
                trace("Update reminder will only be remembered this session: "+ex.Message);
            }
        }
        return new(current.ToString(),latest.ToString(),highlight);
    }

    internal bool Open(UpdateSite site)
    {
        string url=site==UpdateSite.Nexus?"https://www.nexusmods.com/stardewvalley/mods/57575":
            "https://github.com/lxy20211010/DewWords/releases/latest";
        try{
            using var browser=Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
            return true;
        }catch(Exception ex){
            trace("Could not open the DewWords update page: "+ex.Message);
            return false;
        }
    }
}
