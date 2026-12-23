using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using StardewModdingAPI.Toolkit;
internal class Verify{
static void Main(string[] a){
   AssemblyLoadContext.Default.Resolving+=(ctx,id)=>{
        foreach(var d in new[]{a[0],Path.Combine(a[0],"smapi-internal"),"sdk","sdk/smapi-internal"}){
            string p=Path.GetFullPath(Path.Combine(d,id.Name+".dll"));
            if(File.Exists(p))return ctx.LoadFromAssemblyPath(p);
        }
        return null;
   };
   Validate(a[1]);
}
static void Validate(string dir){
    var mods=new ModToolkit().GetModFolders(Path.GetFullPath(dir),false).ToArray();
    if(mods.Length!=1)throw new Exception("not exactly one mod");
    var entry=mods[0];
    Console.WriteLine(entry.DisplayName+" "+entry.Type+" parse "+entry.ManifestParseError+" "+entry.ManifestParseErrorText);
    var mf=entry.Manifest!;
    if (mf.EntryDll!="DewWords.dll"||mf.UniqueID!="DewWords.ValleyEnglish")throw new Exception("bad manifest");
    if (File.Exists(Path.Combine(entry.Directory.FullName,"config.json")))throw new Exception("config shipped in clean install");
    var lib=Assembly.LoadFrom(Path.Combine(entry.Directory.FullName,mf.EntryDll));
    if(lib.GetName().Version?.ToString()!=mf.Version+".0"||entry.ManifestParseError!=StardewModdingAPI.Toolkit.Framework.ModScanning.ModParseError.None)throw new Exception("metadata mismatch");
    var entrypoint=lib.GetTypes().Single(t=>typeof(StardewModdingAPI.Mod).IsAssignableFrom(t));
    if(Activator.CreateInstance(entrypoint)==null)throw new Exception("no entrypoint");
    Console.WriteLine(mf.UniqueID+" "+mf.Version+" "+entrypoint.FullName+" instance OK");
}}
