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

 static readonly string[] EncoderNames={"Авто","Процессор (libx264)","NVENC","AMF","QuickSync"};
 static readonly string[] Codecs={"","libx264","h264_nvenc","h264_amf","h264_qsv"};
 static readonly string SettingsDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Kadrift");
 static string Setting(string key){return Path.Combine(SettingsDir,key+".json");}
 static T ReadSetting<T>(string key,T fallback){
  try{var path=Setting(key);if(File.Exists(path))return new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<T>(File.ReadAllText(path));}
  catch(Exception e){Diagnostics.Log(e);}return fallback;
 }
 static void SaveSetting(string key,object value){
  Directory.CreateDirectory(SettingsDir);
  File.WriteAllText(Setting(key),new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(value));
 }
 static string CodecArgs(int id,int rate){
  if(id<=1)return "-c:v libx264 -preset veryfast -crf 18";
  string preset=id==2?" -preset p5":id==3?" -quality quality":" -preset medium";
  return "-c:v "+Codecs[id]+preset+" -b:v "+(rate==60?"32M":"20M");
 }
 static bool ProbeCodec(int id){
  try{
   var start=new ProcessStartInfo(MediaTools.Find("ffmpeg"),"-v error -nostdin -f lavfi -i color=size=1280x720:rate=30 -frames:v 4 -pix_fmt yuv420p "+CodecArgs(id,30)+" -f null -"){
    UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true};
   using(var pr=Process.Start(start)){
    var log=pr.StandardError.ReadToEndAsync();
    if(!pr.WaitForExit(12000)){pr.Kill();throw new TimeoutException(Codecs[id]);}
    if(pr.ExitCode!=0)throw new Exception(Codecs[id]+" "+log.Result);
    return true;
   }
  }catch(Exception e){Diagnostics.Log(e);return false;}
 }
 readonly object detectionLock=new object();
 Task<int[]> hardware;
 Task<int[]> Detect(bool force=false){
  lock(detectionLock){
   if(hardware==null||force&&hardware.IsCompleted)hardware=Task.Run(()=>Enumerable.Range(2,3).Where(ProbeCodec).ToArray());
   return hardware;
  }
 }
 async void ShowHardware(TextBlock label,bool force){
  label.Text="Проверка H.264…";
  var ids=await Detect(force);
  label.Text="Доступно: CPU "+string.Join(" ",ids.Select(i=>EncoderNames[i]));
 }
 ComboBox EncoderPicker(Panel panel){
  var c=Choices(panel,EncoderNames,Math.Max(0,Math.Min(4,ReadSetting("encoder",0))));
  var line=new DockPanel{Margin=new Thickness(0,0,0,4)};
  var label=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=Brushes.LightSteelBlue,Margin=new Thickness(4),VerticalAlignment=VerticalAlignment.Center};
  var check=Command(line,"Проверить",()=>ShowHardware(label,true));DockPanel.SetDock(check,Dock.Right);
  check.Margin=new Thickness(2);line.Children.Add(label);panel.Children.Add(line);
  ShowHardware(label,false);return c;
 }
 static int PickEncoder(int id,int[] available){
  return id==0?available.DefaultIfEmpty(1).First():available.Contains(id)?id:1;
 }
 void Render(Project proj,string dest,Action<string,double> progress,OutputSpec spec=null){
  if(spec==null){RenderFile(proj,dest,progress,null,1);return;}
  progress("Проверка кодировщика",0);
  int id=spec.codec==1?1:PickEncoder(spec.codec,Detect().GetAwaiter().GetResult());
  if(id==1&&spec.codec>1)spec.warning=EncoderNames[spec.codec]+" недоступен. Использован libx264.";
  try{RenderFile(proj,dest,progress,spec,id);}
  catch(Exception ex){
   if(id==1||cancelRender||ex is OperationCanceledException)throw;
   Diagnostics.Log(ex);spec.warning=EncoderNames[id]+" не завершил экспорт. Использован libx264.";
   progress(spec.warning,0);RenderFile(proj,dest,progress,spec,1);
  }
 }
}
