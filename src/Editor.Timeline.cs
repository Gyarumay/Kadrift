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
 void ToggleTool(bool cut){
  blade=cut;Shade("Blade",cut);Shade("Pointer",!cut);
  Info(cut?"Лезвие   ·   Щёлкните по V1 для разреза   ·   V вернёт выделение":"Выделение   ·   Тяните за середину клипа для перестановки, за край для подрезки");
 }
 void Flag(){
  if(p.clips.Count==0)return;
  Stop();Change();double t=Snap(pos);int n=p.marks.FindIndex(v=>Math.Abs(v-t)<Step*.51);
  if(n<0){p.marks.Add(t);p.marks.Sort();}else p.marks.RemoveAt(n);
  Timeline();Header();Info(n<0?"Маркер   "+TC(t)+"   ·   Щелчок для перехода, правая кнопка для удаления":"Маркер удалён");
 }
 double SnapNear(double time,Layer except=null){
  if(!snapping||scale<=0||Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))return time;
  double best=7/scale,result=time,edge=0;
  Action<double> check=v=>{if(Math.Abs(time-v)<best){best=Math.Abs(time-v);result=v;}};
  for(int i=0;i<p.clips.Count;i++){check(edge);edge+=p.Span(i);}
  foreach(var t in p.marks)check(t);if(p.bpm>0)check(Beat(time,p.bpm));
  foreach(var l in p.layers)if(l!=except){check(l.start);check(l.End());}
  if(except!=null){check(pos);check(p.Total());}
  return result;
 }
 void Markers(){
  foreach(double t in p.marks){
   if(t>p.Total()+.001)continue;
   var mark=new System.Windows.Shapes.Path{Data=Geometry.Parse("M0,0 L12,0 12,9 6,14 0,9 Z"),Fill=Ink("#FFB658"),Stroke=Ink("#3D270C"),StrokeThickness=1,Cursor=Cursors.Hand,ToolTip="Маркер   "+TC(t)+"    •    ПКМ удалить"};
   mark.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;Seek(t);};
   mark.MouseRightButtonDown+=(s,e)=>{e.Handled=true;Change();p.marks.Remove(t);Timeline();Header();};
   Put(lane,mark,Clamp(t*scale-6,0,lane.Width-12),9);
  }
  head=new System.Windows.Shapes.Path{Data=Geometry.Parse("M0,0 L12,0 12,10 6,16 0,10 Z"),Fill=Ink("#FF826D"),IsHitTestVisible=false};
  Put(lane,head,Clamp(pos*scale-6,0,lane.Width-12),0);
 }
 void Append(Clip c){p.clips.Add(c);Select(p.clips.Count-1,0);}
 double Start(int index){return p.AtTime(index);}
 void Select(int index,double offset){
  if(index<0||index>=p.clips.Count)return;
  polygon=pickColor=false;Stop();srcMode=false;p.sel=index;current=p.clips[index];pos=Start(index)+offset;Load(current,current.start+offset);Refresh();
 }
 void Load(Clip c,double t){
  srcTime=t;
  if(loaded!=c.file){
   loaded=c.file;AmbientPreview(assets[loaded]);screen=null;source.ImageSource=upper.ImageSource=lower.ImageSource=assets[loaded].pic;
  }
  Decode(false);
 }
 void Seek(double t){
  if(p.clips.Count==0)return;
  t=Clamp(t,0,Math.Max(0,p.Total()-.001));int i=0;double x=t;
  while(i<p.clips.Count-1&&x>=p.Span(i)-.0000001){x-=p.Span(i);i++;}
  if(current!=p.clips[i]||srcMode)Select(i,x);
  else{Stop();pos=t;Load(current,current.start+x);Clock();}
 }
 void Stop(){
  reviewEnd=-1;reviewIndex=-1;B("PreviewJoin").Content="▶   Смотреть стык";
  if(running){CancelLayers();CancelDecoder();watch.Reset();if(!srcMode&&srcTime-current.start<p.Overlap(p.sel))ShowBlend(false);}running=false;Silence();B("Play").Content=B("SrcPlay").Content="\uE768";
 }
 void Toggle(bool src){
  if(running){Stop();return;}
  if(!src){
   if(p.clips.Count==0)return;
   if(srcMode||pos>=p.Total()-Step*.6)Seek(pos>=p.Total()-Step*.6?0:pos);
  }
  if(loaded==null)return;
  Silence();srcMode=src;running=true;B(src?"SrcPlay":"Play").Content="\uE769";
  if(src&&srcTime>=SourceLimit()-Step)Load(current,0);
  Decode(true);

 }
 void Advance(){
  if(!running)return;
  if(srcMode){Stop();return;}
  if(p.sel+1>=p.clips.Count){Stop();pos=p.Total();Clock();return;}
  double stopAt=reviewEnd;Select(p.sel+1,0);Toggle(false);reviewEnd=stopAt;if(stopAt>=0)B("PreviewJoin").Content="■   Остановить";
 }
 void Tick(){
  PollSound();
  if(!running||!watch.IsRunning||loaded==null)return;
  double t=anchorTime+watch.Elapsed.TotalSeconds;if(srcMode&&t>=SourceLimit()){srcTime=SourceLimit();Stop();Clock();return;}

  srcTime=t;
  if(!srcMode){pos=Start(p.sel)+Math.Max(0,t-current.start);if(reviewEnd>=0&&pos>=reviewEnd){Stop();Clock();return;}if(t>=current.end-p.Overlap(p.sel+1)-Step*.34){Advance();return;}}
  Clock();
 }
 void Clock(){
  if(srcMode||loaded==null||srcTime-current.start>=p.Overlap(p.sel))W<Image>("BlendPreview").Source=null;
  if(current.levels.Count>0||current.colors.Count>0)UpdateFx();else GainPlot();
  if(loaded!=null&&(current.game.Count>0||current.model.Count>0||current.fade)){
   if(running){Layout();if(wideCurve||W<StackPanel>("FramePanel").IsVisible)DrawGraph();}else Sync();
  }
  updating=true;W<Slider>("Scrub").Value=srcTime;updating=false;
  settingClock=true;var scrub=W<Slider>("ProgramScrub");scrub.Maximum=Math.Max(Step,p.Total());scrub.Value=pos;settingClock=false;
  Text("HeadTime",TC(pos));if(head!=null)Canvas.SetLeft(head,Clamp(pos*scale-6,0,lane.Width-12));
  if((wideCurve||W<StackPanel>("FramePanel").IsVisible)&&(!running||current.game.Count+current.model.Count==0))DrawGraph();
  Text("SourceTime",TC(srcTime));Text("Time",TC(pos));Text("Duration",TC(p.Total()));Text("Range",Short(current.start)+" – "+Short(current.end));
  W<Slider>("Scrub").ToolTip=TC(srcTime);
  if(cursor!=null){double x=pos*scale;Canvas.SetLeft(cursor,x);if(running&&(x>scroll.HorizontalOffset+scroll.ViewportWidth||x<scroll.HorizontalOffset))scroll.ScrollToHorizontalOffset(Math.Max(0,x-40));}
 }
 string Short(double t){return ((int)t/60).ToString("00")+":"+((int)t%60).ToString("00")+"."+((int)(t*100+.00001)%100).ToString("00");}
 void Mark(bool left){
  if(loaded==null)return;Stop();
  if(!srcMode||p.clips.Contains(current)){current=current.Clone();srcMode=true;}
  if(left){current.start=srcTime;if(current.end<=srcTime)current.end=SourceLimit();}
  else if(srcTime>current.start)current.end=srcTime;
  Refresh();Info("Enter добавит диапазон в конец монтажа. Для подрезки клипа потяните за его край.");
 }
 void Add(){if(loaded!=null&&current.Length()>Step*.98){Change();var added=current.Clone();added.transition="";Append(added);}}
 void Edit(string action){
  if(action=="Delete"&&selected!=null){RemoveLayer();return;}
  if(p.clips.Count==0)return;
  Stop();int i=p.sel;var c=p.clips[i];double t=pos-Start(i);
  if(action=="Cut"&&(t<Step*.98||t>p.Span(i)-Step*.98)){Info("Поставьте курсор внутри фрагмента");return;}
  Change();
  if(action=="Delete"){
   RemoveSpan(i);if(p.clips.Count==0){Restore();return;}i=Math.Min(i,p.clips.Count-1);}
  if(action=="Cut"){var right=c.Clone();right.transition="";right.start=c.end=c.start+t;p.clips.Insert(++i,right);}
  if(action=="Copy"){double from=Start(i+1);foreach(var l in p.layers)if(l.start>=from)l.start+=c.Length();var copy=c.Clone();copy.transition="";p.clips.Insert(++i,copy);}
  if(action=="Back"||action=="Forward"){int j=Math.Max(0,Math.Min(p.clips.Count-1,i+(action=="Back"?-1:1)));Reorder(i,j);i=j;}
  Select(i,0);
 }

 static void Put(Canvas can,UIElement child,double x,double y){Canvas.SetLeft(child,x);Canvas.SetTop(child,y);can.Children.Add(child);}
 static R Block(Canvas can,double x,double y,double w,double h,string color){
  var r=new R{Width=Math.Max(0,w),Height=Math.Max(0,h),Fill=Ink(color),RadiusX=2,RadiusY=2};Put(can,r,x,y);return r;
 }
 static void Label(Canvas can,string str,double x,double y,string color,double width){
  Put(can,new TextBlock{Text=str,Foreground=Ink(color),FontSize=11,Width=Math.Max(0,width),TextTrimming=TextTrimming.CharacterEllipsis,IsHitTestVisible=false},x,y);
 }
 void Peaks(Asset a,double start,double x,double y,double width,double height,double speed=1){
  if(a.wave==null||a.wave.Length==0)return;
  var geo=new StreamGeometry();double spacing=Math.Max(2,width/3500);
  using(var ctx=geo.Open()){
   for(double u=1;u<width-1;u+=spacing){
    int index=(int)((start+u/scale)*speed*400)%a.wave.Length,peak=0;
    for(int k=0;k<Math.Min(100,400*spacing/scale+1)&&k+index<a.wave.Length;k++)peak=Math.Max(peak,Math.Abs(a.wave[index+k]-128));
    double v=Math.Min(height*.46,peak*height/130+.45);
    ctx.BeginFigure(new Point(x+u,y+height/2-v),false,false);ctx.LineTo(new Point(x+u,y+height/2+v),true,false);
   }
  }
  geo.Freeze();lane.Children.Add(new System.Windows.Shapes.Path{Data=geo,Stroke=Ink("#70DFCA"),StrokeThickness=1,IsHitTestVisible=false});
 }
 double rowH;
 GradeKey dragColor;MixKey dragGain;Pose movingKey;bool changedKey;
 void Timeline(){
  double width=Math.Max(1,scroll.ViewportWidth-1)*W<Slider>("Zoom").Value;
  double height=Math.Max(140,scroll.ViewportHeight);
  lane.Children.Clear();lane.Width=width;lane.Height=height;
  B("ShortFiles").Content="Shorts  ·  "+p.clips.Count(c=>c.shortFile)+"   ↗";
  double total=p.Total();scale=width/(total>0?total:30);
  var labels=W<Canvas>("Labels");labels.Children.Clear();
  rowH=(height-25)/(3+p.rows);vY=25+p.rows*rowH;LayerTimeline(width);
  for(int i=0;i<3;i++){
   double y=vY+rowH*i;
   Block(lane,0,y,width,rowH-2,i==0?"#202632":"#191E26");
   Block(labels,8,y+rowH/2-10,25,20,i==0?"#2868B3":"#25554E");
   Label(labels,new[]{"V1","A1","A2"}[i],14,y+rowH/2-8,"#FFFFFF",25);
   Label(labels,new[]{"Видео","Исходник","Музыка"}[i],41,y+rowH/2-8,"#BCC5D2",70);
   if(i>0){
    int ai=i;bool muted=i==2?p.quiet:current.muted;
    var mute=new Button{Content="M",Width=22,Height=Math.Min(19,rowH-1),Padding=new Thickness(0),FontSize=11,Margin=new Thickness(0),Style=(Style)win.FindResource(typeof(Button)),Background=Ink(muted?"#BC4945":"#303848"),ToolTip=i==2?"Выключить или вернуть фоновый трек":"Выключить или вернуть звук выделенного клипа"};
    mute.Click+=(s,e)=>{if(ai==1&&!p.clips.Contains(current))return;Stop();Change();if(ai==1)current.muted=!current.muted;else p.quiet=!p.quiet;UpdateFx();Header();Timeline();};
    Put(labels,mute,116,y+rowH/2-mute.Height/2);
   }
  }
  double step=Math.Pow(10,Math.Floor(Math.Log10(90/scale)));
  if(step*scale<16)step*=10;else if(step*scale<40)step*=5;else if(step*scale<80)step*=2;
  for(double t=Math.Max(0,Math.Floor((scroll.HorizontalOffset-500)/scale/step)*step);t*scale<Math.Min(width,scroll.HorizontalOffset+scroll.ViewportWidth+500);t+=step){
   if(t*scale+53<width)Label(lane,Short(t),t*scale+5,3,"#A7B3C9",70);
   for(int j=0;j<5;j++)Block(lane,(t+j*step/5)*scale,18,1,j==0?7:3,"#626675");
  }
  DrawBeats(width);
  if(total==0)Label(lane,"Добавьте видео из медиатеки",20,vY+rowH/2-8,"#9399A7",280);
  double x=0;int ci=0;
  foreach(var c in p.clips){
   var a=assets[c.file];double w=p.Span(ci)*scale;
   var bar=Block(lane,x,vY+1,w-1,rowH-4,c.shortFile?"#1F6664":c==current?"#175FAB":"#344D71");
   bar.RadiusX=bar.RadiusY=5;
   if(c==current){bar.Stroke=Ink("#AADFFF");bar.StrokeThickness=1.5;}
   if(w>12)Block(lane,x+4,vY+2,w-9,1,c.shortFile?"#74F6D6":c==current?"#A4DBFF":"#6794CD");
   double thumb=Math.Min(76,w*.42);
   if(w>75)Put(lane,new Image{Source=useProxy&&a.proxyPic!=null?a.proxyPic:a.pic,Width=thumb,Height=rowH-10,Stretch=Stretch.UniformToFill,ClipToBounds=true},x+4,vY+4);
   double pad=w>75?thumb+10:6;
   double tagWidth=p.Overlap(ci)*scale;
   if(tagWidth>0&&rowH<38)pad=Math.Max(pad,tagWidth+5);
   if(w>pad+12)Label(lane,(Rate(c)<1?F(Rate(c)*100)+"% ":"")+Name(c.file),x+pad,vY+rowH/2-9+(tagWidth>0&&rowH>=38?8:0),"#FFFFFF",Math.Max(1,w-pad-36));
   if(a.audio){Block(lane,x,vY+1+rowH,w-1,rowH-4,c.muted?"#35363C":"#154541");Peaks(a,c.start,x,vY+1+rowH,w,rowH-4,Rate(c));}
   foreach(bool face in new[]{true,false}){
    foreach(var key in KeysOf(c,face)){
     if(key.t<c.start||key.t>=c.start+p.Span(ci))continue;
     double kt=x+(key.t-c.start)*scale;
     var dot=Block(lane,kt-4,face?vY+7:vY+rowH-15,9,9,face?"#6DFAD3":"#D9B9FF");dot.RenderTransformOrigin=new Point(.5,.5);dot.RenderTransform=new RotateTransform(45);dot.Stroke=Ink("#14171E");dot.Cursor=Cursors.Hand;dot.ToolTip=TC(key.t);
     dot.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;activeFace=face;Select(p.clips.IndexOf(c),key.t-c.start);movingKey=key;changedKey=false;lane.CaptureMouse();};
    }
   }
   foreach(var key in c.colors){
    if(key.t<c.start||key.t>=c.start+p.Span(ci))continue;
    var chip=Block(lane,x+(key.t-c.start)*scale-4,vY+rowH/2-4,9,9,"#EF8ADE");chip.Cursor=Cursors.Hand;chip.RenderTransform=new RotateTransform(45,4.5,4.5);chip.ToolTip="Цвет   "+TC(key.t);
    chip.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;Select(p.clips.IndexOf(c),key.t-c.start);Panel("Fx");dragColor=key;changedKey=false;lane.CaptureMouse();};
   }
   foreach(var gain in c.levels){
    if(gain.t<c.start||gain.t>=c.start+p.Span(ci))continue;
    var mark=Block(lane,x+(gain.t-c.start)*scale-4,vY+4+rowH,9,9,"#FFCB71");mark.Cursor=Cursors.Hand;mark.RenderTransform=new RotateTransform(45,4.5,4.5);mark.ToolTip="A1 "+F(gain.db)+" dB   A2 "+F(gain.bed)+" dB";
    mark.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;Select(p.clips.IndexOf(c),gain.t-c.start);Panel("Audio");dragGain=gain;changedKey=false;lane.CaptureMouse();};
   }
   if(ci>0)JoinBadge(ci,x,w);ShortBadge(c,x,w);ci++;x+=w;
  }
  if(p.music!=null&&total>0){Block(lane,0,vY+1+rowH*2,width,rowH-4,p.quiet?"#35363C":"#214752");Peaks(assets[p.music],p.offset,0,vY+1+rowH*2,width,rowH-4);Label(lane,Name(p.music),6,vY+1+rowH*2,"#FFFFFF",width);}
  cursor=Block(lane,pos*scale,0,1.5,height,"#FF826D");cursor.IsHitTestVisible=false;Markers();
 }
 void Reorder(int from,int to){
  if(from==to)return;
  var joins=p.clips.Select(c=>c.transition).ToArray();var durations=p.clips.Select(c=>c.seconds).ToArray();
  var clip=p.clips[from];p.clips.RemoveAt(from);p.clips.Insert(to,clip);
  for(int n=0;n<p.clips.Count;n++){p.clips[n].transition=joins[n];p.clips[n].seconds=durations[n];}
 }
 void TimelineEvents(){
  int moving=-1,drop=-1;double downX=0;R line=null;
  Action clearDrag=()=>{moving=drop=-1;lane.Cursor=Cursors.Hand;if(line!=null)lane.Children.Remove(line);line=null;};
  int trim=0;double baseTime=0,old=0,fixedScale=1;
  lane.MouseRightButtonDown+=(s,e)=>{
   var pt=e.GetPosition(lane);if(pt.Y<vY||pt.Y>=vY+2*rowH||pt.X/scale>=p.Total())return;
   selected=null;Stop();Seek(pt.X/scale);var menu=MediaMenu(()=>ReplaceMedia(null),()=>Edit("Delete"));menu.PlacementTarget=lane;menu.IsOpen=true;e.Handled=true;
  };
  lane.MouseLeftButtonDown+=(s,e)=>{
   if(p.clips.Count==0)return;var pt=e.GetPosition(lane);double t=pt.X/scale;
   trim=0;selected=null;OverlaySettings();
   if(blade&&pt.Y>=vY&&pt.Y<vY+rowH*2){Seek(Snap(t));Edit("Cut");return;}
   if(pt.Y<25)t=SnapNear(t);
   if(pt.Y>25&&pt.Y<vY&&e.ClickCount==2){Seek(t);AddOverlay(null);return;}
   if(pt.Y>vY&&pt.Y<vY+rowH*2){
    double x=0;
    for(int i=0;i<p.clips.Count;i++){
     var c=p.clips[i];double end=x+p.Span(i)*scale;
     if(pt.X>=x&&pt.X<=end&&(pt.X-x<6||end-pt.X<6)){
      trim=pt.X-x<end-pt.X?-1:1;Change();Select(i,0);baseTime=pt.X;fixedScale=scale;old=trim<0?c.start:c.end;break;
     }x=end;
    }
   }
   if(trim==0){
    Seek(t);
    if(pt.Y>vY&&pt.Y<vY+rowH&&p.clips.Count>1){moving=p.sel;downX=pt.X;}
   }
   lane.CaptureMouse();
  };
  lane.MouseMove+=(s,e)=>{
   var pt=e.GetPosition(lane);
   if(!lane.IsMouseCaptured){
    double x=0;bool edge=pt.X<6;
    for(int ci=0;ci<p.clips.Count;ci++){x+=p.Span(ci)*scale;edge|=Math.Abs(x-pt.X)<6;}
    lane.Cursor=blade&&pt.Y>vY&&pt.Y<vY+rowH*2?Cursors.Cross:edge&&pt.Y>vY&&pt.Y<vY+rowH*2?Cursors.SizeWE:Cursors.Hand;return;
   }
   if(moving>=0){
    if(line==null&&Math.Abs(pt.X-downX)<6)return;
    lane.Cursor=Cursors.SizeWE;
    double edge=0;int slot=0;
    while(slot<p.clips.Count&&pt.X>=edge+p.Span(slot)*scale*.5){edge+=p.Span(slot)*scale;slot++;}
    drop=slot>moving?slot-1:slot;
    if(line!=null)lane.Children.Remove(line);
    line=Block(lane,Clamp(edge-2,0,lane.Width-4),vY,4,rowH*2,"#64E7BE");line.IsHitTestVisible=false;
    Info("Переместить клип   "+(moving+1)+"  →  "+(drop+1)+"    •    Для прокрутки по времени тяните за линейку");
    return;
   }
   if(dragLayer!=null){SlideLayer(pt);return;}
   if(dragColor!=null||dragGain!=null){
    double at=Clamp(current.start+pt.X/scale-Start(p.sel),current.start,current.end-.001);
    if(dragColor!=null&&current.colors.Any(k=>k!=dragColor&&Math.Abs(k.t-at)<Step*.98)||dragGain!=null&&current.levels.Any(k=>k!=dragGain&&Math.Abs(k.t-at)<Step*.98))return;
    if(!changedKey){Change();changedKey=true;}
    if(dragColor!=null){dragColor.t=at;current.colors.Sort((l,r)=>l.t.CompareTo(r.t));}
    else{dragGain.t=at;current.levels.Sort((l,r)=>l.t.CompareTo(r.t));}
    srcTime=at;pos=Start(p.sel)+at-current.start;Timeline();Clock();return;
   }
   if(movingKey!=null){
    double keyTime=Clamp(current.start+pt.X/scale-Start(p.sel),current.start,current.end-.001);
    if(KeysOf(current,activeFace).Any(a=>a!=movingKey&&Math.Abs(a.t-keyTime)<Step*.98))return;
    if(!changedKey){Change();changedKey=true;}
    movingKey.t=keyTime;KeysOf(current,activeFace).Sort((a,b)=>a.t.CompareTo(b.t));
    pos=Start(p.sel)+keyTime-current.start;srcTime=keyTime;Timeline();Clock();return;
   }
   if(trim==0){Seek(SnapNear(pt.X/scale));return;}
   double t=old+(pt.X-baseTime)/fixedScale;
   if(trim>0&&p.bpm>0&&!Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)){double edge=Start(p.sel)-current.start-p.Overlap(p.sel+1);t=Snap(Beat(edge+t,p.bpm))-edge;}
   if(trim<0)current.start=Clamp(t,0,current.end-Step*.98);else current.end=Clamp(t,current.start+Step*.98,SourceLimit());
   pos=Start(p.sel)+(trim<0?0:p.Span(p.sel)-Step*.5);Load(current,trim<0?current.start:current.end-p.Overlap(p.sel+1)-Step*.5);Timeline();Clock();
  };
  lane.MouseLeftButtonUp+=(s,e)=>{
   if(moving>=0){
    int i=moving,j=drop;clearDrag();lane.ReleaseMouseCapture();
    if(j>=0&&i!=j&&Math.Max(i,j)<p.clips.Count){Change();Reorder(i,j);Select(j,0);Info("Клип перемещён   •   Ctrl+Z   Отменить");}
    return;
   }
   if(dragLayer!=null){var edited=dragLayer;dragLayer=null;if(changedLayer){Seek(edited.start);Pick(edited);}changedLayer=false;}if(movingKey!=null||dragGain!=null||dragColor!=null){movingKey=null;dragGain=null;dragColor=null;Load(current,srcTime);Refresh();}lane.ReleaseMouseCapture();if(trim!=0){trim=0;p.layers.RemoveAll(l=>l.start>=p.Total());foreach(var l in p.layers)l.duration=Math.Min(l.duration,p.Total()-l.start);Refresh();ShowLayers(false);}};
  lane.LostMouseCapture+=(s,e)=>{clearDrag();dragLayer=null;changedLayer=false;movingKey=null;dragGain=null;dragColor=null;};
  lane.PreviewMouseWheel+=(s,e)=>{var z=W<Slider>("Zoom");double x=e.GetPosition(scroll).X,t=e.GetPosition(lane).X/scale;
  if(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset-e.Delta*2);
  else{z.Value*=e.Delta>0?1.25:.8;scroll.ScrollToHorizontalOffset(t*scale-x);}e.Handled=true;};
 }
}
