using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
class Glyphs{
static void Main(string[] a){
var lib=Assembly.LoadFrom(Path.Combine(a[0],"MonoGame.Framework.dll"));
var lzx=lib.GetType("MonoGame.Framework.Utilities.LzxDecoderStream")!;
Dictionary<string,string> Read(string path){
var keys=new Dictionary<string,string>();
using var f=File.OpenRead(path);var head=new BinaryReader(f);
head.ReadBytes(5);var flags=head.ReadByte();int len=head.ReadInt32(); Stream d=f;
if((flags&128)>0)d=(Stream)Activator.CreateInstance(lzx,f,head.ReadInt32(),len-14)!;
using var r=new BinaryReader(d);
int count=r.Read7BitEncodedInt();for(int i=0;i<count;i++){r.ReadString();r.ReadInt32();}
r.Read7BitEncodedInt();r.Read7BitEncodedInt(); int n=r.ReadInt32();
for(int i=0;i<n;i++){
r.Read7BitEncodedInt();var key=r.ReadString();if(r.Read7BitEncodedInt()==0)continue;
var val=r.ReadString();
if(!string.IsNullOrWhiteSpace(val))keys[key]=val;
}
return keys;
}
var used=new SortedSet<char>("译文翻译暂未找到这段对话的官方中文返回查词上一页下一页按住松开帮助慢读翻页原文鹌鹑蛋能帮我送两个鸡蛋过去吗？我会在中午前给庄稼浇水。切换整段");
const string output="src/extra-glyphs.txt";
if(File.Exists(output))used.UnionWith(File.ReadAllText(output).Where(c=>!char.IsControl(c)));
void Include(string file){
    foreach(var s in Read(file).Values)
        foreach(char ch in s)if(ch>126&&!char.IsControl(ch)&&!char.IsSurrogate(ch))used.Add(ch);
}
Include(Path.Combine(a[0],"Content","Data","ExtraDialogue.zh-CN.xnb"));
foreach(var sub in new[]{@"Characters\Dialogue","Strings"}){
    int num=0;
    foreach(var file in Directory.EnumerateFiles(Path.Combine(a[0],"Content",sub),"*.zh-CN.xnb")){
        if(sub=="Strings"&&Path.GetFileName(file).StartsWith("credits."))continue;
        Include(file);
        num++;
    }
    Console.WriteLine($"{sub} {num} files, {used.Count} glyphs so far");
}
File.WriteAllText(output,new string(used.ToArray()));
}}
