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

 static Slider Range(Panel panel,string title,double min,double max,double value){
  var label=new TextBlock{Text=title+"  "+value};panel.Children.Add(label);
  var slider=new Slider{Minimum=min,Maximum=max,Value=value,TickFrequency=1,IsSnapToTickEnabled=true,Margin=new Thickness(4,8,4,8)};
  slider.ValueChanged+=(s,e)=>label.Text=title+"  "+slider.Value;
  panel.Children.Add(slider);return slider;
 }
 class PeaksDetector {
  public double threshold,gap,next;
  public bool high;
  public List<double> times=new List<double>();
  public void Feed(double t,double db){
   if(db>=threshold&&!high&&t>=next){times.Add(t);next=t+gap;}
   if(db>=threshold)high=true;
   else if(db<threshold-3)high=false;
  }
 }
 List<double> Scan(Clip c,double threshold,double gap,System.Threading.CancellationToken stop,IProgress<double> progress){
  var peaks=new PeaksDetector{threshold=threshold,gap=gap};
  int count=assets[c.file].tracks;
  string map="-map 0:a:"+Math.Max(0,c.stream);
  if(c.stream<0&&count>1)map="-filter_complex "+Q(string.Concat(Enumerable.Range(0,count).Select(i=>"[0:a:"+i+"]"))+"amix=inputs="+count+"[sum]")+" -map [sum]";
  var pi=new ProcessStartInfo(MediaTools.Find("ffmpeg"),"-v error -nostdin -ss "+F(c.start*Rate(c))+" -t "+F(c.Length()*Rate(c))+" -i "+Q(c.file)+" "+map+" -vn -ac 1 -ar 8000 -f s16le -"){
   UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
  using(var pr=Process.Start(pi))
  using(stop.Register(()=>{try{if(!pr.HasExited)pr.Kill();}catch(Exception e){Diagnostics.Log(e);}})){
   var err=pr.StandardError.ReadToEndAsync();var stream=pr.StandardOutput.BaseStream;
   byte[] buf=new byte[1600];int frame=0;
   while(true){
    stop.ThrowIfCancellationRequested();int n=0,r;
    while(n<buf.Length&&(r=stream.Read(buf,n,buf.Length-n))>0)n+=r;
    if(n<2)break;
    double energy=0;
    for(int i=0;i<n-1;i+=2){double x=BitConverter.ToInt16(buf,i)/32768.0;energy+=x*x;}
    peaks.Feed(frame*.1/Rate(c),10*Math.Log10(1e-12+energy/(n/2)));
    if(++frame%10==0)progress.Report(frame*.1/(c.Length()*Rate(c)));
   }
   pr.WaitForExit();stop.ThrowIfCancellationRequested();
   if(pr.ExitCode!=0)throw new IOException(err.Result);
   return peaks.times;
  }
 }
 void Moments(){
  if(!p.clips.Contains(current)||!assets[current.file].audio){Info("Выберите клип со звуком на V1");return;}
  Stop();StackPanel body;var dialog=Form("Найти моменты",out body);
  var sensitivity=Range(body,"Чувствительность, %",0,100,45);
  var gap=Range(body,"Интервал, с",1,60,5);
  var bar=new ProgressBar{Maximum=1,Height=10};body.Children.Add(bar);
  var cancel=new System.Threading.CancellationTokenSource();bool runningScan=false;
  var start=Command(body,"Анализировать",()=>{});
  Command(body,"Отмена",()=>{if(runningScan)cancel.Cancel();else dialog.Close();});
  dialog.Closing+=(s,e)=>{if(runningScan){cancel.Cancel();e.Cancel=true;}};
  start.Click+=async(s,e)=>{
   runningScan=true;start.IsEnabled=sensitivity.IsEnabled=gap.IsEnabled=false;
   try{
    double db=-6-sensitivity.Value*.4,interval=gap.Value;
    var clip=current.Clone();var progress=new Progress<double>(x=>bar.Value=x);
    var hits=await Task.Run(()=>Scan(clip,db,interval,cancel.Token,progress));
    cancel.Token.ThrowIfCancellationRequested();
    double origin=Start(p.sel);
    var points=hits.Select(t=>Snap(origin+t)).Where(t=>t<origin+p.Span(p.sel)&&!p.marks.Any(m=>Math.Abs(t-m)<Step)).ToList();
    if(points.Count>0){Change();p.marks.AddRange(points);p.marks.Sort();Timeline();Header();}
    Info("Новых маркеров: "+points.Count);
   }catch(OperationCanceledException){Info("Анализ отменён");}
   catch(Exception ex){Diagnostics.Log(ex);Error(ex.Message);}
   finally{runningScan=false;dialog.Close();}
  };
  dialog.ShowDialog();cancel.Dispose();
 }
}
