using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
class Scan{
static void Main(string[] a){
var lib=Assembly.LoadFrom(Path.Combine(a[0],"MonoGame.Framework.dll"));
var lzx=lib.GetType("MonoGame.Framework.Utilities.LzxDecoderStream")!;
var words = new Dictionary<string,int>();
int lines=0,files=0;
foreach(string path in Directory.EnumerateFiles(Path.Combine(a[0],@"Content\Characters\Dialogue"),"*.xnb")){
if(Path.GetFileNameWithoutExtension(path).Contains('.'))continue;
using var f=File.OpenRead(path);var head=new BinaryReader(f);
head.ReadBytes(5);var flags=head.ReadByte();int len=head.ReadInt32(); Stream d=f;
if((flags&128)>0) d=(Stream)Activator.CreateInstance(lzx, f,head.ReadInt32(),len-14)!;
using var r=new BinaryReader(d);
int count=r.Read7BitEncodedInt();for(int i=0;i<count;i++){r.ReadString();r.ReadInt32();}
r.Read7BitEncodedInt();r.Read7BitEncodedInt(); int n=r.ReadInt32();files++;
for(int i=0;i<n;i++){
r.Read7BitEncodedInt();r.ReadString();if(r.Read7BitEncodedInt()==0)continue;
string s=Regex.Replace(r.ReadString(),@"\$\w+|%\w+|#[^#]*?#(?=\d)"," ").Replace('’','\'').ToLowerInvariant();
lines++;
foreach(Match m in Regex.Matches(s,@"[a-z]+(?:['-][a-z]+)*")){string w=m.Value;words[w]=words.GetValueOrDefault(w)+1;}
}}
Console.WriteLine($"{files} files {lines} entries {words.Count} forms {words.Values.Sum()} tokens");
File.WriteAllLines("formcounts.tsv",words.OrderByDescending(p=>p.Value).Select(p=>p.Key+"\t"+p.Value));
}}
