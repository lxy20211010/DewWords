using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using StardewModdingAPI;
using StardewModdingAPI.Toolkit.Serialization;
using DewWords;

sealed partial class Check
{
    // Match SMAPI serialization. Keep all simulated global data inside the test folder.
    private sealed class TestData : IDataHelper
    {
        private readonly JsonHelper json=new();
        private readonly string folder;
        public TestData(string folder)=>this.folder=folder;
        public int Writes;
        public bool FailBackup,FailLocal;
        public T? ReadJsonFile<T>(string path) where T:class=>
            json.ReadJsonFileIfExists<T>(Path.Combine(folder,path),out var result)?result:null;
        public void WriteJsonFile<T>(string path,T? data) where T:class
        {
            Writes++;
            json.WriteJsonFile(Path.Combine(folder,path),data!);
            if(FailLocal)throw new IOException("Incomplete file");
        }
        public T? ReadGlobalData<T>(string key) where T:class=>ReadJsonFile<T>("global/"+key+".json");
        public void WriteGlobalData<T>(string key,T? data) where T:class
        {
            if(FailBackup)throw new IOException("Cannot write backup");
            WriteJsonFile("global/"+key+".json",data);
        }
        public T? ReadSaveData<T>(string key) where T:class=>throw new NotSupportedException();
        public void WriteSaveData<T>(string key,T? data) where T:class=>throw new NotSupportedException();
    }

    static void UpgradeTests()
    {
        string dir=Path.Combine(Path.GetTempPath(),"DewWords-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir,"global"));
        try{
            var data=new TestData(dir);
            var warnings=new List<string>();
            PlayerSettings Open()=>new(data,dir,warnings.Add);
            string file=Path.Combine(dir,"config.json"),backup=Path.Combine(dir,"global","settings.json");
            var clean=Open().Load();
            CheckThat(clean.UpdateHint&&clean==new ModOptions{PendingBindingHint=true}&&File.Exists(file)&&File.Exists(backup),"fresh install");
            CheckThat(Open().Load().PendingBindingHint,"wait for the first playable day");
            clean.PendingBindingHint=false;
            CheckThat(Open().Save(clean)&&!Open().Load().PendingBindingHint,"binding reminder is shown once");
            const string old=@"{""SpeechVolume"":85,""SpeechRate"":-3,""ReadKey"":""F2"",""PickupNames"":false,""ControllerHoldMs"":300}";
            File.WriteAllText(file,old);
            var store=Open();
            var settings=store.Load();
            CheckThat(settings.UpdateHint&&settings==new ModOptions{SpeechVolume=85,SpeechRate=-3,ReadKey=SButton.F2,PickupNames=false}
                      &&File.ReadAllText(file)==old,"keep old settings and supply missing defaults");
            int before=data.Writes;
            CheckThat(Open().Load()==settings&&data.Writes==before,"unchanged startup made no writes");
            string legacy=@"{""Bindings"":{""Keyboard"":{""Word"":""F""},""Gamepad"":{
                ""Toggle"":""RightStick"",""Word"":""ControllerA"",""Page"":""ControllerY"",""Slow"":""LeftTrigger"",
                ""Translate"":""RightTrigger"",""Previous"":""LeftShoulder"",""Next"":""RightShoulder""}}}";
            File.WriteAllText(file,legacy);
            var migrated=Open().Load();
            CheckThat(File.ReadAllText(file)==legacy&&StudyControls.Valid(migrated.Bindings)&&
                migrated.Bindings.Keyboard.Word==SButton.F&&migrated.Bindings.Gamepad.Word==SButton.ControllerA&&
                StudyControls.Resolve(migrated.Bindings.Keyboard.Favorite,migrated)==StudyAction.Favorite&&
                StudyControls.Resolve(migrated.Bindings.Gamepad.Favorite,migrated)==StudyAction.Favorite,"legacy favorites preserve F and A");
            CheckThat(Open().Save(migrated)&&Open().Load()==migrated,"favorite key migration roundtrip");
            File.WriteAllText(file,old);
            settings.SpeechVolume=0;
            settings.LookupHint=false;
            settings.UpdateHint=false;
            settings.EnglishInChinese=false;
            settings.ReadModTranslations=false;
            settings.MenuKey=SButton.F3;
            StudyControls.Assign(settings,settings.Bindings,true,StudyAction.Toggle,SButton.LeftTrigger,out var pad);
            StudyControls.Assign(settings,pad,false,StudyAction.Page,SButton.R,out var both);
            settings.Bindings=both;
            CheckThat(both.Gamepad.Slow==SButton.RightStick&&both.Keyboard.Page==SButton.R,"custom layout before upgrade");
            CheckThat(store.Save(settings),"save custom preferences");
            File.Delete(file);
            CheckThat(Open().Load()==settings&&data.ReadJsonFile<ModOptions>("config.json")==settings
                      &&warnings.Count==0,"restore after clean replacement");

