using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using StardewModdingAPI;
using StardewValley.Menus;

namespace DewWords;

// SMAPI objects stay on the game thread. The worker only sees a snapshot of IDs
// and a path, and publishes an immutable lookup table when the entire scan ends.
internal sealed class ModTranslations
{
    private readonly Dictionary<string,string?> owners=new(StringComparer.OrdinalIgnoreCase);
    private System.Reflection.Assembly? lastAssembly;
    private string? lastId;
    private CancellationTokenSource? stop;
    private Task<ModTextIndex>? loading;
    internal ModTextIndex? Ready=>loading is {IsCompletedSuccessfully:true}?loading.Result:null;

    internal void Start(IModHelper helper,string self)
    {
        if(loading!=null)return;
        var root=new DirectoryInfo(helper.DirectoryPath).Parent;
        while(root!=null&&!root.Name.Equals("Mods",StringComparison.OrdinalIgnoreCase))root=root.Parent;
        if(root==null||root.Parent==null)return;
        var mods=new Dictionary<string,string?>(StringComparer.OrdinalIgnoreCase);
        foreach(var info in helper.ModRegistry.GetAll()){
            var manifest=info.Manifest;
            if(manifest.UniqueID!=self)mods[manifest.UniqueID]=manifest.EntryDll;
        }
        Start(root,mods,Path.Combine(helper.DirectoryPath,"assets","sve.tsv"));
    }

    internal void Start(DirectoryInfo root,Dictionary<string,string?> mods,string? glossary=null)
    {
        if(mods.Count==0||loading!=null)return;
        foreach(var (id,dll) in mods){
            if(string.IsNullOrEmpty(dll))continue;
            string name=Path.GetFileNameWithoutExtension(dll);
            if(!owners.TryAdd(name,id))owners[name]=null;
        }
        var ids=new HashSet<string>(mods.Keys,StringComparer.OrdinalIgnoreCase);
        stop=new();
        var token=stop.Token;
        loading=Task.Run(()=>Load(root,ids,token,glossary),token);
    }

    internal void Clear()
    {
        stop?.Cancel();stop?.Dispose();stop=null;
        loading=null;owners.Clear();lastAssembly=null;lastId=null;
    }

    internal string? Owner(IClickableMenu? menu)
    {
        var assembly=MenuSection.VisiblePage(menu)?.GetType().Assembly;
        if(assembly==null||assembly==typeof(IClickableMenu).Assembly)return null;
        if(assembly!=lastAssembly){
            lastId=owners.GetValueOrDefault(assembly.GetName().Name!);
            lastAssembly=assembly;
        }
        return lastId;
    }

    // Only visit conventional mod/group directories. Never follow links, load
    // assemblies, execute content packs, inspect saves, or read arbitrary JSON.
    internal static ModTextIndex Load(DirectoryInfo root,HashSet<string> ids,CancellationToken token,string? glossary=null)
    {
        var index=new ModTextIndex();
        var folders=new Dictionary<string,DirectoryInfo?>(StringComparer.OrdinalIgnoreCase);
        int remaining=2048;
        long bytes=32*1024*1024;
        static bool Safe(FileSystemInfo file)=>file.Exists&&!file.Attributes.HasFlag(FileAttributes.ReparsePoint);
        static bool Invalid(Exception ex)=>ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or ArgumentException;
        JsonDocument Read(FileInfo file,int max)
        {
            using var input=file.OpenRead();
            if(input.Length>max||(bytes-=input.Length)<0)throw new IOException("Mod resource budget exceeded.");
            return JsonDocument.Parse(input,new JsonDocumentOptions{CommentHandling=JsonCommentHandling.Skip,AllowTrailingCommas=true,MaxDepth=16});
        }
        void Visit(DirectoryInfo folder,int depth)
        {
            try{
                foreach(var dir in folder.EnumerateDirectories()){
                    token.ThrowIfCancellationRequested();
                    if(--remaining<0||bytes<0){index.DisableShared();return;}
                    if(dir.Name.StartsWith('.')||!Safe(dir))continue;
                    var manifest=new FileInfo(Path.Combine(dir.FullName,"manifest.json"));
                    if(!manifest.Exists){
                        if(depth<4)Visit(dir,depth+1);
                        continue;
                    }
                    if(!Safe(manifest))continue;
                    var locale=new DirectoryInfo(Path.Combine(dir.FullName,"i18n"));
                    if(!Safe(locale))continue;
                    try{
                        using var data=Read(manifest,128*1024);
                        foreach(var prop in data.RootElement.EnumerateObject()){
                            if(!prop.Name.Equals("UniqueID",StringComparison.OrdinalIgnoreCase))continue;
                            if(prop.Value.GetString() is string id&&ids.Contains(id)&&!folders.TryAdd(id,locale)){
                                folders[id]=null;
                                index.DisableShared();
                            }
                            break;
                        }
                    }catch(Exception ex) when(Invalid(ex)){index.DisableShared();}
                }
            }catch(Exception ex) when(Invalid(ex)){index.DisableShared();}
        }
        Dictionary<string,string> Language(DirectoryInfo dir,string primary,string regional)
        {
            var values=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(string name in new[]{primary,regional}){
                var file=new FileInfo(Path.Combine(dir.FullName,name));
                if(!Safe(file))continue;
                using var data=Read(file,4*1024*1024);
                foreach(var prop in data.RootElement.EnumerateObject()){
                    if(values.Count>=50_000)throw new IOException("Too many language keys.");
                    if(prop.Value.ValueKind==JsonValueKind.String)values[prop.Name]=prop.Value.GetString()!;
                }
            }
            return values;
        }
        if(!Safe(root))return index;
        Visit(root,0);
        foreach(var (id,dir) in folders){
            token.ThrowIfCancellationRequested();
            if(dir==null)continue;
            try{
                var zh=Language(dir,"zh.json","zh-CN.json");
                bool sve=SveDialogue.Id.Equals(id,StringComparison.OrdinalIgnoreCase);
                if(zh.Count==0&&!sve)continue;
                var en=Language(dir,"default.json","en.json");
                Dictionary<string,string>? speakers=null;
                if(sve&&glossary!=null){
                    try{
                        var file=new FileInfo(glossary);
                        if(Safe(file)&&file.Length<=3*1024*1024){
                            speakers=new(StringComparer.OrdinalIgnoreCase);
                            SveDialogue.Supplement(File.ReadLines(file.FullName),en,zh,speakers,token);
                        }
                    }catch(Exception ex) when(Invalid(ex)){/* Optional. Keep installed pairs. */}
                }
                token.ThrowIfCancellationRequested();
                index.Add(id,en,zh,token,speakers);
            }catch(Exception ex) when(Invalid(ex)){index.DisableShared();}
        }
        index.Complete();
        return index;
    }
}
