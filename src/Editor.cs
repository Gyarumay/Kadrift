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
 double Aspect{get{return ContextProject.W()/(double)ContextProject.H();}}
 string FormatName{get{return new[]{"9:16","16:9","1:1"}[p.kind];}}
 bool Fitted(Clip c){return c.opt[0]==0&&c.fit;}
 Clip Fresh(string f){
  var a=assets[f];var c=new Clip{file=f,end=a.duration};
  if(p.kind!=0){c.opt[0]=0;c.fit=Math.Abs((double)a.w/a.h-Aspect)>.005;}
  return c;
 }
 readonly string[] transitions={"","fade","fadeblack","fadewhite","wipeleft","wiperight","slideleft","smoothup","circleopen","radial","pixelize","zoomin"};
 readonly string[] titles={"Без перехода","Наплыв","Через чёрный","Через белый","Шторка ←","Шторка →","Сдвиг ←","Вверх ↑","Круг","По часовой","Пиксели","Приближение"};
 readonly string[] modes={"Shorts","Wide"};
 int lastKind=-1;
 bool big,joinLock;
 int JoinIndex{get{if(reviewIndex>=1&&reviewIndex<p.clips.Count)return reviewIndex;return Math.Max(1,Math.Min(p.sel,p.clips.Count-1));}}
 double reviewEnd=-1;int reviewIndex=-1;
 void StudioSetup(){
  for(int n=0;n<modes.Length;n++){
   int k=n;Click(modes[k],()=>SwitchFormat(k));
   Click("Start"+modes[k],()=>{SwitchFormat(k);Choose(false);});
  }
  Click("OpenStart",()=>Open(null));
  Click("BinOnly",()=>Choose(false,true));
  Click("Big",()=>{LeaveFocusView();big=!big;PaneSize();});
  Click("Contain",()=>{if(loaded!=null){Stop();Change();current.opt[0]=0;current.fit=true;Sync();Decode(false);}});
  Click("Cover",()=>{if(loaded!=null){Stop();Change();current.fit=false;Sync();Decode(false);}});
  Click("JoinTab",()=>OpenJoin(JoinIndex));
  Click("Transitions",()=>OpenJoin(JoinIndex));
  Click("LeftJoin",()=>OpenJoin(JoinIndex-1));
  Click("RightJoin",()=>OpenJoin(JoinIndex+1));
  for(int n=0;n<titles.Length;n++){
   int k=n;var btn=new Button{Content=titles[n],Padding=new Thickness(1,4,1,4),Margin=new Thickness(2),FontSize=12,Style=(Style)win.FindResource(typeof(Button))};
   btn.Click+=(s,e)=>SetJoin(k,false);
   W<System.Windows.Controls.Primitives.UniformGrid>("Presets").Children.Add(btn);
  }
  var slider=W<Slider>("LengthJoin");
  slider.PreviewMouseLeftButtonDown+=(s,e)=>{Stop();Change();};
  slider.ValueChanged+=(s,e)=>{
   if(joinLock||p.clips.Count<2)return;
   int i=JoinIndex;Stop();if(!slider.IsMouseCaptureWithin&&!slider.IsMouseOver)Change();
   var c=p.clips[i];c.seconds=Math.Round(slider.Value,2);if(c.transition=="")c.transition="fade";
   Select(i,p.Overlap(i)*.5);
  };
  Click("EveryJoin",()=>{if(p.clips.Count>1)SetJoin(Array.IndexOf(transitions,p.clips[JoinIndex].transition),true);});
  Click("PreviewJoin",()=>{
   if(p.clips.Count<2)return;
   if(reviewEnd>=0&&running){Stop();JoinUI();return;}
   int i=JoinIndex;Seek(Math.Max(0,Start(i)-.25));reviewIndex=i;JoinUI();Toggle(false);reviewEnd=Start(i)+Math.Min(p.Span(i)-Step*.5,p.Overlap(i)+.65);
   B("PreviewJoin").Content="■   Остановить";
  });
 }
 void SwitchFormat(int k){
  if(busy||p.kind==k)return;
  Stop();if(p.files.Count>0||projectPath!=null)Change();
  foreach(var c in p.clips.Concat(new[]{current}).Distinct()){
   if(p.kind==0)c.lastTop=c.opt[0];
   c.opt[0]=k==0?c.lastTop:0;
   if(c.file!=null&&k!=0&&c.game.Count==0&&c.opt[4]==100)c.fit=Math.Abs((double)assets[c.file].w/assets[c.file].h-(k==1?16.0/9:1))>.005;
   if(k==0)c.fit=false;
  }
  p.kind=k;if(p.files.Count==0&&projectPath==null)clean=State();Refresh();if(loaded!=null)Decode(false);
 }
 void PaneSize(){
  RememberMonitor();
  var cols=W<Grid>("Workspace").ColumnDefinitions;
  ShowPane("Source",!big);
  cols[2].MinWidth=big?0:W<Grid>("Workspace").ActualWidth<1160?260:280;cols[2].Width=big?new GridLength(0):new GridLength(p.kind==0?1.55:p.kind==1?.76:1,GridUnitType.Star);
  cols[3].Width=new GridLength(big?0:5);cols[4].Width=new GridLength(1,GridUnitType.Star);
  Shade("SourceSwitch",!big);B("Big").Content=big?"↙":"↗";
 }
 void StudioHeader(){
  if(p.files.Count==0)LeaveFocusView();
  if(lastKind!=p.kind){lastKind=p.kind;PaneSize();}
  W<Border>("Welcome").Visibility=p.files.Count==0?Visibility.Visible:Visibility.Collapsed;
  W<Grid>("Pages").Visibility=p.files.Count==0?Visibility.Hidden:Visibility.Visible;
  for(int i=0;i<modes.Length;i++)Shade(modes[i],p.kind==i);
  Text("Empty",FormatName);B("Game").Content="1  Кадр";
  Shade("Contain",Fitted(current));
  Shade("Cover",!Fitted(current));
  var controls=W<StackPanel>("Controls");
  var show=current.opt[0]>0?Visibility.Visible:Visibility.Collapsed;
  for(int i=0;i<5;i++)controls.Children[i].Visibility=show;
  B("Preset").Visibility=show;
  JoinUI();
 }
 void OpenJoin(int i){
  Stop();selected=null;
  if(i>=1&&i<p.clips.Count)Select(i,p.Overlap(i)*.5);
  Panel("Join");JoinUI();
 }
 void JoinUI(){
  if(joinLock)return;
  joinLock=true;try{
   int i=JoinIndex;bool ok=i<p.clips.Count;
   B("LeftJoin").IsEnabled=i>1;B("RightJoin").IsEnabled=i+1<p.clips.Count;
   Text("JoinInfo",ok?"Стык   "+i+"  →  "+(i+1):"Переходы");
   W<StackPanel>("Choices").Visibility=ok?Visibility.Visible:Visibility.Collapsed;
   if(!ok){Text("JoinFiles","Добавьте на V1 второй клип или разделите видео клавишами Ctrl+B. Затем выберите стык.");return;}
   var c=p.clips[i];
   Text("JoinFiles",Name(p.clips[i-1].file)+"   →   "+Name(c.file));
   W<Slider>("LengthJoin").Value=c.seconds;
   Text("Seconds",c.seconds.ToString("0.00")+" с");
   Text("Actual",c.transition==""?"Мгновенная смена кадра":Math.Round(p.Overlap(i)*FPS)+" кадр.   ·   "+p.Overlap(i).ToString("0.00")+" с на стыке");
   var children=W<System.Windows.Controls.Primitives.UniformGrid>("Presets").Children;
   for(int n=0;n<children.Count;n++)((Button)children[n]).Background=Ink(c.transition==transitions[n]?"#7441BA":"#253959");
  }finally{joinLock=false;}
 }
 void SetJoin(int n,bool all){
  if(p.clips.Count<2||n<0)return;
  Stop();Change();int i=JoinIndex;
  for(int j=1;j<p.clips.Count;j++)if(all||i==j){p.clips[j].transition=transitions[n];p.clips[j].seconds=p.clips[i].seconds;AlignBeat(j);}
  Select(i,p.Overlap(i)*.5);
  Info((all?"Все стыки":"Стык "+i+" → "+(i+1))+"   •   "+titles[n]+"   •   Длина монтажа   "+TC(p.Total()));
 }
 void JoinBadge(int i,double x,double width){
  if(width<15)return;
  double d=p.Overlap(i),size=Math.Min(width,Math.Max(22,d*scale));
  var b=new Button{Content=d==0?"＋":size>108?"◈  "+titles[Array.IndexOf(transitions,p.clips[i].transition)]:"◈",Background=Ink(d==0?"#202836":"#855627"),Foreground=Brushes.White,Style=(Style)win.FindResource(typeof(Button)),Width=size,Height=Math.Min(17,Math.Max(13,rowH*.4)),Padding=new Thickness(0),Margin=new Thickness(0),FontSize=11,ToolTip="Стык "+i+" → "+(i+1)+"    "+titles[Array.IndexOf(transitions,p.clips[i].transition)]+"   "+(d>0?F(d)+" с":"")};
  b.Click+=(s,e)=>OpenJoin(i);Put(lane,b,x+(d==0?-size/2:0),vY+2);
 }
 string MediaInput(string file,double start,double len){
  return (assets[file].still?"-loop 1 -framerate "+FPS:"-ss "+F(start))+" -t "+F(Math.Max(.001,len))+" -i "+Q(file);
 }
 string ShiftGraph(string graph,int count){
  return System.Text.RegularExpressions.Regex.Replace(graph,@"\[([^\]]+)\]",m=>{
   string l=m.Groups[1].Value;int k=l.IndexOf(':');
   if(k>0)return "["+(int.Parse(l.Substring(0,k))+count)+l.Substring(k)+"]";
   return "[outgoing"+l+"]";
  });
 }
 string Scene(Clip c,int w,int h,ref string input,ref int idx,string folder,string tag,double start){
  int top=(int)Math.Round(h*c.opt[0]/200)*2;
  var part=c.Clone();part.start=start;
  string video=Composite(part,w,h,top,ref input,ref idx,folder,tag).Replace("[0:v]","[0:v]"+StretchTime(c)+"fps="+FPS+","+Grade(c,start));
  if(!string.IsNullOrWhiteSpace(c.caption)){
   string png="title"+tag+".png";win.Dispatcher.Invoke(()=>Raster(c,w,h,Path.Combine(folder,png)));
   input+=" -loop 1 -framerate "+FPS+" -i "+png;
   double fade=Math.Min(.28,c.Length()/3);
   string fx="";
   if(c.fade){
    double skip=start-c.start;
    if(skip>0)fx+=",setpts=PTS+"+F(skip)+"/TB";
    fx+=",fade=t=in:st=0:d="+F(fade)+":alpha=1,fade=t=out:st="+F(c.Length()-fade)+":d="+F(fade)+":alpha=1";
    if(skip>0)fx+=",setpts=PTS-STARTPTS";
   }
   video=video.Substring(0,video.Length-3)+"[base];["+idx+":v]format=rgba"+fx+"[text];[base][text]overlay=shortest=1[v]";idx++;
  }
  return video;
 }
 string CrossVideo(Project project,int i,int w,int h,string folder,ref string input,ref int idx){
  var c=project.clips[i];double d=project.Overlap(i);
  string video=Scene(c,w,h,ref input,ref idx,folder,"A",c.start);
  if(d==0)return video;
  var prev=project.clips[i-1];double start=prev.end-d;
  string tail=ClipInput(prev,start,d);int k=1;
  string other=Scene(prev,w,h,ref tail,ref k,folder,"B",start);
  string norm="fps="+FPS+",format=yuv444p,setsar=1,settb=AVTB,setpts=PTS-STARTPTS";
  video=video.Substring(0,video.Length-3)+","+norm+"[newScene];"+ShiftGraph(other,idx)+";[outgoingv]"+norm+",tpad=stop_mode=clone:stop_duration=0.15[oldScene];[oldScene][newScene]xfade=transition="+c.transition+":duration="+F(d)+":offset=0,format=yuv420p[v]";
  idx+=k;input+=" "+tail;return video;
 }
 string CrossAudio(Project project,int i,double skip,ref string input,out int idx){
  var c=project.clips[i];double d=project.Overlap(i),before=project.AtTime(i);
  string graph=SoundGraph(project,c,ref input,out idx,c.start+skip,before+skip,false);
  if(d<=skip+.00001)return graph;
  var prev=project.clips[i-1];double at=prev.end-d;
  string tail=ClipInput(prev,at,d);int k;
  string other=SoundGraph(project,prev,ref tail,out k,at,before,false);
  double remaining=d-skip;
  string pair=graph.Substring(0,graph.Length-3)+"[soundNext];"+ShiftGraph(other,idx)+";[outgoings]atrim=start="+F(skip)+":end="+F(d)+",asetpts=PTS-STARTPTS[soundPrev];[soundPrev][soundNext]acrossfade=ns="+Math.Max(1,(int)Math.Round(remaining*48000))+"[s]";
  input+=" "+tail;idx+=k;return pair;
 }


 int FPS{get{return ContextProject.fps==60?60:30;}}
 double Step{get{return 1.0/FPS;}}
 Layer selected,dragLayer,baseline;
 int trimLayer;
 double dragFrom;
 double vY;
 double timelineHeight;
 int layerToken;
 Process overlayProcess;
 double Snap(double t){return Math.Round(t*FPS)/FPS;}
 void CancelLayers(){
  layerToken++;var old=overlayProcess;overlayProcess=null;
  if(old!=null)try{if(!old.HasExited)old.Kill();}catch(Exception failureToLog){Diagnostics.Log(failureToLog);}
 }
 IEnumerable<Layer> VisibleLayers(Project project,double from,double until){
  return project.layers.Where(l=>l.start<until&&l.End()>from).OrderBy(l=>l.track);
 }
 string LayerGraph(Project project,ref string input,ref int idx,double from,double until,int w,int h,string sourceName,int fps){
  string graph="",last=sourceName;
  foreach(var l in VisibleLayers(project,from,until)){
   var asset=assets[l.file];double offset=l.offset+Math.Max(0,from-l.start),wait=Math.Max(0,l.start-from),end=Math.Min(until,l.End())-from;
   string id="ins"+idx;int ww=Math.Max(2,(int)Math.Round(w*l.width/200)*2);
   input+=(asset.still?" -loop 1 -framerate "+fps:" -ss "+F(offset))+" -t "+F(Math.Max(.01,end-wait))+" -i "+Q(l.file);
   graph+=";["+idx+":v:0]fps="+fps+",scale="+ww+":-2,setsar=1,format=rgba,colorchannelmixer=aa="+F(l.opacity*.01)+",setpts=PTS-STARTPTS+"+F(wait)+"/TB["+id+"]";
   graph+=";["+last+"]["+id+"]overlay=x="+F(l.x*.01*w)+"-w/2:y="+F(l.y*.01*h)+"-h/2:format=auto:eof_action=repeat:enable='gte(t,"+F(wait)+")*lt(t,"+F(end)+")'["+id+"o]";
   last=id+"o";idx++;
  }
  return graph+";["+last+"]null[v]";
 }
 async void ShowLayers(bool play){
  CancelLayers();int token=layerToken;
  var image=W<Image>("Inserts");image.Source=null;
  if(srcMode||loaded==null||p.layers.Count==0)return;
  double from=pos,until=play?Math.Min(p.Total(),pos+current.end-srcTime):pos+.08;
  if(!VisibleLayers(p,from,play?until:from+.00001).Any())return;
  if(!play){await Task.Delay(65);if(token!=layerToken)return;}
  int fps=FPS,w=p.kind==1?640:360,h=p.kind==0?640:360,index=1;
  string input="-f lavfi -i "+Q("color=black@0:s="+w+"x"+h+":r="+fps+",format=rgba");
  string graph="[0:v]null[root]"+LayerGraph(p,ref input,ref index,from,until,w,h,"root",fps);
  string cmd="-v error -nostdin "+input+" -filter_complex "+Q(graph)+" -map [v] -an "+(play?"-t "+F(until-from):"-frames:v 1")+" -pix_fmt bgra -f rawvideo -";
  try{
   var pi=new ProcessStartInfo(MediaTools.Find("ffmpeg"),PreviewInputs(cmd)){CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true};
   using(var pr=Process.Start(pi)){
    overlayProcess=pr;var err=pr.StandardError.ReadToEndAsync();var pipe=pr.StandardOutput.BaseStream;
    var buffer=new byte[w*h*4];int frame=0;var bmp=new WriteableBitmap(w,h,96,96,PixelFormats.Bgra32,null);
    while(token==layerToken){
     bool more=await Task.Run(()=>{int i=0;while(i<buffer.Length){int n=pipe.Read(buffer,i,buffer.Length-i);if(n==0)return false;i+=n;}return true;});
     if(token!=layerToken)return;
     if(!more){if(frame==0)Info("Вставка   •   "+await err);break;}
     if(play){
      while(!watch.IsRunning&&token==layerToken&&running)await Task.Delay(8);
      int delay=(int)(frame*1000.0/fps-watch.Elapsed.TotalMilliseconds);if(delay>0)await Task.Delay(delay);
      if(token!=layerToken)return;
     }
     bmp.WritePixels(new Int32Rect(0,0,w,h),buffer,w*4,0);image.Source=bmp;frame++;if(!play)break;
    }
    if(token==layerToken)overlayProcess=null;
   }
  }catch(Exception e){Diagnostics.Log(e);if(token==layerToken)Info("Вставка   •   "+e.Message);}
 }
 Process blendProcess;TaskCompletionSource<bool> blendReady;
 void CancelBlend(){
  W<Image>("BlendPreview").Source=null;
  if(blendReady!=null)blendReady.TrySetResult(false);blendReady=null;var old=blendProcess;blendProcess=null;
  if(old!=null)try{if(!old.HasExited)old.Kill();}catch(Exception failureToLog){Diagnostics.Log(failureToLog);}
 }
 async void ShowBlend(bool play){
  int token=generation,junction=p.sel;double d=p.Overlap(junction),skip=Math.Max(0,srcTime-current.start);
  if(srcMode||loaded==null||skip>=d||d<=0)return;
  if(!play){await Task.Delay(70);if(token!=generation)return;}
  int fps=FPS,w=p.kind==1?640:360,h=p.kind==0?640:360,idx=1;
  string dir=Path.Combine(Path.GetTempPath(),"Kadrift-join-"+Guid.NewGuid().ToString("N"));
  var image=W<Image>("BlendPreview");var ready=blendReady=new TaskCompletionSource<bool>();
  try{
   Directory.CreateDirectory(dir);
   string input=ClipInput(current,current.start,d+.12);
   string graph=CrossVideo(p,junction,w,h,dir,ref input,ref idx);
   File.WriteAllText(Path.Combine(dir,"join.txt"),graph,new System.Text.UTF8Encoding(false));
   string cmd="-v error -nostdin "+input+" -/filter_complex join.txt -map [v] -an -ss "+F(skip)+(play?" -t "+F(d-skip):" -frames:v 1")+" -pix_fmt bgra -f rawvideo -";
  var pi=new ProcessStartInfo(MediaTools.Find("ffmpeg"),PreviewInputs(cmd)){WorkingDirectory=dir,CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true};
  try{
   using(var pr=Process.Start(pi)){
    blendProcess=pr;var err=pr.StandardError.ReadToEndAsync();var pipe=pr.StandardOutput.BaseStream;
    var buffer=new byte[w*h*4];int frame=0;var bmp=new WriteableBitmap(w,h,96,96,PixelFormats.Bgra32,null);
    while(token==generation){
     bool more=await Task.Run(()=>{int i=0;while(i<buffer.Length){int n=pipe.Read(buffer,i,buffer.Length-i);if(n==0)return false;i+=n;}return true;});
     if(token!=generation)return;
     ready.TrySetResult(true);if(!more){if(frame==0)Info("Переход   •   "+await err);break;}
     if(play){
      while(!watch.IsRunning&&token==generation&&running)await Task.Delay(8);
      int delay=(int)(frame*1000.0/fps-watch.Elapsed.TotalMilliseconds);if(delay>0)await Task.Delay(delay);
      if(token!=generation)return;
     }
     if(srcMode||srcTime-current.start>=d){try{pr.Kill();}catch(Exception failureToLog){Diagnostics.Log(failureToLog);}return;}
     bmp.WritePixels(new Int32Rect(0,0,w,h),buffer,w*4,0);image.Source=bmp;frame++;if(!play)break;
    }
    if(token==generation)blendProcess=null;
   }
  }catch(Exception e){Diagnostics.Log(e);if(token==generation)Info("Переход   •   "+e.Message);}

  }catch(Exception e){Diagnostics.Log(e);if(token==generation)Info("Переход   •   "+e.Message);}
  finally{ready.TrySetResult(false);try{Directory.Delete(dir,true);}catch(Exception failureToLog){Diagnostics.Log(failureToLog);}}
 }
 void OverlaySettings(){
  if(selected!=null&&!p.layers.Contains(selected))selected=null;
  W<StackPanel>("InsertSettings").Visibility=selected==null?Visibility.Collapsed:Visibility.Visible;
  if(selected!=null)Text("InsertTitle","V"+(selected.track+2)+"   /   "+Name(selected.file));
  UpdateFx();
 }
 void Pick(Layer l){
  selected=l;OverlaySettings();Panel("Frame");Timeline();
  Info("Тяните вставку по таймлайну или за её края. Положение и размер — во вкладке «Кадр». Delete удаляет вставку.");
 }
 async void AddOverlay(string file,bool ae=false,double at=-1,double duration=0){
  if(busy)return;if(p.clips.Count==0){Info("Поместите основное видео на V1");return;}Stop();
  if(file==null){
   var dialog=new OpenFileDialog{Filter="Видео или изображение|*.mp4;*.mov;*.mkv;*.webm;*.avi;*.m4v;*.png;*.jpg;*.jpeg;*.bmp;*.webp"};
   if(dialog.ShowDialog(win)!=true)return;file=dialog.FileName;
  }
  try{
   busy=true;await LoadAsset(file);var asset=assets[file];
   if(asset.w==0)throw new Exception("Выберите изображение или видео");
   double start=Clamp(at<0?pos:at,0,Math.Max(0,p.Total()-Step));
   double len=Math.Min(duration>0?Math.Min(asset.duration,duration):asset.duration,p.Total()-start);
   int track=0;
   while(track<p.rows&&p.layers.Any(l=>l.track==track&&l.start<start+len&&l.End()>start))track++;
   if(ae&&p.layers.Count>0)track=Math.Max(track,p.layers.Max(x=>x.track)+1);
   if(track>=6)throw new Exception("Нет свободной дорожки в этой точке. Сдвиньте или укоротите вставку.");
   Change();p.rows=Math.Max(track+1,p.rows);if(!p.files.Contains(file))p.files.Add(file);
   var layer=new Layer{file=file,start=start,duration=len,track=track,width=ae?100:85};p.layers.Add(layer);Bin();Seek(start);Pick(layer);
  }catch(Exception ex){Error(ex.Message);}finally{busy=false;}
 }
 void Ripple(){
  if(loaded==null||current.Length()<Step)return;
  Stop();var insert=current.Clone();insert.transition="";Change();double t=Snap(pos);int i=0;
  while(i<p.clips.Count&&Start(i+1)<=t+Step*.49)i++;
  if(i<p.clips.Count&&t-Start(i)>Step*.49){
   var left=p.clips[i];var right=left.Clone();right.transition="";right.start=left.end=left.start+t-Start(i);p.clips.Insert(++i,right);
  }
  double point=Start(i);
  foreach(var l in p.layers.ToArray()){
   if(l.start>=point)l.start+=insert.Length();
   else if(l.End()>point){var r=l.Copy();r.start=point+insert.Length();r.duration=l.End()-point;if(!assets[l.file].still)r.offset+=point-l.start;l.duration=point-l.start;p.layers.Add(r);}
  }
  p.clips.Insert(i,insert);selected=null;Select(i,0);Info("Вставлено на V1 со сдвигом правой части");
 }
 void LayerTimeline(double width){
  for(int n=0;n<p.rows;n++){
   int track=p.rows-1-n;var labels=W<Canvas>("Labels");double y=25+n*rowH;
   Block(lane,0,y,width,rowH-2,"#191D26");
   Block(labels,8,y+rowH/2-10,25,20,"#604681");
   Label(labels,"V"+(track+2),14,y+rowH/2-8,"#FFFFFF",25);Label(labels,"Вставки",41,y+rowH/2-8,"#C0C9D8",70);

  }
  foreach(var item in p.layers){
   var l=item;double y=25+(p.rows-1-l.track)*rowH,x=scale*l.start,w=Math.Max(3,l.duration*scale);
   var bar=Block(lane,x,y+1,w-1,rowH-4,l==selected?"#A14087":"#692E66");bar.Stroke=Ink(l==selected?"#F1CAFF":"#9871BE");bar.StrokeThickness=l==selected?2:1;
   if(w>16)Label(lane,Name(l.file),x+6,y+rowH/2-9,"#FFFFFF",w-12);
   bar.ToolTip=Name(l.file)+"   /   "+TC(l.duration);bar.Cursor=Cursors.SizeAll;
   bar.ContextMenu=MediaMenu(()=>{selected=l;ReplaceMedia(null);},()=>{selected=l;RemoveLayer();});
   bar.MouseLeftButtonDown+=(s,e)=>{
    e.Handled=true;var pt=e.GetPosition(lane);Stop();dragFrom=pt.X;trimLayer=pt.X-x<7?-1:x+w-pt.X<7?1:0;baseline=l.Copy();
    Seek(Clamp(pt.X/scale,l.start,l.End()-.001));Pick(l);dragLayer=l;lane.CaptureMouse();
   };
  }
 }
 void SlideLayer(Point pt){
  var l=dragLayer;var b=baseline;double delta=Snap((pt.X-dragFrom)/scale);
  int tr=b.track;double start=b.start,len=b.duration,skip=b.offset;
  if(trimLayer==0){
   start=Clamp(b.start+delta,0,Math.Max(0,p.Total()-len));tr=(int)Clamp(p.rows-1-Math.Floor((pt.Y-25)/rowH),0,p.rows-1);
  }else if(trimLayer<0){
   delta=Clamp(delta,-Math.Min(b.start,assets[l.file].still?b.start:b.offset),b.duration-Step);
   start+=delta;len-=delta;if(!assets[l.file].still)skip+=delta;
  }else len=Clamp(b.duration+delta,Step,Math.Min(p.Total()-start,assets[l.file].still?p.Total():assets[l.file].duration-skip));
  if(trimLayer==0){
   double near=SnapNear(start,l);if(near==start)near=SnapNear(start+len,l)-len;
   start=Clamp(near,0,Math.Max(0,p.Total()-len));
  }
  if(p.layers.Any(r=>r!=l&&r.track==tr&&r.start<start+len-.0001&&r.End()>start+.0001))return;
  if(!changedLayer){Change();changedLayer=true;}
  l.start=start;l.duration=len;l.track=tr;l.offset=skip;Timeline();ShowLayers(false);Header();
 }
 bool changedLayer;
 void RemoveLayer(){
  if(selected==null)return;Stop();Change();p.layers.Remove(selected);selected=null;Refresh();ShowLayers(false);
 }
 void ExpandTimeline(){
  var grid=(Grid)win.Content;var row=grid.RowDefinitions[3];
  if(timelineHeight==0){timelineHeight=row.ActualHeight;row.Height=new GridLength(Math.Max(210,grid.ActualHeight-386));B("Expand").Content="\uE73F";}
  else{row.Height=new GridLength(timelineHeight);timelineHeight=0;B("Expand").Content="\uE740";}
 }
 void Extras(){
  Click("Fps",()=>{Stop();Change();p.fps=FPS==60?30:60;Bin();Refresh();if(loaded!=null)Decode(false);});
  Click("Expand",ExpandTimeline);Click("Layer",()=>AddOverlay(null));Click("Ripple",Ripple);
  Click("AddTrack",()=>{if(p.rows<6){Change();p.rows++;Timeline();Header();}else Info("Доступны шесть дорожек для вставок");});
  Click("LessTrack",()=>{if(p.rows>1&&!p.layers.Any(l=>l.track==p.rows-1)){Change();p.rows--;Timeline();Header();}else Info("Можно убрать только пустую верхнюю дорожку");});
  Click("RemoveLayer",RemoveLayer);
  Click("ExitLayer",()=>{selected=null;OverlaySettings();Timeline();});
  Adjust("InsertParams","Размер, %",5,210,1,()=>selected==null?100:selected.width,v=>{if(selected!=null){selected.width=v;ShowLayers(false);}});
  Adjust("InsertParams","Центр X",0,100,1,()=>selected==null?50:selected.x,v=>{if(selected!=null){selected.x=v;ShowLayers(false);}});
  Adjust("InsertParams","Центр Y",0,100,1,()=>selected==null?50:selected.y,v=>{if(selected!=null){selected.y=v;ShowLayers(false);}});
  Adjust("InsertParams","Видимость",0,100,1,()=>selected==null?100:selected.opacity,v=>{if(selected!=null){selected.opacity=v;ShowLayers(false);}});
  Adjust("InsertParams","Звук, %",0,150,1,()=>selected==null?0:selected.gain,v=>{if(selected!=null)selected.gain=v;});
  var view=W<Grid>("Portrait");Point startPoint=new Point();double originalX=0,originalY=0;
  view.PreviewMouseLeftButtonDown+=(s,e)=>{
   if(selected==null||pos<selected.start||pos>=selected.End())return;
   var pt=e.GetPosition(view);double ww=selected.width*view.Width/100,hh=ww*assets[selected.file].h/assets[selected.file].w;
   if(Math.Abs(pt.X-view.Width*selected.x/100)>ww/2||Math.Abs(pt.Y-view.Height*selected.y/100)>hh/2)return;
   e.Handled=true;Stop();Change();startPoint=pt;originalX=selected.x;originalY=selected.y;view.CaptureMouse();
  };
  view.PreviewMouseMove+=(s,e)=>{if(!view.IsMouseCaptured||selected==null)return;var d=e.GetPosition(view)-startPoint;
   selected.x=Clamp(originalX+100*d.X/view.Width,0,100);selected.y=Clamp(originalY+100*d.Y/view.Height,0,100);
   var frame=W<Border>("LayerGuide");frame.Visibility=Visibility.Visible;frame.Width=selected.width*view.Width/100;frame.Height=frame.Width*assets[selected.file].h/assets[selected.file].w;
   frame.Margin=new Thickness(selected.x*view.Width/100-frame.Width/2,selected.y*view.Height/100-frame.Height/2,0,0);OverlaySettings();e.Handled=true;};
  view.PreviewMouseLeftButtonUp+=(s,e)=>{if(view.IsMouseCaptured){view.ReleaseMouseCapture();W<Border>("LayerGuide").Visibility=Visibility.Collapsed;ShowLayers(false);Header();e.Handled=true;}};
  view.PreviewMouseWheel+=(s,e)=>{if(selected==null||pos<selected.start||pos>=selected.End())return;Stop();Change();selected.width=Clamp(selected.width*(e.Delta>0?1.08:.92593),5,210);OverlaySettings();ShowLayers(false);Header();e.Handled=true;};
  CutoutUI();BridgeUI();
 }
 bool pickColor,polygon;
 bool Keyed(Clip c){return c.opt[0]>0&&(c.cut==1||c.cut==2&&c.mask.Count>=6);}
 Geometry Shape(Clip c,double w,double h){
  var g=new StreamGeometry();using(var ctx=g.Open()){
   ctx.BeginFigure(new Point(c.mask[0]*w,c.mask[1]*h),true,true);
   for(int i=2;i<c.mask.Count;i+=2)ctx.LineTo(new Point(c.mask[i]*w,c.mask[i+1]*h),true,false);
  }g.Freeze();return g;
 }
 void WriteMask(Clip c,int w,int h,string file){
  var visual=new DrawingVisual();
  using(var dc=visual.RenderOpen()){dc.DrawRectangle(Brushes.Black,null,new Rect(0,0,w,h));dc.DrawGeometry(Brushes.White,null,Shape(c,w,h));}
  var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bmp.Render(visual);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var stream=File.Create(file))enc.Save(stream);
 }
 void ApplyMatte(){
  var top=W<R>("Top");var display=W<Grid>("Portrait");top.OpacityMask=null;top.Clip=null;
  if(!Keyed(current))return;
  if(current.cut==2){top.Clip=Shape(current,display.Width,top.Height);return;}
  if(screen==null)return;
  var r=Box(current,true);
  int x=(int)(r.Left*screen.PixelWidth),y=(int)(r.Top*screen.PixelHeight),w=Math.Max(1,(int)(r.Width*screen.PixelWidth)),h=Math.Max(1,(int)(r.Height*screen.PixelHeight));
  int key=current.keyRGB;int red=(key>>16)&255,green=(key>>8)&255,blue=key&255;
  var pixels=new byte[w*h*4];screen.CopyPixels(new Int32Rect(x,y,w,h),pixels,4*w,0);
  double limit=441.67*current.tolerance/100,soft=Math.Max(.001,441.67*current.feather/100);
  for(int i=0;i<pixels.Length;i+=4){
   int b=pixels[i]-blue,g=pixels[i+1]-green,a=pixels[i+2]-red;
   pixels[i+3]=(byte)Clamp(255*(Math.Sqrt(b*b+g*g+a*a)-limit)/soft,0,255);
  }
  top.OpacityMask=new ImageBrush(BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,w*4)){Stretch=Stretch.Fill};
 }
 void MarkShape(Canvas overlay,double w,double h){
  if(current.cut!=2||current.mask.Count==0)return;
  Rect r=Box(current,true);var path=new System.Windows.Shapes.Polyline{Stroke=Ink("#FFCA69"),StrokeThickness=2};
  for(int i=0;i<current.mask.Count;i+=2){
   double x=w*(r.X+current.mask[i]*r.Width),y=h*(r.Y+current.mask[i+1]*r.Height);
   path.Points.Add(new Point(x,y));Block(overlay,x-3,y-3,6,6,"#FFFEDD");
  }
  if(current.mask.Count>=6)path.Points.Add(path.Points[0]);overlay.Children.Add(path);
 }
 void CutoutUI(){
  Click("Green",()=>{if(loaded==null)return;Stop();Change();FocusLayer(true);polygon=pickColor=false;current.cut=1;current.keyRGB=0x00FF00;Sync();});
  Click("Eye",()=>{if(loaded==null)return;Stop();FocusLayer(true);polygon=false;pickColor=true;Info("Щёлкните по цвету фона в исходнике. Esc — отмена.");});
  Click("Outline",()=>{if(loaded==null)return;Stop();Change();FocusLayer(true);pickColor=false;polygon=true;current.cut=2;current.mask.Clear();Sync();Info("Ставьте точки вокруг модели в зелёной рамке. Правая кнопка завершает маску.");});
  Click("EndMask",FinishShape);
  Click("PointUndo",()=>{if(current.mask.Count>=2){Stop();Change();current.mask.RemoveRange(current.mask.Count-2,2);polygon=true;current.cut=2;Sync();}});
  Click("NoCut",()=>{Change();polygon=pickColor=false;current.cut=0;Sync();});
  var sb=W<Grid>("SourceBox");
  sb.PreviewMouseLeftButtonDown+=(s,e)=>{
   if(!polygon&&!pickColor||loaded==null)return;
   e.Handled=true;var pt=e.GetPosition(sb);
   if(pickColor){
    if(screen==null)return;
    var px=new byte[4];int x=(int)Clamp(pt.X/sb.Width*screen.PixelWidth,0,screen.PixelWidth-1),y=(int)Clamp(pt.Y/sb.Height*screen.PixelHeight,0,screen.PixelHeight-1);
    screen.CopyPixels(new Int32Rect(x,y,1,1),px,4,0);Change();current.keyRGB=px[2]*65536+px[1]*256+px[0];current.cut=1;pickColor=false;Sync();Info("Цвет выбран. Настройте допуск и мягкость в FX.");return;
   }
   var rect=Pixels(sb,true);if(!rect.Contains(pt)){Info("Точки маски должны быть внутри зелёной рамки");return;}
   if(e.ClickCount==2){FinishShape();return;}
   current.mask.Add((pt.X-rect.Left)/rect.Width);current.mask.Add((pt.Y-rect.Top)/rect.Height);Sync();
  };
  sb.PreviewMouseRightButtonDown+=(s,e)=>{if(polygon||pickColor){FinishShape();e.Handled=true;}};
  Adjust("KeyParams","Допуск, %",1,65,1,()=>current.tolerance,x=>{current.tolerance=x;ApplyMatte();});
  Adjust("KeyParams","Мягкость",0,35,1,()=>current.feather,x=>{current.feather=x;ApplyMatte();});
  refreshFx.Add(()=>{Text("CutLabel",current.cut==1?"Хромакей   #"+current.keyRGB.ToString("X6"):current.cut==2?"Контур   •   точек "+current.mask.Count/2:"Вырезать фон модели");});
  Switch("Film","Кино",()=>current.sepia,b=>current.sepia=b,true);
  Switch("Invert","Негатив",()=>current.negative,b=>current.negative=b,true);
  Switch("Edges","Контур",()=>current.edges,b=>current.edges=b,true);
  Switch("Pixel","Мозаика",()=>current.pixel,b=>current.pixel=b,true);
  Switch("Glow","Шлейф",()=>current.trail,b=>current.trail=b,true);
  Switch("Grain","Зерно",()=>current.grain,b=>current.grain=b,true);
  Adjust("FxPanel","Теплота",-100,100,1,()=>current.warm,x=>current.warm=x);
 }
 void FinishShape(){
  if(polygon&&current.mask.Count<6){current.cut=0;Info("Для маски нужны хотя бы три точки");}else Info("Редактирование маски завершено");
  polygon=pickColor=false;Sync();
 }
 string Composite(Clip c,int w,int h,int top,ref string input,ref int idx,string folder,string tag){
  if(!Keyed(c))return top==0?"[0:v]"+Crop(c,false,w,h,"v"):"[0:v]split[u][l];[u]"+Crop(c,true,w,top,"a")+";[l]"+Crop(c,false,w,h-top,"b")+";[a][b]vstack[v]";
  string graph="[0:v]split[u][l];[u]"+Crop(c,true,w,top,"a")+";[l]"+Crop(c,false,w,h,"b");
  if(c.cut==1)graph+=";[a]format=rgba,colorkey=0x"+c.keyRGB.ToString("X6")+":"+F(c.tolerance/100)+":"+F(c.feather/100)+"[matte]";
  else{
   win.Dispatcher.Invoke(()=>WriteMask(c,w,top,Path.Combine(folder,"mask"+tag+".png")));
   input+=" -loop 1 -framerate "+FPS+" -i mask"+tag+".png";graph+=";["+idx+":v]format=gray[mask];[a][mask]alphamerge[matte]";idx++;
  }
  return graph+";[b][matte]overlay=shortest=1:x=0:y=0[v]";
 }
 string lastAE;
 double aePos,aeLength;
 string LocateAE(){
  var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Adobe");
  if(Directory.Exists(path))foreach(var dir in Directory.GetDirectories(path,"Adobe After Effects*").OrderByDescending(z=>z)){
   var exe=Path.Combine(dir,"Support Files","AfterFX.exe");if(File.Exists(exe))return exe;
  }
  return null;
 }
 string AEscript(string path){
  using(var reader=new StreamReader(typeof(Editor).Assembly.GetManifestResourceStream("bridge.jsx"))){
   return reader.ReadToEnd().Replace("__FPS__",FPS.ToString()).Replace("__SOURCE__",js.Serialize(path.Replace('\\','/')));
  }
 }
 async void SendAE(){
  if(loaded==null||busy||!p.clips.Contains(current)){Info("Выберите клип V1 на таймлайне");return;}
  Stop();var exe=LocateAE();
  if(exe==null){var d=new OpenFileDialog{Title="Укажите AfterFX.exe",Filter="After Effects|AfterFX.exe"};if(d.ShowDialog(win)!=true)return;exe=d.FileName;}
  var job=new Project{fps=FPS,width=p.width,kind=p.kind};var clip=current.Clone();clip.muted=true;job.clips.Add(clip);
  string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),"Kadrift AE",DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
  string file=Path.Combine(dir,"Kadrift.mp4"),script=Path.Combine(dir,"Kadrift.jsx");
  string failure=null;
  var dialog=new Window{Owner=win,Title="Kadrift   /   After Effects",Width=470,Height=152,Background=Ink("#20172F"),Foreground=Brushes.White,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner};
  var body=new StackPanel{Margin=new Thickness(16)};dialog.Content=body;
  var label=new TextBlock{Text="Подготовка видео…",Margin=new Thickness(0,0,0,12)};body.Children.Add(label);
  var cancel=new Button{Content="Отменить передачу",Style=(Style)win.FindResource(typeof(Button))};body.Children.Add(cancel);
  Action abort=()=>{cancelRender=true;try{if(encoder!=null)encoder.Kill();}catch(Exception failureToLog){Diagnostics.Log(failureToLog);}};
  cancel.Click+=(s,e)=>abort();dialog.Closing+=(s,e)=>{if(busy){e.Cancel=true;abort();}};
  busy=true;cancelRender=false;dialog.Show();win.IsEnabled=false;
  try{
   Directory.CreateDirectory(dir);
   await Task.Run(()=>Render(job,file,(msg,v)=>win.Dispatcher.Invoke(()=>label.Text=msg+"    "+(int)(100*v)+" %")));
   if(cancelRender)return;
   File.WriteAllText(script,AEscript(file),new System.Text.UTF8Encoding(true));
   lastAE=dir;aePos=Start(p.sel);aeLength=current.Length();
   Process.Start(new ProcessStartInfo(exe,"-r "+Q(script)){UseShellExecute=false});
   Info("В AE настройте эффект и выполните рендер. Затем нажмите «Из AE».   "+dir);
  }catch(OperationCanceledException){Info("Передача отменена");}catch(Exception e){failure=e.Message;}finally{busy=false;win.IsEnabled=true;dialog.Close();}
  if(failure!=null)Error(failure);
 }
 void BridgeUI(){
  Click("AE",SendAE);
  Click("ReturnAE",()=>{
   if(!p.clips.Contains(current)){Info("Выберите клип V1 для возврата рендера");return;}
   var d=new OpenFileDialog{Title="Рендер композиции After Effects",Filter="Видео|*.avi;*.mp4;*.mov;*.webm;*.mkv;*.m4v"};
   if(lastAE!=null)d.InitialDirectory=lastAE;
   if(d.ShowDialog(win)!=true)return;
   bool same=lastAE!=null&&Path.GetDirectoryName(d.FileName)==lastAE&&Math.Abs(Start(p.sel)-aePos)<.001;
   AddOverlay(d.FileName,true,Start(p.sel),same?aeLength:current.Length());
  });
 }

 Window win;
 Project p=new Project{fps=60,kind=1};
 JavaScriptSerializer js=new JavaScriptSerializer();
 Dictionary<string,Asset> assets=new Dictionary<string,Asset>(StringComparer.OrdinalIgnoreCase);
 Stack<string> undo=new Stack<string>(),redo=new Stack<string>();
 string projectPath,clean,loaded;
 Clip current=new Clip();
 GradeKey ColorAt(){
  var keys=current.colors;double t=Now();
  if(keys.Count==0)return new GradeKey{t=t,b=current.brightness,c=current.contrast,s=current.saturation};
  var a=keys.LastOrDefault(k=>k.t<=t)??keys.First();var b=keys.FirstOrDefault(k=>k.t>=t)??keys.Last();
  double u=a==b?0:EaseValue(current,(t-a.t)/(b.t-a.t));
  return new GradeKey{t=t,b=a.b+(b.b-a.b)*u,c=a.c+(b.c-a.c)*u,s=a.s+(b.s-a.s)*u};
 }
 GradeKey ColorHit(){return current.colors.FirstOrDefault(k=>Math.Abs(k.t-Now())<Step*.5);}
 void SetColor(GradeKey key,bool force=false){
  var ks=current.colors;
  if(ks.Count==0&&!force){current.brightness=key.b;current.contrast=key.c;current.saturation=key.s;return;}
  var hit=ColorHit();if(hit!=null){ks.Remove(hit);key.t=hit.t;}
  ks.Add(key);ks.Sort((a,b)=>a.t.CompareTo(b.t));Timeline();B("ColorKey").Content="◆   Убрать ключ цвета";
 }
 void ColorPoint(){
  if(loaded==null)return;Stop();Change();var q=ColorAt();var hit=ColorHit();
  if(hit==null)SetColor(q,true);else{current.colors.Remove(hit);if(current.colors.Count==0)SetColor(q);}
  Sync();Decode(false);Timeline();
 }
 static double EaseValue(Clip c,double f){
  if(!c.ease)return f;
  if(c.curve==1)return f*f;
  if(c.curve==2)return 1-(1-f)*(1-f);
  if(c.curve==3)return f<1?0:1;
  return f*f*(3-2*f);
 }
 static string EaseExpr(Clip c,string u){
  if(!c.ease)return u;
  if(c.curve==1)return "pow("+u+",2)";
  if(c.curve==2)return "(1-pow(1-"+u+",2))";
  if(c.curve==3)return "gte("+u+",1)";
  return "("+u+"*"+u+"*(3-2*"+u+"))";
 }
 string ColorExpr(Clip c,double start,Func<GradeKey,double> value){
  var ks=c.colors;string expr=F(value(ks[0])/100);
  for(int j=1;j<ks.Count;j++){
   var l=ks[j-1];var r=ks[j];double diff=(value(r)-value(l))/100;if(diff==0)continue;
   string u="clip((t+"+F(start)+"-"+F(l.t)+")/"+F(r.t-l.t)+",0,1)";
   expr+="+"+F(diff)+"*"+EaseExpr(c,u);
  }
  return "'"+expr+"'";
 }
 void CurveUI(){
  string title=current.ease?new[]{"Плавно","Разгон","Торможение","Ступени"}[current.curve]:"Линейно";
  B("Ease").Content=title;B("FxEase").Content=title;
  var line=W<System.Windows.Shapes.Polyline>("Curve");var points=new PointCollection();
  for(int k=0;k<=60;k++)points.Add(new Point(k*3,40-36*EaseValue(current,k/60.0)));
  line.Points=points;
 }
 void CycleCurve(){
  Stop();Change();
  if(!current.ease){current.ease=true;current.curve=0;}
  else if(current.curve==3){current.ease=false;current.curve=0;}
  else current.curve++;
  Sync();if(loaded!=null)Decode(false);
 }
 void GainPlot(){
  var canvas=W<Canvas>("GainPlot");double w=canvas.ActualWidth;if(w<1||!canvas.IsVisible)return;
  canvas.Children.Clear();
  Block(canvas,0,17,w,1,"#484C59");
  if(loaded==null)return;
  Func<double,double> y=db=>Clamp(17-db*.84,2,68);
  foreach(bool bed in new[]{true,false}){
   var line=new System.Windows.Shapes.Polyline{Stroke=Ink(bed?"#B09CFF":"#69DEB8"),StrokeThickness=1.8};
   for(int i=0;i<=100;i++){
    var q=LevelsAt(current.start+current.Length()*i/100);
    line.Points.Add(new Point(w*i/100,y(bed?q.bed:q.db)));
   }
   canvas.Children.Add(line);
   foreach(var q in current.levels.Where(x=>x.t>=current.start&&x.t<current.end)){
    Block(canvas,(q.t-current.start)*w/current.Length()-3,y(bed?q.bed:q.db)-3,6,6,bed?"#B09CFF":"#69DEB8");
   }
  }
  Block(canvas,(Now()-current.start)*w/current.Length(),0,1,70,"#FF8D67");
 }

 string Grade(Clip c,double start){
  var filters=new List<string>();
  if(c.colors.Count>0)filters.Add("eq=eval=frame:brightness="+ColorExpr(c,start,q=>q.b)+":contrast="+ColorExpr(c,start,q=>q.c)+":saturation="+ColorExpr(c,start,q=>q.s));
  else if(c.brightness!=0||c.contrast!=100||c.saturation!=100)filters.Add("eq=brightness="+F(c.brightness/100)+":contrast="+F(c.contrast/100)+":saturation="+F(c.saturation/100));
  if(c.blur>0)filters.Add("gblur=sigma="+F(c.blur));
  if(c.sharp>0)filters.Add("unsharp=5:5:"+F(c.sharp/100)+":5:5:0");
  if(c.vignette)filters.Add("vignette=PI/4");
  if(c.flip)filters.Add("hflip");
  if(c.sepia)filters.Add("colorchannelmixer=.393:.769:.189:0:.349:.686:.168:0:.272:.534:.131");
  if(c.negative)filters.Add("negate");
  if(c.pixel)filters.Add("pixelize=w=18:h=18");
  if(c.edges)filters.Add("edgedetect=mode=colormix:low=0.1:high=0.4");
  if(c.trail)filters.Add("lagfun=decay=0.94");
  if(c.grain)filters.Add("noise=alls=14:allf=t+u");
  if(c.warm!=0)filters.Add("colorbalance=rm="+F(c.warm/400)+":bm="+F(-c.warm/400));
  return filters.Count==0?"":string.Join(",",filters)+",";
 }

 ImageBrush source,upper,lower;
 int generation;
 Process decoder;
 WriteableBitmap screen;
 Stopwatch watch=new Stopwatch();
 double anchorTime;
 int shown;
 ImageBrush Video(string id){
  var brush=new ImageBrush{Stretch=Stretch.Fill,ViewboxUnits=BrushMappingMode.RelativeToBoundingBox,Viewbox=new Rect(0,0,1,1)};
  W<R>(id).Fill=brush;return brush;
 }
 void CancelDecoder(){
  generation++;CancelBlend();var old=decoder;decoder=null;
  if(old!=null)try{if(!old.HasExited)old.Kill();}catch(Exception failureToLog){Diagnostics.Log(failureToLog);}
 }
 async void Decode(bool play){
  CancelDecoder();ShowLayers(play);ShowBlend(play);int token=generation;
  if(loaded==null)return;
  string file=loaded;var a=assets[file];
  int w=Math.Max(2,Math.Min(1280,a.w));int h=Math.Max(2,(int)Math.Round(w*(double)a.h/a.w));
  if(h>1280){h=1280;w=Math.Max(2,(int)Math.Round(h*(double)a.w/a.h));}
  double t=Clamp(srcTime,0,Math.Max(0,SourceLimit()-Step));
  if(!play){await Task.Delay(65);if(token!=generation)return;}
  SoundBus sound=play?PrepareAudio(t):null;
  string args="-v error -nostdin "+ClipInput(current,t,SourceLimit()-t)+" -an -sn -vf "+StretchTime(current)+Grade(current,t)+"fps="+FPS+",scale="+w+":"+h+":flags=fast_bilinear -pix_fmt bgra "+(play?"":"-frames:v 1 ")+"-f rawvideo -";
  try{
   var pi=new ProcessStartInfo(MediaTools.Find("ffmpeg"),PreviewMain(args)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
   using(var proc=Process.Start(pi)){
    decoder=proc;var err=proc.StandardError.ReadToEndAsync();
    var stream=proc.StandardOutput.BaseStream;var bytes=new byte[w*h*4];
    int frame=0;
    while(token==generation){
     bool more=await Task.Run(()=>{int i=0;while(i<bytes.Length){int n=stream.Read(bytes,i,bytes.Length-i);if(n==0)return false;i+=n;}return true;});
     if(token!=generation)return;
     if(!more){if(frame==0)Info("Кадр недоступен. "+await err);break;}
     if(frame==0&&play){
      if(blendReady!=null){await Task.WhenAny(blendReady.Task,Task.Delay(900));if(token!=generation)return;}
      if(sound!=null){await Task.WhenAny(sound.primed.Task,Task.Delay(1600));if(token!=generation)return;sound.play=true;}
      anchorTime=t;watch.Restart();
     }
     if(play){
      int delay=(int)(frame*1000.0/FPS-watch.Elapsed.TotalMilliseconds);
      if(delay>0)await Task.Delay(delay);
      if(token!=generation)return;
     }
     if(screen==null||screen.PixelWidth!=w||screen.PixelHeight!=h){
      screen=new WriteableBitmap(w,h,96,96,PixelFormats.Bgra32,null);source.ImageSource=upper.ImageSource=lower.ImageSource=screen;
     }
     screen.WritePixels(new Int32Rect(0,0,w,h),bytes,w*4,0);shown++;frame++;if(current.cut==1)ApplyMatte();
     if(!play)break;
    }
    if(token==generation){decoder=null;if(frame==0&&play)Stop();}
   }
  }catch(Exception e){Diagnostics.Log(e);if(token==generation){Info(e.Message);if(play)Stop();}}
 }

 double pos,srcTime,scale=1;
 bool running,srcMode,busy,updating;

 Slider[] sliders=new Slider[9];
 TextBlock[] values=new TextBlock[9];
 Canvas lane;
 ScrollViewer scroll;
 R cursor;
 DispatcherTimer timer=new DispatcherTimer();
 T W<T>(string name) where T:class{return win.FindName(name) as T;}
 Button B(string n){return W<Button>(n);}
 void Click(string n,Action f){B(n).Click+=(s,e)=>f();}
 void Text(string id,string msg){W<TextBlock>(id).Text=msg;}
 void Info(string msg){Text("Status",msg);}
 static string Name(string path){var name=Path.GetFileName(path);var hit=catalog.FirstOrDefault(x=>x[2]==name);return hit==null?name:hit[0];}
 static string F(double x){return x.ToString("0.######",CultureInfo.InvariantCulture);}
 static string Q(string file){return "\""+file+"\"";}
 static double Clamp(double x,double a,double b){return Math.Max(a,Math.Min(b,x));}
 string TC(double x){int n=(int)Math.Round(Math.Max(0,x)*FPS);return string.Format("{0:00}:{1:00}:{2:00}:{3:00}",n/FPS/3600,n/FPS/60%60,n/FPS%60,n%FPS);}
 static Brush Ink(string hex){var b=(Brush)new BrushConverter().ConvertFromString(hex);b.Freeze();return b;}
 static byte[] Run(string cmd,string args,string cwd=null){
  var pi=new ProcessStartInfo(MediaTools.Find(cmd),args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=cwd??Environment.CurrentDirectory};
  using(var proc=Process.Start(pi))using(var stream=new MemoryStream()){
   var err=proc.StandardError.ReadToEndAsync();proc.StandardOutput.BaseStream.CopyTo(stream);proc.WaitForExit();
   if(proc.ExitCode!=0)throw new Exception(err.Result.Length>0?err.Result:"Ошибка "+cmd);
   return stream.ToArray();
  }
 }
 static Asset Probe(string file){
  var a=new Asset();
  string meta=System.Text.Encoding.UTF8.GetString(Run("ffprobe","-v error -show_entries stream=codec_type,width,height,avg_frame_rate:stream_disposition=attached_pic:stream_side_data=rotation:format=duration -of json "+Q(file)));
  dynamic data=new JavaScriptSerializer().DeserializeObject(meta);
  a.still=new[]{".bmp",".png",".jpg",".jpeg",".webp"}.Contains(Path.GetExtension(file).ToLowerInvariant());
  a.duration=a.still?4:double.Parse(data["format"]["duration"],CultureInfo.InvariantCulture);
  foreach(Dictionary<string,object> st in data["streams"]){
   if((string)st["codec_type"]=="audio"){a.audio=true;a.tracks++;}
   if((string)st["codec_type"]=="video"&&a.w==0){
    if(st.ContainsKey("disposition")&&(int)((Dictionary<string,object>)st["disposition"])["attached_pic"]==1)continue;
    if(st.ContainsKey("avg_frame_rate"))a.fps=FrameRate((string)st["avg_frame_rate"]);
    a.w=(int)st["width"];a.h=(int)st["height"];
    if(st.ContainsKey("side_data_list"))foreach(Dictionary<string,object> sd in (object[])st["side_data_list"])
     if(sd.ContainsKey("rotation")&&Math.Abs(Convert.ToInt32(sd["rotation"]))%180==90){int z=a.w;a.w=a.h;a.h=z;}
   }
  }
  if(a.duration<=0||a.w==0&&!a.audio)throw new Exception("Нет видео или звука");
  if(a.w>0){
   var buf=Run("ffmpeg","-v error -ss "+F(a.still?0:Math.Min(.2,a.duration/3))+" -i "+Q(file)+" -frames:v 1 -vf scale=256:144:force_original_aspect_ratio=decrease -f image2pipe -vcodec png -");
   var img=new BitmapImage();img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;img.StreamSource=new MemoryStream(buf);img.EndInit();img.Freeze();a.pic=img;
  }
  return a;
 }
 async Task LoadAsset(string f){
  if(assets.ContainsKey(f))return;
  var a=await Task.Run(()=>Probe(f));assets[f]=a;
  if(a.audio)Wave(f,a);QueueProxy(f);
 }
 async void Wave(string f,Asset a){
  try{string merge=a.tracks>1?" -filter_complex "+Q(string.Concat(Enumerable.Range(0,a.tracks).Select(i=>"[0:a:"+i+"]"))+"amix=inputs="+a.tracks+":normalize=0[sum]")+" -map [sum]":"";
  a.wave=await Task.Run(()=>Run("ffmpeg","-v error -i "+Q(f)+merge+" -vn -ac 1 -ar 400 -f u8 -"));Timeline();}catch(Exception failureToLog){Diagnostics.Log(failureToLog);}
 }
 void Choose(bool audio,bool binOnly=false){
  var d=new OpenFileDialog{Multiselect=!audio,Filter=audio?"Звук|*.mp3;*.wav;*.m4a;*.aac;*.flac;*.ogg":"Медиа|*.mp4;*.mov;*.mkv;*.avi;*.webm;*.m4v;*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.mp3;*.wav;*.m4a;*.aac;*.flac;*.ogg|Все файлы|*.*"};
  if(d.ShowDialog(win)==true)Import(d.FileNames,audio,binOnly);
 }
 async void Import(string[] files,bool track,bool binOnly=false){
  if(busy)return;busy=true;Stop();Change();W<Grid>("Workspace").IsEnabled=false;W<Border>("Welcome").IsEnabled=false;
  int firstNew=p.clips.Count;
  foreach(string f in files){
   try{
    Info("Читаю   "+Name(f));await LoadAsset(f);
    if(!p.files.Contains(f))p.files.Add(f);
    if(binOnly)continue;
    if(assets[f].w>0)p.clips.Add(Fresh(f));
    else if(assets[f].w==0&&(track||p.music==null)){p.music=f;Music();}
    Info("1 / 2   Выбор рамки     •     Shift + протяжка   Выделить модель     •     Колесо   Масштаб     •     K   Ключ движения");
   }catch(Exception e){Error(Name(f)+"\n"+e.Message);}
  }
  busy=false;W<Grid>("Workspace").IsEnabled=true;W<Border>("Welcome").IsEnabled=true;Bin();if(firstNew<p.clips.Count){Select(firstNew,0);if(page=="Edit"||page=="Motion")Panel("Frame");Info("Выберите стык на V1 для перехода   •   F3   Увеличить просмотр   •   Ctrl+B   Разрезать");}else Refresh();
 }
 string page="Edit";
 bool pool=true,inspector=true,blade,snapping=true,compact=true,settingClock;
 int fileFilter,axis;
 double poolWidth=218,inspectWidth=310;
 readonly string[] pages={"Edit","Motion","Color","Sound"};
 System.Windows.Shapes.Path head;
 Pose dragging;
 double topScale;
 void Shade(string name,bool on){SurfaceButton(name,on,false);}
 void Underline(string name,bool on){SurfaceButton(name,on,true);}
 void Fold(bool left,bool visible){
  RememberMonitor();
  int i=left?0:6;var cols=W<Grid>("Workspace").ColumnDefinitions;
  var col=cols[i];string id=left?"Pool":"Inspector";
  if(!visible&&col.ActualWidth>0&&W<Grid>("Workspace").ActualWidth>=1160){if(left)poolWidth=col.ActualWidth;else inspectWidth=col.ActualWidth;}
  double width=W<Grid>("Workspace").ActualWidth;
  double limit=width>1&&width<1160?(left?185:262):(width>1?width*.32:500);
  col.MinWidth=visible?(left?175:245):0;
  col.Width=new GridLength(visible?Math.Min(limit,left?poolWidth:inspectWidth):0);
  cols[left?1:5].Width=new GridLength(visible?4:0);
  ShowPane(id,visible);
  if(left)pool=visible;else inspector=visible;Shade(id+"Switch",visible);
 }
 bool wideCurve;
 void DockGraph(){
  var bar=W<DockPanel>("TimelineDock");
  bool requested=page=="Motion"&&bar.ActualHeight>=309;
  if(requested==wideCurve)return;
  var graph=W<Canvas>("Graph");var mini=W<StackPanel>("GraphTools");var full=W<Grid>("CurveDock");
  wideCurve=requested;
  ((System.Windows.Controls.Panel)graph.Parent).Children.Remove(graph);
  W<Grid>("WideGraph").Visibility=requested?Visibility.Visible:Visibility.Collapsed;
  mini.Visibility=requested?Visibility.Collapsed:Visibility.Visible;
  if(requested)full.Children.Add(graph);else mini.Children.Insert(2,graph);
  DrawGraph();
 }
 void WorkspaceMode(string name){
  LeaveFocusView();page=name;
  W<Border>("Ambient").Visibility=W<Border>("SourceGlow").Visibility=name=="Color"?Visibility.Hidden:Visibility.Visible;
  foreach(string item in pages)Underline("Page"+item,item==name);
  Fold(true,name=="Edit"||name=="Sound");Fold(false,true);
  big=name=="Color"||name=="Sound";PaneSize();
  var root=(Grid)win.Content;
  timelineHeight=0;B("Expand").Content="\uE740";
  root.RowDefinitions[3].Height=new GridLength(Math.Max(210,Math.Min(name=="Motion"?365:name=="Sound"?340:282,root.ActualHeight>1?root.ActualHeight-410:282)));
  Panel(name=="Color"?"Fx":name=="Sound"?"Audio":"Frame");
  FitDesk();DockGraph();if(name=="Motion"){
   W<ScrollViewer>("Inspect").UpdateLayout();DockGraph();if(!wideCurve)W<ScrollViewer>("Inspect").ScrollToBottom();DrawGraph();
  }
 }
 void ValueDrag(TextBlock label,Slider slider){
  label.Foreground=Ink("#B9DBFF");label.Cursor=Cursors.SizeWE;label.ToolTip="Тяните влево или вправо   •   Shift для точной настройки";
  double x=0,original=0;
  label.MouseLeftButtonDown+=(s,e)=>{Stop();Change();original=slider.Value;x=e.GetPosition(win).X;label.CaptureMouse();e.Handled=true;};
  label.MouseMove+=(s,e)=>{
   if(!label.IsMouseCaptured)return;
   double d=(e.GetPosition(win).X-x)*(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?.15:1);
   double unit=slider.TickFrequency;
   if(slider.Maximum>400)unit*=2;
   slider.Value=Clamp(original+Math.Round(d)*unit,slider.Minimum,slider.Maximum);
  };
  label.MouseLeftButtonUp+=(s,e)=>label.ReleaseMouseCapture();
 }
 bool TryLocate(string entry){
  var words=entry.Trim().Split(':');double t=0;
  if(words.Length==1){if(!double.TryParse(words[0].Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out t)||t<0)return false;}
  else{
   if(words.Length>4)return false;
   int[] values=new int[4];int first=words.Length==4?0:3-words.Length;
   for(int i=0;i<words.Length;i++)if(!int.TryParse(words[i],out values[first+i])||values[first+i]<0)return false;
   if(values[1]>=60||values[2]>=60||values[3]>=FPS)return false;
   t=values[0]*3600.0+values[1]*60+values[2]+values[3]*Step;
  }
  Seek(Snap(t));scroll.ScrollToHorizontalOffset(Math.Max(0,pos*scale-scroll.ViewportWidth*.42));return true;
 }
 void FitDesk(){
  var work=W<Grid>("Workspace");var cols=work.ColumnDefinitions;double width=work.ActualWidth;
  if(width<1)return;
  bool narrow=width<1160;
  if(pool)cols[0].Width=new GridLength(Math.Min(poolWidth,narrow?185:width*.32));
  if(inspector)cols[6].Width=new GridLength(Math.Min(inspectWidth,narrow?262:width*.32));
  if(!big){
   cols[2].MinWidth=narrow?260:280;
   if(narrow&&inspector&&pool)cols[2].Width=new GridLength(1,GridUnitType.Star);
  }
  var root=(Grid)win.Content;
  if(root.ActualHeight>1){
   var track=root.RowDefinitions[3];double limit=Math.Max(210,root.ActualHeight-408);
   if(track.Height.IsAbsolute&&track.Height.Value>limit)track.Height=new GridLength(limit);
  }
 }
 void DeskSetup(){
  win.SizeChanged+=(s,e)=>((Grid)win.Content).RowDefinitions[3].MaxHeight=Math.Max(210,win.ActualHeight-446);
  W<Grid>("Workspace").SizeChanged+=(s,e)=>{if(e.WidthChanged)FitDesk();};
  ((Grid)win.Content).SizeChanged+=(s,e)=>FitDesk();
  foreach(string id in new[]{"PoolSplit","InspectorSplit"})W<GridSplitter>(id).DragCompleted+=(s,e)=>{
   var cols=W<Grid>("Workspace").ColumnDefinitions;
   if(pool)poolWidth=cols[0].ActualWidth;if(inspector)inspectWidth=cols[6].ActualWidth;
  };
  var input=W<TextBox>("GoTime");var clockLabel=W<TextBlock>("HeadTime");
  Action exit=()=>{input.Visibility=Visibility.Collapsed;clockLabel.Visibility=Visibility.Visible;};
  clockLabel.MouseLeftButtonDown+=(s,e)=>{if(p.clips.Count==0)return;Stop();clockLabel.Visibility=Visibility.Hidden;input.Visibility=Visibility.Visible;input.Text=TC(pos);input.Focus();input.SelectAll();};
  input.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){
   if(TryLocate(input.Text)){exit();Keyboard.ClearFocus();}
   else{Info("Введите секунды или таймкод ЧЧ:ММ:СС:КК");input.SelectAll();}
   e.Handled=true;
  }};
  input.LostKeyboardFocus+=(s,e)=>exit();
  foreach(string name in pages)Click("Page"+name,()=>WorkspaceMode(name));
  Click("PoolSwitch",()=>{LeaveFocusView();Fold(true,!pool);});Click("InspectorSwitch",()=>{LeaveFocusView();Fold(false,!inspector);});
  Click("SourceSwitch",()=>{LeaveFocusView();big=!big;PaneSize();});
  Click("DockReset",()=>{poolWidth=218;inspectWidth=310;WorkspaceMode("Edit");});
  Click("ZoomIn",()=>W<Slider>("Zoom").Value*=1.5);
  Click("ZoomOut",()=>W<Slider>("Zoom").Value/=1.5);
  Click("Pointer",()=>ToggleTool(false));Click("Blade",()=>ToggleTool(true));Click("AddMark",Flag);
  Click("Magnet",()=>{snapping=!snapping;Shade("Magnet",snapping);Info(snapping?"Привязка включена   ·   Alt временно отключает её":"Привязка отключена");});
  W<Slider>("ProgramScrub").ValueChanged+=(s,e)=>{if(!settingClock&&p.clips.Count>0)Seek(e.NewValue);};
  Click("ListSwitch",()=>{compact=!compact;Bin();});
  var search=W<TextBox>("Search");search.TextChanged+=(s,e)=>Bin();
  Click("ClearSearch",()=>{search.Clear();fileFilter=0;Bin();Keyboard.ClearFocus();});
  for(int i=0;i<4;i++){int j=i;Click("Filter"+j,()=>{fileFilter=j;Bin();});}
  for(int i=0;i<3;i++){int j=i;Click("Axis"+j,()=>{axis=j;DrawGraph();});Click("Wide"+j,()=>{axis=j;DrawGraph();});}
  Click("CurvePoint",Keyframe);
  W<DockPanel>("TimelineDock").SizeChanged+=(s,e)=>DockGraph();
  var graph=W<Canvas>("Graph");
  graph.SizeChanged+=(s,e)=>DrawGraph();
  graph.MouseLeftButtonDown+=(s,e)=>{
   if(loaded==null)return;
   var pt=e.GetPosition(graph);double time=GraphTime(pt.X);
   Stop();AtGraph(time);
   if(e.ClickCount==2){
    Change();var q=Read(activeFace);SetAxis(q,pt.Y);Store(activeFace,q,true);Sync();Timeline();
   }
   e.Handled=true;
  };
  graph.MouseMove+=(s,e)=>{
   if(dragging==null||!graph.IsMouseCaptured)return;
   var pt=e.GetPosition(graph);var ks=KeysOf(current,activeFace);int j=ks.IndexOf(dragging);if(j<0)return;
   double a=j==0?current.start:Math.Max(current.start,ks[j-1].t+Step);
   double b=j==ks.Count-1?current.end-.001:Math.Min(current.end-.001,ks[j+1].t-Step);
   dragging.t=Clamp(GraphTime(pt.X),a,b);SetAxis(dragging,pt.Y);
   AtGraph(dragging.t);Timeline();Header();
  };
  graph.MouseLeftButtonUp+=(s,e)=>{if(dragging!=null){dragging=null;graph.ReleaseMouseCapture();Sync();}};
  graph.LostMouseCapture+=(s,e)=>dragging=null;
  ToggleTool(false);Shade("Magnet",true);WorkspaceMode("Edit");
 }
 void Bin(){
  var bin=W<StackPanel>("Bin");bin.Children.Clear();
  string term=W<TextBox>("Search").Text.Trim();
  W<TextBlock>("Placeholder").Visibility=term==""?Visibility.Visible:Visibility.Collapsed;
  for(int i=0;i<4;i++)Shade("Filter"+i,fileFilter==i);
  int count=0;
  foreach(string file in p.files){
   var a=assets[file];int type=a.w==0?3:a.still?2:1;
   if(fileFilter!=0&&fileFilter!=type||Name(file).IndexOf(term,StringComparison.OrdinalIgnoreCase)<0)continue;
   count++;var panel=new DockPanel();
   string desc=type==3?"Аудио":type==2?"Фото":"Видео";
   var thumb=new Grid{Width=compact?48:double.NaN,Height=compact?40:89,Background=Ink("#121722"),ClipToBounds=true};
   thumb.SizeChanged+=(s,e)=>thumb.Clip=new RectangleGeometry(new Rect(0,0,thumb.ActualWidth,thumb.ActualHeight),6,6);
   if(a.pic!=null)thumb.Children.Add(new Image{Source=a.pic,Stretch=Stretch.UniformToFill});
   else thumb.Children.Add(new TextBlock{Text="♫",FontSize=21,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Foreground=Ink("#63D7B5")});
   DockPanel.SetDock(thumb,compact?Dock.Left:Dock.Top);panel.Children.Add(thumb);
   var tools=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   DockPanel.SetDock(tools,Dock.Right);panel.Children.Add(tools);
   var style=(Style)win.FindResource(typeof(Button));
   var add=new Button{Content="＋",Padding=new Thickness(3,0,3,1),FontSize=15,Background=Brushes.Transparent,Style=style,ToolTip=type==3?"На музыкальную дорожку":"В конец V1"};
   add.Click+=(s,e)=>{Stop();Change();if(a.w==0){p.music=file;Music();Refresh();}else Append(Fresh(file));};tools.Children.Add(add);
   if(a.w>0){
    var layer=new Button{Content="\uE8C8",FontFamily=new FontFamily("Segoe MDL2 Assets"),Padding=new Thickness(3),FontSize=12,Background=Brushes.Transparent,Style=style,ToolTip="Вставка поверх V1"};
    layer.Click+=(s,e)=>AddOverlay(file);tools.Children.Add(layer);
   }
   var row=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(7,3,0,3)};
   row.Children.Add(new TextBlock{Text=Name(file),TextTrimming=TextTrimming.CharacterEllipsis,FontWeight=FontWeights.SemiBold});
   row.Children.Add(new TextBlock{Text=Short(a.duration),TextTrimming=TextTrimming.CharacterEllipsis,FontFamily=new FontFamily("Consolas"),Foreground=Ink("#B5C9E2"),Margin=new Thickness(0,3,0,0),FontSize=11});
   panel.Children.Add(row);
   var item=new Border{Child=panel,Tag=file,Background=Ink(file==loaded?"#5C3369A8":"#0FFFFFFF"),BorderThickness=new Thickness(0),BorderBrush=Ink(type==3?"#57CBAD":type==2?"#B593E9":"#6597DB"),CornerRadius=new CornerRadius(11),Padding=new Thickness(6,5,3,5),Margin=new Thickness(0,0,0,5),Cursor=Cursors.Hand,ToolTip=desc+"   "+(a.w>0?a.w+" × "+a.h+"\n":"")+file};
   item.ContextMenu=MediaMenu(()=>ReplaceMedia(file),()=>RemoveMedia(file));
   var actions=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(0,3,0,0)};
   var swap=new Button{Content="Заменить",Style=style,FontSize=11,Padding=new Thickness(2,2,2,2),ToolTip="Заменить во всём проекте"};
   var del=new Button{Content="Удалить",Style=style,FontSize=11,Padding=new Thickness(2,2,2,2),ToolTip="Убрать из проекта, оставив файл на диске"};
   swap.Click+=(s,e)=>ReplaceMedia(file);del.Click+=(s,e)=>RemoveMedia(file);
   actions.Children.Add(swap);actions.Children.Add(del);
   var group=new StackPanel();item.Child=null;group.Children.Add(panel);group.Children.Add(actions);item.Child=group;
   item.MouseLeftButtonDown+=(s,e)=>{
    Stop();if(a.w==0){if(e.ClickCount==2){Change();p.music=file;Music();Refresh();}return;}
    var c=Fresh(file);
    if(e.ClickCount==2){Change();Append(c);}else{if(big){big=false;PaneSize();}current=c;srcMode=true;Load(c,0);Refresh();Info("Исходник   •   I и O задают диапазон, Enter добавляет его на таймлайн");}
   };
   bin.Children.Add(item);
  }
  Text("Count",count.ToString());
  if(count==0)bin.Children.Add(new TextBlock{Margin=new Thickness(4,8,4,6),Text=p.files.Count==0?"Перетащите файлы сюда":"Совпадений нет",Foreground=Ink("#B2A3CB")});
 }


 void Music(){
  Silence();
 }
 void Section(StackPanel panel,string title,string color){
  panel.Children.Add(new TextBlock{Text=title,Foreground=Ink(color),FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,12,0,6)});
 }
 void Controls(){
  var names=new[]{"Высота, %","Масштаб","Центр X","Центр Y","Масштаб","Центр X","Центр Y","Исходник","Музыка"};
  for(int n=0;n<9;n++){
   int i=n;var panel=W<StackPanel>(i<7?"Controls":"Mixer");
   if(i==0)Section(panel,"Верхний кадр   /   Модель","#6DE0BF");
   if(i==4)Section(panel,"Основной кадр","#C8A0FF");
   if(i==7)Section(panel,"Звук   /   %","#C5A4FF");
   var row=new DockPanel{Height=28};
   row.Children.Add(new TextBlock{Text=names[i],Width=73,VerticalAlignment=VerticalAlignment.Center,FontSize=12});
   var v=values[i]=new TextBlock{Width=45,TextAlignment=TextAlignment.Center,Background=Ink("#590A0E16"),VerticalAlignment=VerticalAlignment.Center,FontFamily=new FontFamily("Consolas"),Padding=new Thickness(2,3,2,3)};
   DockPanel.SetDock(v,Dock.Right);row.Children.Add(v);
   bool z=i==1||i==4;
   var sl=sliders[i]=new Slider{Minimum=z?100:0,Maximum=z?1200:i==0?80:100,IsMoveToPointEnabled=true,IsSnapToTickEnabled=true,TickFrequency=1,Margin=new Thickness(0,0,6,0)};
   sl.PreviewMouseLeftButtonDown+=(s,e)=>{Stop();Change();};
   sl.ValueChanged+=(s,e)=>{if(updating)return;if(i==8){p.level=sl.Value;}else if(i>0&&i<7&&loaded!=null){
    activeFace=i<=3;if(activeFace&&current.opt[0]==0)current.opt[0]=32;
    var q=Read(activeFace);int axis=(i-1)%3;if(axis==0)q.z=sl.Value;else if(axis==1)q.x=sl.Value;else q.y=sl.Value;Store(activeFace,q);
    }else{current.opt[i]=sl.Value;}v.Text=F(sl.Value);Layout();MotionUI();Header();};
   ValueDrag(v,sl);row.Children.Add(sl);panel.Children.Add(row);
  }
 }
 void Header(){
  Text("Title",(projectPath==null?"Новый проект":Path.GetFileNameWithoutExtension(projectPath))+(State()!=clean?"   •":""));
  B("Undo").IsEnabled=undo.Count>0;B("Redo").IsEnabled=redo.Count>0;
  B("Fps").Content=FPS+" fps";StudioHeader();Text("FpsLabel",FormatName+"   /   "+FPS+" fps");
  B("Quality").Content=p.W()+" × "+p.H()+"   ▾";
  Shade("SplitView",current.opt[0]>0);
  Shade("Solo",current.opt[0]==0);
 }
 void Sync(){
  updating=true;for(int i=0;i<9;i++){double x=i==8?p.level:current.opt[i];if(i>0&&i<7&&loaded!=null){var q=Read(i<4);x=(i-1)%3==0?q.z:(i-1)%3==1?q.x:q.y;}sliders[i].Value=x;values[i].Text=Math.Round(x).ToString();}
  updating=false;UpdateFx();MotionUI();WordsUI();Layout();Header();
 }
 void Refresh(){
  if(loaded==null)AmbientPreview(null);
  updating=true;W<Slider>("Scrub").Maximum=loaded==null?1:SourceLimit();updating=false;
  foreach(var item in W<StackPanel>("Bin").Children.OfType<Border>())item.Background=Ink((string)item.Tag==loaded?"#5C3369A8":"#0FFFFFFF");
  Text("Meta",loaded==null?"":assets[loaded].w+" × "+assets[loaded].h);
  Text("Target",loaded==null?"Параметры кадра":(p.clips.Contains(current)?"Клип "+(p.sel+1)+"   /   ":"Источник   /   ")+Name(loaded));
  B("Track").Content=p.music==null?"＋  Фоновый трек":"♫   "+(Name(p.music).Length>21?Name(p.music).Substring(0,19)+"…":Name(p.music));
  B("RemoveMusic").Visibility=p.music==null?Visibility.Collapsed:Visibility.Visible;
  OverlaySettings();Sync();Timeline();Clock();
 }
 void Caption(Canvas canvas,Clip c,double width,double t,bool render){
  canvas.Children.Clear();if(width<=0||string.IsNullOrWhiteSpace(c.caption))return;
  var font=Math.Min(width,width/Aspect)*c.font/1080;
  var tb=new TextBlock{Text=c.caption,FontFamily=new FontFamily("Segoe UI"),FontWeight=FontWeights.Bold,Foreground=Ink(c.gold?"#FFDB65":"#FFFFFF"),FontSize=font,TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,MaxWidth=width*.89};
  var plate=new Border{Child=tb,Background=Ink(c.plate?"#BA101117":"#00000000"),CornerRadius=new CornerRadius(font*.2),Padding=new Thickness(font*.27,font*.08,font*.27,font*.13),Cursor=Cursors.SizeAll,RenderTransformOrigin=new Point(.5,.5),RenderTransform=new RotateTransform(c.angle)};
  tb.Effect=new System.Windows.Media.Effects.DropShadowEffect{ShadowDepth=font*.048,BlurRadius=font*.1,Color=Colors.Black,Opacity=.9};
  double fade=Math.Min(.28,c.Length()/3);
  plate.Opacity=c.alpha/100*(c.fade&&!render?Clamp(Math.Min(t-c.start,c.end-t)/fade,0,1):1);
  plate.Measure(new Size(width,width/Aspect));
  Put(canvas,plate,c.cx*width/100-plate.DesiredSize.Width/2,c.cy*width/Aspect/100-plate.DesiredSize.Height/2);
 }
 void Raster(Clip c,int w,int h,string path){
  var layer=new Canvas{Width=w,Height=h,ClipToBounds=true};
  Caption(layer,c,w,c.start,true);
  layer.Measure(new Size(w,h));layer.Arrange(new Rect(0,0,w,h));layer.UpdateLayout();
  var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bitmap.Render(layer);
  var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));using(var f=File.Create(path))png.Save(f);
 }
 List<Action> refreshFx=new List<Action>();
 bool fxUpdating;
 void Panel(string name){
  if(!inspector)Fold(false,true);
  foreach(string tab in new[]{"Frame","Type","Audio","Fx","Join"}){
   ShowSection(tab,tab==name);
   Underline(tab+"Tab",tab==name);
  }
  W<ScrollViewer>("Inspect").ScrollToHome();Keyboard.ClearFocus();if(name=="Frame")DrawGraph();
 }
 void Tab(bool text){Panel(text?"Type":"Frame");}
 void UpdateFx(){
  fxUpdating=true;try{foreach(var fn in refreshFx)fn();}finally{fxUpdating=false;}
 }
 void Adjust(string id,string label,double min,double max,double tick,Func<double> get,Action<double> set){
  var row=new DockPanel{Height=29};
  row.Children.Add(new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center,Width=91,FontSize=12});
  var val=new TextBlock{Width=42,TextAlignment=TextAlignment.Center,Background=Ink("#110D1A"),VerticalAlignment=VerticalAlignment.Center,FontFamily=new FontFamily("Consolas"),Padding=new Thickness(1,3,1,3)};
  DockPanel.SetDock(val,Dock.Right);row.Children.Add(val);
  var slider=new Slider{Minimum=min,Maximum=max,TickFrequency=tick,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Margin=new Thickness(0,0,6,0)};
  slider.PreviewMouseLeftButtonDown+=(s,e)=>{Stop();Change();};
  slider.ValueChanged+=(s,e)=>{if(fxUpdating)return;set(slider.Value);GainPlot();val.Text=F(slider.Value);Header();if(id=="FxPanel"&&loaded!=null)Decode(false);};
  refreshFx.Add(()=>{slider.Value=get();val.Text=F(Math.Round(get(),1));});
  ValueDrag(val,slider);row.Children.Add(slider);W<StackPanel>(id=="FxPanel"?"GradeRows":id).Children.Add(row);
 }
 void Switch(string id,string label,Func<bool> get,Action<bool> set,bool visual=false){
  Click(id,()=>{Stop();Change();set(!get());UpdateFx();Header();if(id=="MuteVoice"||id=="MuteMusic")Timeline();if(visual&&loaded!=null)Decode(false);});
  refreshFx.Add(()=>{B(id).Content=label+(get()?"  ✓":"");B(id).Background=Ink(get()?"#375D62":"#1CFFFFFF");});
 }
 MixKey Levels(){return LevelsAt(Now());}
 MixKey LevelsAt(double t){
  var keys=current.levels;
  if(keys.Count==0)return new MixKey{t=t,db=current.db,bed=current.bed};
  var a=keys.LastOrDefault(k=>k.t<=t)??keys.First();var b=keys.FirstOrDefault(k=>k.t>=t)??keys.Last();
  double u=a==b?0:(t-a.t)/(b.t-a.t);if(current.smoothAudio)u=u*u*(3-2*u);
  return new MixKey{t=t,db=a.db+(b.db-a.db)*u,bed=a.bed+(b.bed-a.bed)*u};
 }
 void WordsUI(){
  editingCaption=true;
  var input=W<TextBox>("Caption");
  if(input.Text!=current.caption)input.Text=current.caption;
  W<Slider>("FontSize").Value=current.font;W<Slider>("Angle").Value=current.angle;W<Slider>("Alpha").Value=current.alpha;
  Text("FontLabel","Размер     "+Math.Round(current.font)+" px");
  Text("AngleLabel","Поворот     "+Math.Round(current.angle)+"°");
  Text("AlphaLabel","Непрозрачность     "+Math.Round(current.alpha)+" %");
  B("Fade").Content=current.fade?"Появление и уход   ✓":"Появление и уход";
  B("Plate").Content=current.plate?"Фон   ✓":"Фон";B("Color").Content=current.gold?"Жёлтый":"Белый";
  editingCaption=false;
 }
 void Effects(){
  Click("Game",()=>FocusLayer(false));Click("Model",()=>FocusLayer(true));
  Click("Isolate",()=>{onlyActive=!onlyActive;Sync();});
  Click("Key",Keyframe);Click("Before",()=>Jump(-1));Click("After",()=>Jump(1));
  Click("Ease",CycleCurve);Click("FxEase",CycleCurve);Click("ColorKey",ColorPoint);
  Click("ClearKeys",()=>{if(loaded==null)return;Change();var q=Read(activeFace);KeysOf(current,activeFace).Clear();Store(activeFace,q);Timeline();Sync();});
  Click("FrameTab",()=>Tab(false));Click("TypeTab",()=>Tab(true));Tab(false);
  Click("Preset",()=>{if(loaded==null)return;Stop();Change();current.opt[0]=49;activeFace=true;
   Store(true,new Pose{z=235,x=14,y=72});Sync();Info("Модель слева внизу. Уточните рамку мышью и колесом.");});
  Click("Center",()=>{if(loaded==null)return;Stop();Change();var q=Read(activeFace);q.x=q.y=50;Store(activeFace,q);Sync();});
  var input=W<TextBox>("Caption");input.GotKeyboardFocus+=(s,e)=>{Stop();Change();};
  input.TextChanged+=(s,e)=>{if(editingCaption)return;current.caption=input.Text;Layout();Header();};
  win.PreviewMouseDown+=(s,e)=>{if(input.IsKeyboardFocusWithin&&!input.IsMouseOver)Keyboard.ClearFocus();};
  foreach(string id in new[]{"FontSize","Angle","Alpha"}){
   var sl=W<Slider>(id);sl.PreviewMouseLeftButtonDown+=(s,e)=>{Stop();Change();};
   sl.ValueChanged+=(s,e)=>{if(editingCaption)return;if(id=="FontSize")current.font=sl.Value;else if(id=="Angle")current.angle=sl.Value;else current.alpha=sl.Value;WordsUI();Layout();Header();};
  }
  Click("Fade",()=>{Change();current.fade=!current.fade;Sync();});
  Click("Plate",()=>{Change();current.plate=!current.plate;Sync();});
  Click("Color",()=>{Change();current.gold=!current.gold;Sync();});
  Click("TitleCenter",()=>{Change();current.cx=50;current.cy=50;Sync();});
  Click("ClearText",()=>{Change();current.caption="";Sync();});
  var layer=W<Canvas>("Words");Point first=new Point();double x=0,y=0;
  layer.MouseLeftButtonDown+=(s,e)=>{Stop();Change();first=e.GetPosition(layer);x=current.cx;y=current.cy;layer.CaptureMouse();Tab(true);};
  layer.MouseMove+=(s,e)=>{if(!layer.IsMouseCaptured)return;var d=e.GetPosition(layer)-first;current.cx=Clamp(x+d.X*100/layer.ActualWidth,0,100);current.cy=Clamp(y+d.Y*100/layer.ActualHeight,0,100);Layout();Header();};
  layer.MouseLeftButtonUp+=(s,e)=>layer.ReleaseMouseCapture();
 }
 void Help(){MessageBox.Show(win,"Ctrl+K — поиск команд. F4 — режим фокуса.\nПеретащите файлы в окно. Видео и фото встанут подряд на V1.\nT — переходы, F3 — большой просмотр. F5–F8 — рабочие пространства.\nV — выделение, B — лезвие, N — привязка, M — маркер. Выберите формат сверху.\nОдин щелчок в медиатеке открывает исходник, два — добавляют его.\n\nI / O     Начало и конец диапазона\nEnter     Добавить диапазон\nJ     Просмотр исходника\nПробел     Просмотр монтажа\n← / →     Шаг на кадр\nCtrl+B     Разрезать в позиции курсора\nX     Отметить клип как отдельный Shorts\nCtrl+Shift+E     Экспорт отмеченных Shorts\nCtrl+D     Дублировать\nDelete     Удалить фрагмент\nCtrl+Z / Y     Отмена и повтор\nCtrl+S / Ctrl+Shift+S     Сохранить / Сохранить как\nCtrl+O / N / E     Открыть / Создать / Экспорт\n\nF2 — высота таймлайна, Ctrl+L — вставка поверх, Insert — врезка I/O.\nТяните за края для подрезки. Перетаскивайте клипы на V1 для перестановки.\nВедите по линейке для просмотра. Колесо меняет масштаб.\n1 / 2     Выбор рамки, S — показать только выбранную.\nShift + протяжка выделяет модель. ПКМ переключает рамки. Тяните за угол или вращайте колесо.\nF     Ключ цвета. Перетащите ромб, чтобы изменить время.\nG     Ключ громкости. Настройте A1 и A2 в дБ на вкладке «Звук».\nK     Ключ движения. Смените время и переместите рамку. Ромб можно тянуть.\nТекст можно перетащить в окне результата. Esc завершает ввод.\nПроект хранит ссылки на оригиналы. Не перемещайте их.","Kadrift   /   Справка");}
 void Keys(object sender,KeyEventArgs e){
  if(CommandKeys(e))return;
  if(busy)return;
  if(e.Key==Key.Escape&&focusedView&&!(Keyboard.FocusedElement is TextBox)){LeaveFocusView();e.Handled=true;return;}
  if(e.Key==Key.Escape&&blade&&!(Keyboard.FocusedElement is TextBox)){ToggleTool(false);e.Handled=true;return;}
  if(e.Key==Key.Escape&&(polygon||pickColor)){FinishShape();return;}
  if(Keyboard.FocusedElement is TextBox){if(e.Key==Key.Escape){Keyboard.ClearFocus();e.Handled=true;}return;}
  bool ctrl=(Keyboard.Modifiers&ModifierKeys.Control)!=0;string id=null;
  if(ctrl)switch(e.Key){
   case Key.K:id="Commands";break;case Key.L:id="Layer";break;case Key.Z:id="Undo";break;case Key.Y:id="Redo";break;case Key.B:id="Cut";break;case Key.D:id="Copy";break;
   case Key.S:Save((Keyboard.Modifiers&ModifierKeys.Shift)!=0);e.Handled=true;return;
   case Key.O:id="Open";break;case Key.N:id="New";break;case Key.E:id=(Keyboard.Modifiers&ModifierKeys.Shift)!=0?"ShortFiles":"Export";break;case Key.I:id="Import";break;
  }else switch(e.Key){
   case Key.X:ToggleShort(current);e.Handled=true;return;
   case Key.V:id="Pointer";break;case Key.B:id="Blade";break;case Key.M:id="AddMark";break;case Key.N:id="Magnet";break;
   case Key.F4:id="FocusView";break;case Key.F5:id="PageEdit";break;case Key.F6:id="PageMotion";break;case Key.F7:id="PageColor";break;case Key.F8:id="PageSound";break;
   case Key.T:id="JoinTab";break;case Key.F3:id="Big";break;case Key.Insert:id="Ripple";break;case Key.F2:id="Expand";break;case Key.F:id="ColorKey";break;case Key.G:id="MixPoint";break;case Key.K:id="Key";break;case Key.D1:id="Game";break;case Key.D2:id="Model";break;case Key.S:id="Isolate";break;
   case Key.Space:id="Play";break;case Key.J:id="SrcPlay";break;case Key.I:id="In";break;case Key.O:id="Out";break;
   case Key.Enter:id="Add";break;case Key.Delete:id="Delete";break;case Key.Left:id="Prev";break;case Key.Right:id="Next";break;case Key.Home:id="Home";break;case Key.F1:id="Help";break;
  }
  if(id!=null){B(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;}
 }
 public Editor(){
  win=(Window)XamlReader.Load(typeof(Editor).Assembly.GetManifestResourceStream("main.xaml"));
  lane=W<Canvas>("Lane");scroll=W<ScrollViewer>("Scroll");

  source=Video("Original");upper=Video("Top");lower=Video("Bottom");
  GlassUI();MixerSetup();Extras();
  Controls();DragFrames();TimelineEvents();Effects();StudioSetup();DeskSetup();
  W<Slider>("Scrub").ValueChanged+=(s,e)=>{if(updating||loaded==null)return;Stop();srcMode=true;Load(current,e.NewValue);Clock();};
  W<Slider>("Zoom").ValueChanged+=(s,e)=>Timeline();
  scroll.SizeChanged+=(s,e)=>Timeline();scroll.ScrollChanged+=(s,e)=>{if(e.ViewportWidthChange!=0||e.ViewportHeightChange!=0||e.HorizontalChange!=0)Timeline();};
  W<Grid>("SourceArea").SizeChanged+=(s,e)=>Layout();W<Grid>("ProgramArea").SizeChanged+=(s,e)=>Layout();
  Click("Import",()=>Choose(false));Click("Track",()=>Choose(true));Click("RemoveMusic",()=>{Change();p.music=null;Music();Refresh();});
  Click("New",()=>{if(!busy&&Confirm()){projectPath=null;p=new Project{fps=60,kind=1};WorkspaceMode("Edit");ToggleTool(false);undo.Clear();redo.Clear();clean=State();Restore();}});
  Click("Open",()=>Open(null));Click("Save",()=>Save(false));Click("Export",Export);BindTools();
  Click("Undo",()=>History(true));Click("Redo",()=>History(false));Click("Help",Help);
  Click("Quality",()=>{Change();p.width=p.width==720?1080:720;Header();});
  Click("Play",()=>Toggle(false));Click("SrcPlay",()=>Toggle(true));Click("In",()=>Mark(true));Click("Out",()=>Mark(false));Click("Add",Add);
  Click("Prev",()=>Seek(pos-Step));Click("Next",()=>Seek(pos+Step));Click("Home",()=>{Seek(0);scroll.ScrollToHome();});
  Click("Fit",()=>W<Slider>("Zoom").Value=1);Click("Guides",()=>{var b=W<Border>("Safe");b.Visibility=b.IsVisible?Visibility.Collapsed:Visibility.Visible;});
  Click("SplitView",()=>{Change();current.opt[0]=32;activeFace=true;Sync();});Click("Solo",()=>{Change();current.opt[0]=0;Sync();});
  Click("Reset",()=>{Change();current.opt=loaded==null?new Clip().opt:Fresh(loaded).opt;current.fit=loaded!=null&&Fresh(loaded).fit;current.model.Clear();current.game.Clear();Sync();Timeline();});
  foreach(string id in new[]{"Cut","Delete","Back","Forward","Copy"})Click(id,()=>Edit(id));
  win.Drop+=(s,e)=>{var files=e.Data.GetData(DataFormats.FileDrop) as string[];if(files==null)return;if(files.Length==1&&IsProject(files[0]))Open(files[0]);else Import(files,false);};
  win.PreviewKeyDown+=Keys;
  win.Closing+=(s,e)=>{if(busy||!Confirm()){e.Cancel=true;return;}timer.Stop();CancelLayers();CancelDecoder();Silence();};
  clean=State();Bin();Refresh();Info("Ctrl+K   Команды     •     F4   Фокус     •     Пробел   Воспроизведение     •     Ctrl+B   Разрезать");
  timer.Interval=TimeSpan.FromMilliseconds(12);timer.Tick+=(s,e)=>Tick();
 }
#if TEST || SMOKE
 void Snapshot(string file,int w,int h){
  var g=(Grid)win.Content;
  g.RowDefinitions[3].MaxHeight=Math.Max(210,h-408);
  for(int turn=0;turn<3;turn++){
   g.Measure(new Size(w,h));g.Arrange(new Rect(0,0,w,h));g.UpdateLayout();
   FitDesk();DockGraph();Layout();Timeline();g.UpdateLayout();
  }
  var img=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);img.Render(g);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(img));using(var f=File.Create(file))png.Save(f);
 }
