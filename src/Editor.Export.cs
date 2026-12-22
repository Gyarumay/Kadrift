// Kadrift. Copyright (C) 2026 [Gyarumay]
// Свободное ПО: вы можете распространять и изменять его на
// условиях GNU GPL версии 3 или (по вашему выбору) любой более
// поздней. Программа распространяется без каких-либо гарантий.
// Подробности в файле LICENSE.

using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Windows.Input;
using Microsoft.Win32;
using R=System.Windows.Shapes.Rectangle;
using Path=System.IO.Path;
partial class Editor{
 string Crop(Clip c,bool face,int w,int h,string label){
  if(!face&&Fitted(c))return "scale="+w+":"+h+":force_original_aspect_ratio=decrease:force_divisible_by=2,pad="+w+":"+h+":(ow-iw)/2:(oh-ih)/2:black,setsar=1["+label+"]";
  if(KeysOf(c,face).Count>1)return MotionCrop(c,face,w,h,label);
  var r=At(c,face,c.start);
  return "crop=iw*"+F(r.Width)+":ih*"+F(r.Height)+":iw*"+F(r.X)+":ih*"+F(r.Y)+":exact=1,scale="+w+":"+h+",setsar=1["+label+"]";
 }
 string SegmentCommand(string input,double len,string seg,int id=1){
  return "-v error -nostdin "+input+" -/filter_complex filters.txt -map [v] -map [s] -t "+F(len)+" -r "+FPS+" -fps_mode cfr -pix_fmt yuv420p "+CodecArgs(id,FPS)+" -c:a pcm_s16le -ac 2 "+seg;
 }
 string JoinCommand(Project proj,string partial,string af=""){
  string mix="-map 0:a";
  return "-v error -nostdin -f concat -safe 0 -i parts.txt "+mix+" -map 0:v -c:v copy -video_track_timescale "+FPS+af+" -c:a aac -b:a 192k -t "+F(Math.Max(Step,Snap(proj.Total())))+" -movflags +faststart "+Q(partial);
 }
 void RenderFile(Project proj,string dest,Action<string,double> progress,OutputSpec spec,int id){
  var tmp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"Kadrift-"+Guid.NewGuid().ToString("N")));
  string partial=Path.Combine(Path.GetDirectoryName(dest),Guid.NewGuid().ToString("N")+".mp4");
  try{
   int w=proj.W(),h=proj.H();var list=new List<string>();
   foreach(var c in proj.clips){
    int i=list.Count;double before=proj.AtTime(i),len=Math.Max(Step,Snap(before+proj.Span(i))-Snap(before));
    Action<double> notify=v=>progress("Фрагмент "+(i+1)+" из "+proj.clips.Count,(spec!=null&&spec.target>=0?.90:.96)*(before+v*len)/proj.Total());notify(0);
    string input=ClipInput(c,c.start,c.Length());int idx;
    string audio=CrossAudio(proj,i,0,ref input,out idx);
    string video=CrossVideo(proj,i,w,h,tmp.FullName,ref input,ref idx);
    if(VisibleLayers(proj,before,before+len).Any())video=video.Substring(0,video.Length-3)+"[root]"+LayerGraph(proj,ref input,ref idx,before,before+len,w,h,"root",FPS);
    video=video.Substring(0,video.Length-3)+",fps="+FPS+",tpad=stop_mode=clone:stop_duration=0.25[v]";
    string filter=video+";"+audio;
    string seg=list.Count+".mkv";
    File.WriteAllText(Path.Combine(tmp.FullName,"filters.txt"),filter,new System.Text.UTF8Encoding(false));
    Encode(SegmentCommand(input,len,seg,id),tmp.FullName,notify,len);
    list.Add("file '"+seg+"'\nduration "+F(len));
   }
   File.WriteAllLines(Path.Combine(tmp.FullName,"parts.txt"),list);

   var af=Master(spec,tmp.FullName,proj.Total(),progress);
   progress("Сборка MP4",.96);
   Encode(JoinCommand(proj,partial,af),tmp.FullName,v=>progress("Сборка MP4",.96+.04*v),proj.Total());if(cancelRender)throw new OperationCanceledException();
   if(File.Exists(dest))File.Replace(partial,dest,null);else File.Move(partial,dest);
  }finally{if(File.Exists(partial))File.Delete(partial);tmp.Delete(true);}
 }
 volatile bool cancelRender;
 volatile Process encoder;
 string Encode(string args,string dir,Action<double> report,double duration){
  if(cancelRender)throw new OperationCanceledException();
  var pi=new ProcessStartInfo(MediaTools.Find("ffmpeg"),"-progress pipe:1 -nostats "+args){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
  using(var proc=Process.Start(pi)){
   encoder=proc;
   try{
    var err=proc.StandardError.ReadToEndAsync();string line;
    if(cancelRender)proc.Kill();
    while((line=proc.StandardOutput.ReadLine())!=null){
     long us;if(line.StartsWith("out_time_us=")&&long.TryParse(line.Substring(12),out us))report(Clamp(us/1000000.0/duration,0,1));
    }
    proc.WaitForExit();if(cancelRender)throw new OperationCanceledException();
    if(proc.ExitCode!=0)throw new Exception(err.Result);
    return err.Result;
   }finally{encoder=null;}
  }
 }
 async void Export(){
  if(busy||p.clips.Count==0){Info("Добавьте видео на таймлайн");return;}
  Stop();var spec=Options();if(spec==null)return;var d=new SaveFileDialog{FileName=p.kind==0?"Short":"Video",Filter="Видео H.264|*.mp4"};
  if(d.ShowDialog(win)!=true)return;
  string dest=d.FileName;
  if(!dest.EndsWith(".mp4",StringComparison.OrdinalIgnoreCase)){Error("Укажите расширение .mp4");return;}
  if(p.files.Contains(dest,StringComparer.OrdinalIgnoreCase)){Error("Выберите другое имя, чтобы сохранить исходник.");return;}
  busy=true;cancelRender=false;
  var dialog=new Window{Owner=win,Width=480,Height=245,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Title="Kadrift   /   Экспорт",Background=Frost(),Foreground=Brushes.White,ShowInTaskbar=false};
  DarkChrome(dialog);
  var body=new StackPanel{Margin=new Thickness(22)};dialog.Content=body;
  body.Children.Add(new TextBlock{Text=Name(dest),FontWeight=FontWeights.SemiBold,FontSize=17,TextTrimming=TextTrimming.CharacterEllipsis});
  body.Children.Add(new TextBlock{Text=p.W()+" × "+p.H()+"     •     "+FPS+" fps     •     H.264  /  AAC     •     "+TC(p.Total()),Foreground=Ink("#ABABBE"),Margin=new Thickness(0,5,0,17)});
  var msg=new TextBlock{Text="Подготовка…"};body.Children.Add(msg);
  var progress=new ProgressBar{Minimum=0,Maximum=1,Height=7,Margin=new Thickness(0,10,0,15),Foreground=Ink("#52AAFF"),Background=Ink("#373743"),BorderThickness=new Thickness(0)};
  body.Children.Add(progress);
  var cancel=new Button{Style=(Style)win.FindResource(typeof(Button)),Content="Отменить экспорт",HorizontalAlignment=HorizontalAlignment.Right};body.Children.Add(cancel);
  Action abort=()=>{cancelRender=true;cancel.IsEnabled=false;msg.Text="Остановка…";var active=encoder;try{if(active!=null)active.Kill();}catch(Exception failureToLog){Diagnostics.Log(failureToLog);}};
  cancel.Click+=(s,e)=>abort();dialog.Closing+=(s,e)=>{if(busy){e.Cancel=true;abort();}};
  dialog.Show();win.IsEnabled=false;
  string failure=null;bool success=false;
  try{
   var snapshot=js.Deserialize<Project>(State());
   await Task.Run(()=>Render(snapshot,dest,(label,value)=>win.Dispatcher.Invoke(()=>{if(!cancelRender){msg.Text=label+"     "+(int)(100*value)+" %";progress.Value=value;}}),spec));
   success=true;Info("Экспорт завершён   •   "+dest);
  }catch(OperationCanceledException){Info("Экспорт отменён");}catch(Exception e){failure=e.Message;}finally{busy=false;win.IsEnabled=true;dialog.Close();win.Activate();}
  if(failure!=null)Error(failure);else if(!cancelRender&&spec.warning!=null)MessageBox.Show(win,spec.warning,"Kadrift");
   if(success)new Studio(win,dest).ShowDialog();
 }

}
