// Kadrift. Copyright (C) 2026 [Gyarumay]
// Свободное ПО: вы можете распространять и изменять его на
// условиях GNU GPL версии 3 или (по вашему выбору) любой более
// поздней. Программа распространяется без каких-либо гарантий.
// Подробности в файле LICENSE.

using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using Microsoft.Win32;
using Path=System.IO.Path;

partial class Editor {

 static readonly string ProxyDir=Path.Combine(SettingsDir,"Proxy");
 bool useProxy=ReadSetting("useProxy",false);
 readonly System.Threading.SemaphoreSlim proxyGate=new System.Threading.SemaphoreSlim(1);
 readonly HashSet<string> pending=new HashSet<string>();
 int proxyEpoch;
 Process proxyProcess;
 static double FrameRate(string ratio){
  var parts=ratio.Split('/');double a,b;
  if(parts.Length!=2||!double.TryParse(parts[0],out a)||!double.TryParse(parts[1],out b)||b<=0)return 0;
  return a/b;
 }
 static bool Heavy(Asset a){return !a.still&&a.w>0&&(Math.Max(a.w,a.h)>1920||a.fps>=50);}
 static string ProxyFile(string file){
  var info=new FileInfo(file);
  if(!info.Exists)return null;
  var key=info.FullName+"|"+info.Length+"|"+info.LastWriteTimeUtc.Ticks;
  using(var sha=System.Security.Cryptography.SHA256.Create())
   return Path.Combine(ProxyDir,BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(key))).Replace("-","")+".mp4");
 }
 static string ProxyCommand(string file,string target){
  return "-v error -nostdin -i "+Q(file)+" -map 0:v:0 -an -vf "+Q("scale=960:540:force_original_aspect_ratio=decrease:force_divisible_by=2,fps=30")+" -pix_fmt yuv420p -c:v libx264 -preset veryfast -crf 24 -g 15 -threads 3 "+Q(target);
 }
 async void QueueProxy(string file){
  if(!useProxy||!Heavy(assets[file])||pending.Contains(file))return;
  var a=assets[file];int epoch=proxyEpoch;pending.Add(file);
  try{
   string dest=ProxyFile(file);
   if(dest==null){a.proxy=null;a.proxyPic=null;Info("Оригинал недоступен. Верните файл и включите прокси повторно.");return;}
   if(a.proxy==dest&&File.Exists(dest))return;
   a.proxy=null;a.proxyPic=null;
   await proxyGate.WaitAsync();
   try{
    if(!useProxy||epoch!=proxyEpoch)return;
    Directory.CreateDirectory(ProxyDir);
    if(!File.Exists(dest)){
     Info("Создание прокси • "+Name(file));
     string tmp=dest+"."+Guid.NewGuid().ToString("N")+".mp4";
     try{
      var si=new ProcessStartInfo(MediaTools.Find("ffmpeg"),ProxyCommand(file,tmp)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true};
      using(var pr=Process.Start(si)){
       proxyProcess=pr;var log=await pr.StandardError.ReadToEndAsync();await Task.Run(()=>pr.WaitForExit());
       proxyProcess=null;
       if(epoch!=proxyEpoch)return;
       if(pr.ExitCode!=0)throw new IOException(log);
      }
      if(ProxyFile(file)!=dest)return;
      if(!File.Exists(dest))File.Move(tmp,dest);
     }finally{proxyProcess=null;if(File.Exists(tmp))File.Delete(tmp);}
    }
    Asset thumb;
    try{thumb=await Task.Run(()=>Probe(dest));}
    catch(Exception damaged){
     Diagnostics.Log(damaged);
     if(File.Exists(dest)&&File.Exists(file)&&epoch==proxyEpoch)File.Delete(dest);
     throw new IOException("Ошибка чтения кэша. При следующем обращении копия будет создана заново.",damaged);
    }
    if(epoch!=proxyEpoch||!useProxy)return;
    a.proxy=dest;a.proxyPic=thumb.pic;
    Timeline();if(file==loaded&&!running&&!busy)Decode(false);
   }finally{proxyGate.Release();}
  }catch(Exception e){Diagnostics.Log(e);Info("Прокси недоступен • "+e.Message);}
  finally{pending.Remove(file);if(epoch!=proxyEpoch&&useProxy&&p.files.Contains(file))QueueProxy(file);}
 }
 string PreviewInputs(string command){
  if(!useProxy)return command;
  foreach(var item in assets){
   var a=item.Value;if(!Heavy(a)||!command.Contains(Q(item.Key)))continue;
   QueueProxy(item.Key);
   if(a.proxy!=null&&File.Exists(a.proxy)&&File.Exists(item.Key))command=command.Replace(Q(item.Key),Q(a.proxy));
  }
  return command;
 }
 string PreviewMain(string cmd){
  string result=PreviewInputs(cmd);
  B("ProxySettings").Content=result==cmd?"Прокси":"● Прокси";
  return result;
 }
 void ProxySettings(){
  Stop();StackPanel body;var dialog=Form("Настройки превью",out body);
  var check=new CheckBox{Content="Использовать прокси",IsChecked=useProxy,Foreground=Brushes.White};body.Children.Add(check);
  check.Click+=(s,e)=>{
   useProxy=check.IsChecked==true;SaveSetting("useProxy",useProxy);
   if(useProxy)foreach(var f in p.files.ToArray())QueueProxy(f);
   Timeline();if(loaded!=null)Decode(false);
  };
  Command(body,"Очистить кэш прокси",()=>{
   proxyEpoch++;useProxy=false;check.IsChecked=false;SaveSetting("useProxy",false);
   if(proxyProcess!=null&&!proxyProcess.HasExited)proxyProcess.Kill();
   B("ProxySettings").Content="Прокси";
   CancelDecoder();CancelBlend();CancelLayers();
   foreach(var a in assets.Values){a.proxy=null;a.proxyPic=null;}
   if(Directory.Exists(ProxyDir))foreach(var path in Directory.GetFiles(ProxyDir,"*.mp4"))
    if(System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(path),"^[A-F0-9]{64}\\.mp4$"))File.Delete(path);
   Timeline();if(loaded!=null)Decode(false);Info("Кэш очищен, прокси выключены");dialog.Close();
  });
  dialog.ShowDialog();
 }
}