            string original=File.ReadAllText(backup);
            foreach(string bad in new[]{@"{""Bindings"":{""Keyboard"":{""Toggle"":""MouseLeft""}}}",
                @"{""Bindings"":{""Gamepad"":{""Word"":""ControllerY""}}}","{","null","",@"""invalid""",@"{""FormatVersion"":2}"}){
                File.WriteAllText(file,bad);
                store=Open();
                CheckThat(store.Load()==settings&&!store.Save(clean)&&File.ReadAllText(file)==bad
                          &&File.ReadAllText(backup)==original,"keep bad or newer config");
            }
            File.Delete(file);
            File.WriteAllText(backup,@"{""FormatVersion"":2}");
            store=Open();
            CheckThat(store.Load()==clean&&!store.Save(clean)&&!File.Exists(file),"no reset over inaccessible backup");
            File.WriteAllText(file,old);
            CheckThat(Open().Load().SpeechVolume==85&&File.ReadAllText(backup)==@"{""FormatVersion"":2}","newer backup preserved");
            File.WriteAllText(backup,original);
            store=Open();
            store.Load();
            data.FailLocal=true;
            CheckThat(!store.Save(settings)&&File.ReadAllText(file)==old&&!Directory.EnumerateFiles(dir,"*.tmp").Any(),
                      "failed write left original intact");
            data.FailLocal=false;
            data.FailBackup=true;
            CheckThat(store.Save(settings)&&data.ReadJsonFile<ModOptions>("config.json")==settings,"backup failure after primary save");
            data.FailBackup=false;
            CheckThat(Open().Load()==settings&&data.ReadGlobalData<ModOptions>("settings")==settings,"next launch retries backup");

            const string history=@"{""Day"":111,""Words"":[{""English"":""quail"",""Chinese"":""鹌鹑"",""Male"":false,""Count"":3}],
                ""Lines"":[{""English"":""Good morning."",""Chinese"":""早上好。"",""Male"":true,""Count"":2}]}";
            string key=Gramophone.RecordKey(21,17);
            CheckThat(key=="record-21-17"&&Gramophone.RecordKey(22,17)!=key&&Gramophone.RecordKey(21,18)!=key,"record identity");
            string record=Path.Combine(dir,"global",key+".json");
            File.WriteAllText(record,history);
            File.Delete(file);
            Open().Load();
            var side=data.ReadGlobalData<RecordSide>(key)!;
            CheckThat(File.ReadAllText(record)==history&&side.ValidFor(112)&&!side.ValidFor(113)
                      &&side.Words.Single().Chinese=="鹌鹑"&&side.Lines.Single().Count==2,"pre-upgrade record");
            data.WriteGlobalData(key,side with {FormatVersion=2});
            CheckThat(data.ReadGlobalData<RecordSide>(key) is {FormatVersion:2,Supported:false},"future record format");
            Console.WriteLine("Upgrade OK: SMAPI JSON, defaults, preservation, restore, failures, isolation, legacy records.");
        }finally{Directory.Delete(dir,true);}
    }
}