#endif
#if TEST
 void Test(string folder){
  if(!IsProject("Old.FRAMECUT")||!IsProject("New.KADRIFT")||IsProject("Movie.mp4")||IsLegacy("Movie.kadrift"))throw new Exception("projects");
  if(win.FindName("Square")!=null||win.FindName("StartSquare")!=null)throw new Exception("old control");
  var testLibrary=new MusicPanel(this);
  testLibrary.Check(folder);
  foreach(var track in catalog){
   using(var res=typeof(Editor).Assembly.GetManifestResourceStream(track[2])){
    if(res==null)throw new Exception("missing "+track[0]);
    using(HashAlgorithm alg=track[3].Length==40?(HashAlgorithm)SHA1.Create():SHA256.Create()){
     if(BitConverter.ToString(alg.ComputeHash(res)).Replace("-","").ToLowerInvariant()!=track[3])throw new Exception(track[0]);
    }
   }
  }
  File.WriteAllText(Path.Combine(folder,"integrity.txt"),catalog.Length+" embedded tracks verified");
  Snapshot(Path.Combine(folder,"empty.png"),1540,900);p.kind=0;
  foreach(var name in new[]{"av.mp4","test.mp4","s.wav"}){
   string f=Path.Combine(folder,name);assets[f]=Probe(f);p.files.Add(f);
   if(assets[f].w>0)p.clips.Add(new Clip{file=f,start=.1,end=1.1});else p.music=f;
  }
  foreach(var pair in assets)if(pair.Value.audio)Wave(pair.Key,pair.Value);
  p.width=1080;p.fps=60;Bin();Select(0,0);Seek(.4);Edit("Cut");if(p.clips.Count!=3)throw new Exception("cut");History(true);if(p.clips.Count!=2)throw new Exception("undo");History(false);
  p.clips[2].opt[0]=0;
  activeFace=true;Keyframe();Seek(.85);Store(true,new Pose{z=210,x=20,y=70});Seek(.4);
  current.caption="Верхний кадр";current.angle=-7;current.gold=true;
  current.game.Add(new Pose{t=.5,x=25,y=50,z=100});current.game.Add(new Pose{t=.98,x=72,y=55,z=150});
  p.clips[2].caption="Пример текста";p.clips[2].fade=true;
  current.colors.Add(new GradeKey{t=.51,b=1,c=100,s=125});current.colors.Add(new GradeKey{t=.96,b=10,c=130,s=0});
  current.brightness=.5;current.sharp=10;current.saturation=118;current.vignette=true;current.compressor=true;current.lowcut=true;current.clean=true;current.bass=2;current.pan=13;
  current.levels.Add(new MixKey{t=.51,db=-6,bed=0});current.levels.Add(new MixKey{t=.83,db=2,bed=-10});p.duck=true;p.musicFade=.2;p.offset=.14;current.attack=.1;current.release=.08;
  current.cut=2;current.mask.AddRange(new[]{.1,.1,.9,.2,.6,.95,.1,.7});p.clips[0].cut=1;p.clips[0].keyRGB=0xff0000;p.clips[0].grain=true;p.clips[0].pixel=true;p.clips[0].sepia=true;p.clips[0].warm=10;p.clips[2].edges=true;p.clips[2].trail=true;p.clips[2].negative=true;
  var picture=Path.Combine(folder,"badge.png");assets[picture]=Probe(picture);p.files.Add(picture);
  p.layers.Add(new Layer{file=picture,track=1,start=.18,duration=1.5,width=36,x=62,y=80});
  p.layers.Add(new Layer{file=p.files[0],track=0,start=.3,duration=.86,width=40,x=29,y=50,gain=40});
  File.WriteAllText(Path.Combine(folder,"ae.js"),AEscript(Path.Combine(folder,"Kadrift.mp4")));
  Refresh();Decode(false);var check=js.Deserialize<Project>(State());if(check.clips[1].model.Count!=2)throw new Exception("keys");
  var frame=new DispatcherFrame();var wait=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};wait.Tick+=(s,e)=>{wait.Stop();frame.Continue=false;};wait.Start();Dispatcher.PushFrame(frame); File.WriteAllText(Path.Combine(folder,"preview.txt"),W<TextBlock>("Status").Text);Snapshot(Path.Combine(folder,"full.png"),1540,900);
  Panel("Audio");Snapshot(Path.Combine(folder,"audio.png"),1540,900);Panel("Fx");Snapshot(Path.Combine(folder,"fx.png"),1540,900);Tab(true);Snapshot(Path.Combine(folder,"type.png"),1540,900);Tab(false);Snapshot(Path.Combine(folder,"small.png"),1050,665);
  var older=js.Deserialize<Clip>("{\"file\":\"old.mp4\",\"start\":0,\"end\":3}");if(older.game==null||older.model==null||older.font!=72)throw new Exception("old");
  var dup=current.Clone();dup.model[0].x=0;if(current.model[0].x==0)throw new Exception("clone");
  string testInput="-i "+Q(p.clips[0].file);int next;
  string graph=SoundGraph(p,p.clips[0],ref testInput,out next,.1,0,true);
  var output=new SoundBus();output.play=true;output.Start(testInput+" -filter_complex "+Q(graph)+" -map [s] -t 0.45");
  int level=0;for(int z=0;z<300&&!output.stopped;z++){level=Math.Max(level,output.peak);System.Threading.Thread.Sleep(10);}
  File.WriteAllText(Path.Combine(folder,"soundcheck.txt"),"Sent "+output.submitted+" finished "+output.finished+" level "+level+" error "+output.error);
  if(!output.stopped)output.Cancel();
  timer.Start();Toggle(false);var loop=new DispatcherFrame();var end=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};end.Tick+=(s,e)=>{end.Stop();loop.Continue=false;};end.Start();Dispatcher.PushFrame(loop);File.WriteAllText(Path.Combine(folder,"playback.txt"),shown+" "+pos);if(shown<25||pos<1.95)throw new Exception("Playback");Render(p,Path.Combine(folder,"native.mp4"),(msg,percent)=>{});
  var old=State();Seek(.65);var prior=p.Total();double added=current.Length();Ripple();if(Math.Abs(p.Total()-prior-added)>.001||p.layers.Count!=4)throw new Exception("ripple");p=js.Deserialize<Project>(old);Restore();
  if(p.layers.Count!=2||p.clips[1].mask.Count!=8||p.fps!=60)throw new Exception("saved overlay");
  p.fps=30;var results=new List<string>();
  foreach(var song in catalog.Take(5)){
   var f=GetTrack(song,Path.Combine(folder,"cache"));assets[f]=Probe(f);
   var m=new Project{music=f,width=720,offset=.17};m.clips.Add(new Clip{file=Path.Combine(folder,"test.mp4"),start=0,end=1});
   int count;string args="-i "+Q(m.clips[0].file);
   string mix=SoundGraph(m,m.clips[0],ref args,out count,0,0,false);
   var pcm=Run("ffmpeg","-v error -nostdin "+args+" -filter_complex "+Q(mix)+" -map [s] -t 7 -ar 48000 -ac 2 -f s16le -");
   if(pcm.Length<1300000||!pcm.Skip(1180000).Any(b=>b!=0))throw new Exception("Music end / "+song[0]);
   results.Add(song[0]+" "+pcm.Length+" bytes ok");
   if(song==catalog[0])Render(m,Path.Combine(folder,"bed-only.mp4"),(msg,percent)=>{});
  }
  var bare=new Project{width=720};bare.clips.Add(new Clip{file=Path.Combine(folder,"av.mp4"),end=1});
  Render(bare,Path.Combine(folder,"voice-only.mp4"),(msg,percent)=>{});
  File.WriteAllLines(Path.Combine(folder,"tracks.txt"),results);
  if(js.Deserialize<Project>("{}").kind!=0)throw new Exception("old aspect");
  p=new Project{kind=1,fps=60,width=1080,files=p.files};timer.Stop();Stop();
  foreach(string item in new[]{"av.mp4","badge.png","test.mp4"}){
   var c=Fresh(Path.Combine(folder,item));c.end=1.5;p.clips.Add(c);
  }
  p.clips[0].caption="Первая сцена";p.clips[0].fade=true;p.clips[1].caption="Вторая сцена";p.clips[1].cy=82;
  Bin();Select(1,0);OpenJoin(1);SetJoin(1,true);OpenJoin(2);SetJoin(4,false);
  if(Math.Abs(p.Total()-3.5)>.001||Math.Abs(Start(2)-2)>.001)throw new Exception("join");
  p=js.Deserialize<Project>(State());Restore();OpenJoin(2);
  var loop2=new DispatcherFrame();var wait2=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1.7)};wait2.Tick+=(s,e)=>{wait2.Stop();loop2.Continue=false;};wait2.Start();Dispatcher.PushFrame(loop2);
  Snapshot(Path.Combine(folder,"wide.png"),1540,958);
  if(W<Image>("BlendPreview").Source==null)throw new Exception("Preview "+W<TextBlock>("Status").Text);
  Snapshot(Path.Combine(folder,"compact.png"),1030,660);
  Render(p,Path.Combine(folder,"wide.mp4"),(msg,percent)=>{});
  SwitchFormat(2);p.fps=30;p.width=720;
  Render(p,Path.Combine(folder,"square.mp4"),(msg,percent)=>{});
  SwitchFormat(0);if(current.opt[0]!=32)throw new Exception("restore aspect");
  p=new Project{kind=1,files=p.files,fps=60,width=360,music=Path.Combine(folder,"s.wav")};
  for(int j=0;j<transitions.Length;j++){
   var clip=Fresh(Path.Combine(folder,j%2==0?"av.mp4":"badge.png"));clip.end=.75;clip.transition=transitions[j];clip.seconds=.3;clip.caption=titles[j];p.clips.Add(clip);
  }
  p.layers.Add(new Layer{file=Path.Combine(folder,"av.mp4"),start=.3,duration=1.6,width=30,gain=40});
  p.clips[3].opt[0]=29;p.clips[3].cut=2;p.clips[3].mask.AddRange(new[]{.1,.1,.9,.2,.6,.95,.1,.7});
  p.clips[4].opt[0]=32;p.clips[4].cut=1;
  p.clips[5].smoothAudio=false;p.clips[6].compressor=true;p.duck=true;
  Render(p,Path.Combine(folder,"transitions.mp4"),(msg,percent)=>{});
  double sum=p.Total();Select(2,0);Change();Reorder(2,5);if(p.clips[5]!=current||p.clips[5].transition!="wiperight")throw new Exception("reorder");History(true);
  if(p.clips[2].transition!="fadeblack"||Math.Abs(sum-p.Total())>.001)throw new Exception("undo");
  B("Big").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Panel("Frame");Snapshot(Path.Combine(folder,"large.png"),1366,748);
  if(W<DockPanel>("SourcePane").Visibility!=Visibility.Collapsed)throw new Exception("F3");
  OpenJoin(1);timer.Start();B("PreviewJoin").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  var review=new DispatcherFrame();var wait3=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2.2)};wait3.Tick+=(s,e)=>{wait3.Stop();review.Continue=false;};wait3.Start();Dispatcher.PushFrame(review);
  if(running||pos<.7||pos>1.1)throw new Exception("review "+pos);
  timer.Stop();p=new Project{kind=1,fps=60};Restore();
  Import(new[]{Path.Combine(folder,"av.mp4"),Path.Combine(folder,"badge.png"),Path.Combine(folder,"test.mp4")},false);
  if(p.clips.Count!=3||p.clips.Any(c=>c.opt[0]!=0)||!p.clips[1].fit)throw new Exception("batch");
  SwitchFormat(0);if(p.clips.Any(c=>c.opt[0]!=32))throw new Exception("batch format");
  History(true);if(p.kind!=1||p.clips[1].opt[0]!=0)throw new Exception("batch undo");
  Import(new[]{Path.Combine(folder,"s.wav")},false,true);
  if(p.music!=null||p.files.Count!=4)throw new Exception("bin");
  W<TextBox>("Search").Text="test.mp4";if(W<StackPanel>("Bin").Children.Count!=1)throw new Exception("search");
  W<TextBox>("Search").Clear();
  Seek(.7);Flag();if(SnapNear(.701)!=.7)throw new Exception("marker");
  WorkspaceMode("Motion");Keyframe();Seek(1.3);Store(false,new Pose{x=65,y=45,z=155});Seek(1.5);
  Snapshot(Path.Combine(folder,"motion7.png"),1540,948);
  WorkspaceMode("Color");Snapshot(Path.Combine(folder,"color7.png"),1366,748);
  WorkspaceMode("Sound");Snapshot(Path.Combine(folder,"sound7.png"),1366,748);
  WorkspaceMode("Edit");Snapshot(Path.Combine(folder,"small7.png"),1030,655);
  if(!pool||big||!inspector)throw new Exception("dock");
    // Use the two vector illustrations bundled with the start screen as test media.
  p=new Project{kind=1,fps=60};Restore();
  foreach(string id in new[]{"StartShorts","StartWide"}){
   var view=(Viewbox)((StackPanel)B(id).Content).Children[0];
   var art=(Canvas)((Grid)view.Child).Children[0];
   var illustration=new RenderTargetBitmap(1280,576,192,192,PixelFormats.Pbgra32);
   art.Measure(new Size(640,288));art.Arrange(new Rect(0,0,640,288));art.UpdateLayout();illustration.Render(art);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(illustration));
   string imgFile=Path.Combine(folder,id=="StartWide"?"Закат.png":"Озеро.png");
   using(var f=File.Create(imgFile))png.Save(f);
   assets[imgFile]=Probe(imgFile);p.files.Add(imgFile);
  }
  p.music=Path.Combine(folder,"s.wav");p.files.Add(p.music);
  foreach(int k in new[]{1,0,1,0,1}){var scene=Fresh(p.files[k]);scene.fit=false;p.clips.Add(scene);}
  p.clips[1].transition="fade";p.clips[3].transition="wipeleft";p.clips[4].transition="fadeblack";
  p.clips[2].caption="  З А   Г О Р И З О Н Т О М  ";p.clips[2].plate=false;p.clips[2].cy=62;p.clips[2].font=64;
  p.clips[2].game.AddRange(new[]{new Pose{t=.1,x=50,y=50,z=100},new Pose{t=1.6,x=58,y=50,z=128},new Pose{t=3.9,x=50,y=50,z=105}});
  p.marks.AddRange(new[]{1.85,6.1,14.2});
  projectPath=Path.Combine(folder,"Тихое озеро.kadrift");clean=State();Bin();Select(2,1.3);
  Info("V   Выделение     •     B   Лезвие     •     N   Привязка     •     M   Маркер     •     Ctrl+B   Разрезать");
  var testFrame=new DispatcherFrame();var watchDemo=new DispatcherTimer{Interval=TimeSpan.FromSeconds(.6)};
  watchDemo.Tick+=(s,e)=>{watchDemo.Stop();testFrame.Continue=false;};watchDemo.Start();Dispatcher.PushFrame(testFrame);
  Snapshot(Path.Combine(folder,"editor7.png"),1600,970);
  WorkspaceMode("Motion");Snapshot(Path.Combine(folder,"graph7.png"),1540,946);if(!wideCurve)throw new Exception("undocked");
  WorkspaceMode("Edit");if(wideCurve)throw new Exception("graph");ToggleTool(true);Seek(1.3);Edit("Cut");if(p.clips.Count!=6)throw new Exception("blade");History(true);
  if(p.clips.Count!=5||p.marks.Count!=3)throw new Exception("undo blade");
  if(!TryLocate("00:00:02:30")||Math.Abs(pos-2.5)>.001||TryLocate("00:01:61:22"))throw new Exception("locate");
  WorkspaceMode("Sound");Snapshot(Path.Combine(folder,"mix7.png"),1240,708);
  WorkspaceMode("Edit");Snapshot(Path.Combine(folder,"tiny7.png"),1030,648);
  File.WriteAllText(Path.Combine(folder,"completed7.txt"),DateTime.Now.ToString("s"));




 }
