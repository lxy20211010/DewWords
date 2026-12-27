using System;
using System.IO;
using StardewModdingAPI;

namespace DewWords;

public sealed record ModOptions
{
    public int FormatVersion {get;init;}=1;
    public SButton PreviewKey {get;set;}=SButton.F6;
    public SButton ReadKey {get;set;}=SButton.F7;
    public SButton ToggleKey {get;set;}=SButton.F8;
    public SButton TranslationKey {get;set;}=SButton.F9;
    public SButton MenuKey {get;set;}=SButton.F10;
    public StudyBindings Bindings {get;set;}=StudyBindings.Default;
    public bool PickupNames {get;set;}=true;
    public bool LookupHint {get;set;}=true;
    public bool UpdateHint {get;set;}=true;
    public bool ReadModTranslations {get;set;}=true;
    public bool EnglishInChinese {get;set;}=true;
    public bool PendingBindingHint {get;set;}
    public bool GramophoneEnabled {get;set;}=true;
    public int SpeechRate {get;set;}=-1;
    public int SpeechVolume {get;set;}=Voice.DefaultVolume;
    public bool VoiceEnabled {get;set;}=true;
    public bool ControllerEnabled {get;set;}=true;
}

// config.json belongs to the player. Read it before creating any defaults.
internal sealed class PlayerSettings
{
    private const string FileName="config.json", BackupKey="settings";
    private readonly IDataHelper data;
    private readonly string folder;
    private readonly Action<string> warn;
    private bool localReadOnly,backupReadOnly;

    internal PlayerSettings(IDataHelper data,string folder,Action<string> warn)
    {
        this.data=data;this.folder=folder;this.warn=warn;
    }

    internal ModOptions Load()
    {
        ModOptions? local=null,backup=null;
        try{
            local=Check(data.ReadJsonFile<ModOptions>(FileName));
            if(local==null&&File.Exists(Path.Combine(folder,FileName)))
                throw new InvalidDataException("Empty config.");
        }catch(Exception ex){
            localReadOnly=true;
            warn("Leaving config.json untouched. Check the file and restart. "+ex.Message);
        }
        try{backup=Check(data.ReadGlobalData<ModOptions>(BackupKey));}
        catch(Exception ex){
            backupReadOnly=true;
            warn("Could not read the settings backup. Keeping it unchanged. "+ex.Message);
        }
        if(local!=null){
            if(local!=backup)BackUp(local);
            return local;
        }
        // An unreadable file isn't a new install. Never replace it with defaults.
        var options=backup??new ModOptions{PendingBindingHint=!localReadOnly&&!backupReadOnly};
        if(backupReadOnly)localReadOnly=true;
        if(!localReadOnly&&WriteLocal(options,false)&&backup==null)BackUp(options);
        return options;
    }

    private static ModOptions? Check(ModOptions? options)
    {
        if(options is {FormatVersion:not 1})throw new InvalidDataException("Unsupported settings format.");
        if(options?.Bindings!=null){
            options.Bindings=StudyControls.WithFavoriteKey(options,false);
            options.Bindings=StudyControls.WithFavoriteKey(options,true);
        }
        if(options!=null&&!StudyControls.Valid(options.Bindings))throw new InvalidDataException("Invalid study bindings.");
        return options;
    }

    internal bool Save(ModOptions options)
    {
        if(localReadOnly||!WriteLocal(options,true))return false;
        BackUp(options);
        return true;
    }

    private bool WriteLocal(ModOptions options,bool replace)
    {
        string temp=$".config-{Guid.NewGuid():N}.tmp";
        string path=Path.Combine(folder,temp);
        try{
            data.WriteJsonFile(temp,options);
            File.Move(path,Path.Combine(folder,FileName),replace);
            return true;
        }catch(Exception ex){
            warn("Could not save config.json. "+ex.Message);
            try{File.Delete(path);}
            catch(Exception cleanup) when(cleanup is IOException or UnauthorizedAccessException){
                warn("Could not remove "+temp+". "+cleanup.Message);
            }
            return false;
        }
    }

    private void BackUp(ModOptions options)
    {
        if(backupReadOnly)return;
        try{data.WriteGlobalData(BackupKey,options);}
        catch(Exception ex){warn("Keep config.json when upgrading. Settings backup failed. "+ex.Message);}
    }
}