#endif
 [STAThread] public static int Main(string[] args){
#if !SMOKE
  bool test=false;
#endif
  try{

#if TEST
   test=args.Length==2&&args[0]=="--test";
#endif
   var app=new Application();System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());var ed=new Editor();
#if TEST
   test=args.Length==2&&args[0]=="--test";if(test){app.DispatcherUnhandledException+=(s,e)=>{File.WriteAllText(Path.Combine(args[1],"failure.txt"),e.Exception.ToString());Environment.Exit(1);};ed.Test(args[1]);return 0;}
#endif
   app.DispatcherUnhandledException+=(s,e)=>{ed.Stop();ed.Error(e.Exception.Message);e.Handled=true;};
#if SMOKE
   if(args.Length==1&&args[0]=="--smoke")return ed.Smoke();
#endif
   try{MediaTools.Find("ffmpeg");MediaTools.Find("ffprobe");}catch(FileNotFoundException missing){MessageBox.Show(missing.Message,"Kadrift");}
   ed.Detect();ed.win.WindowState=WindowState.Maximized;ed.timer.Start();
   if(args.Length>0)ed.win.Loaded+=(s,e)=>ed.Open(args[0]);
   return app.Run(ed.win);
  }catch(Exception e){
#if SMOKE
   Console.Error.WriteLine(e);return 1;
#else
   if(test)File.WriteAllText(Path.Combine(args[1],"failure.txt"),e.ToString());else MessageBox.Show(e.Message,"Kadrift");return 1;
#endif
  }
 }
}
