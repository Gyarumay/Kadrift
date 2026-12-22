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
 void AtGraph(double time){
  srcTime=time;if(!srcMode)pos=Start(p.sel)+time-current.start;
  Load(current,time);Sync();Clock();DrawGraph();
 }
 double GraphTime(double x){return Clamp(Snap(current.start+Clamp((x-8)/Math.Max(1,W<Canvas>("Graph").ActualWidth-16),0,1)*current.Length()),current.start,current.end-.001);}
 double AxisVal(Pose q){return axis==0?q.z:axis==1?q.x:q.y;}
 double ShownAxis(Pose q){
  var r=FromPose(current,activeFace,q);
  return axis==0?q.z:axis==1?(r.Left+r.Width*.5)*100:(r.Top+r.Height*.5)*100;
 }
 void SetAxis(Pose q,double y){
  double low=axis==0?100:0;double v=Math.Round(low+Clamp((100-y)/92,0,1)*(topScale-low));
  if(axis==0)q.z=v;else if(axis==1)q.x=v;else q.y=v;
 }
 void DrawGraph(){
  var g=W<Canvas>("Graph");double w=g.ActualWidth;
  if(w<22||!wideCurve&&W<StackPanel>("FramePanel").Visibility!=Visibility.Visible)return;
  g.Children.Clear();
  for(int j=0;j<3;j++)Shade((wideCurve?"Wide":"Axis")+j,j==axis);
  if(loaded==null||current.Length()<=0){Text("GraphVal","");Text("CurveNumber","");Text("CurveTarget","");return;}
  double low=axis==0?100:0;var keys=KeysOf(current,activeFace);
  var now=Read(activeFace);
  if(dragging==null)topScale=axis==0?Math.Min(1200,Math.Max(200,Math.Ceiling((keys.Select(k=>k.z).DefaultIfEmpty(now.z).Max()+15)/50)*50)):100;
  Func<double,double> xx=t=>8+(w-16)*(t-current.start)/current.Length();
  Func<double,double> yy=v=>100-92*(v-low)/(topScale-low);
  for(int n=0;n<5;n++){
   Block(g,8,8+23*n,w-16,1,"#30253C");Block(g,8+(w-16)*n/4,8,1,92,"#30253C");
  }
  if(wideCurve){
   Text("CurveTarget",(srcMode?"Исходник":"Клип "+(p.sel+1))+"   ·   "+(activeFace?"Модель":"Кадр"));
   B("CurvePoint").Content=Nearby(activeFace)==null?"◇   Ключ    K":"◆   Убрать    K";
   int ticks=Math.Max(4,(int)w/110);
   for(int a=0;a<ticks;a++){
    double gx=8+(w-16)*a/ticks;
    Block(g,gx,0,1,108,"#34264A");
    Label(g,Short(current.Length()*a/ticks),gx+5,4,"#B4A5C8",90);
   }
  }
  var pts=new PointCollection();var full=FromPose(current,activeFace,100,50,50);
  int sampleCount=wideCurve?360:100;
  for(int n=0;n<=sampleCount;n++){
   double t=current.start+current.Length()*n/sampleCount;
   var rect=At(current,activeFace,t);
   double a=axis==0?100*full.Width/rect.Width:axis==1?100*(rect.Left+rect.Width*.5):100*(rect.Top+rect.Height*.5);
   pts.Add(new Point(xx(t),yy(a)));
  }
  g.Children.Add(new System.Windows.Shapes.Polyline{Points=pts,Stroke=Ink("#C18AFF"),StrokeThickness=1.6});
  Block(g,xx(Now()),0,1,108,"#FF74A9");
  foreach(var key in keys.Where(k=>k.t>=current.start&&k.t<current.end)){
   var dot=Block(g,xx(key.t)-4,yy(ShownAxis(key))-4,8,8,"#FFCB77");
   dot.RenderTransform=new RotateTransform(45,4,4);dot.Cursor=Cursors.SizeAll;dot.ToolTip=TC(key.t)+"   "+F(ShownAxis(key));
   dot.MouseLeftButtonDown+=(s,e)=>{Stop();e.Handled=true;Change();dragging=key;g.CaptureMouse();AtGraph(key.t);};
  }
  Text(wideCurve?"CurveNumber":"GraphVal",F(Math.Round(ShownAxis(dragging??Nearby(activeFace)??now),1))+" %");
 }
 bool activeFace=true,onlyActive=false;
 static List<Pose> KeysOf(Clip c,bool face){return face?c.model:c.game;}
 double Now(){return Clamp(srcTime,current.start,Math.Max(current.start,current.end-.001));}
 Rect FromPose(Clip c,bool face,double z,double x,double y){
  if(!face&&Fitted(c))return new Rect(0,0,1,1);
  var a=assets[c.file];double ratio=100*Aspect/Math.Max(1,face?c.opt[0]:Keyed(c)?100:100-c.opt[0])*a.h/a.w;
  double w=Math.Min(1,ratio)*100/z,h=Math.Min(1,1/ratio)*100/z;
  return new Rect(Clamp(x/100-w/2,0,Math.Max(0,1-w)),Clamp(y/100-h/2,0,Math.Max(0,1-h)),w,h);
 }
 Rect FromPose(Clip c,bool face,Pose q){return FromPose(c,face,q.z,q.x,q.y);}
 Rect At(Clip c,bool face,double t){
  var list=KeysOf(c,face);int k=face?1:4;
  if(list.Count==0)return FromPose(c,face,c.opt[k],c.opt[k+1],c.opt[k+2]);
  if(t<=list[0].t)return FromPose(c,face,list[0]);
  for(int j=1;j<list.Count;j++){
   var l=list[j-1];var r=list[j];if(t>r.t)continue;
   var a=FromPose(c,face,l);var b=FromPose(c,face,r);
   double f=(t-l.t)/(r.t-l.t);f=EaseValue(c,f);
   return new Rect(a.X+(b.X-a.X)*f,a.Y+(b.Y-a.Y)*f,a.Width+(b.Width-a.Width)*f,a.Height+(b.Height-a.Height)*f);
  }
  return FromPose(c,face,list.Last());
 }
 Rect Box(Clip c,bool face){return At(c,face,Now());}
 Pose Read(bool face){
  var r=Box(current,face);var full=FromPose(current,face,100,50,50);
  return new Pose{t=Now(),z=100*full.Width/r.Width,x=100*(r.X+r.Width/2),y=100*(r.Y+r.Height/2)};
 }
 Pose Nearby(bool face){return KeysOf(current,face).FirstOrDefault(q=>Math.Abs(q.t-Now())<Step*.5);}
 void Store(bool face,Pose q,bool force=false){
  if(!face)current.fit=false;
  if(loaded==null)return;
  var list=KeysOf(current,face);int k=face?1:4;
  q.z=Clamp(q.z,100,1200);q.x=Clamp(q.x,0,100);q.y=Clamp(q.y,0,100);
  if(list.Count>0||force){
   var old=Nearby(face);
   if(old!=null){q.t=old.t;list.Remove(old);}else q.t=Now();
   list.Add(q);list.Sort((a,b)=>a.t.CompareTo(b.t));
   if(old==null)Timeline();
  }else{current.opt[k]=q.z;current.opt[k+1]=q.x;current.opt[k+2]=q.y;}
 }
 void FocusLayer(bool f){
  if(f&&current.opt[0]==0){Change();current.opt[0]=32;}
  activeFace=f;Sync();
 }
 void MotionUI(){
  if(current.opt[0]==0)activeFace=false;
  Shade("Game",!activeFace);Shade("Model",activeFace);
  Shade("Isolate",onlyActive);
  CurveUI();DrawGraph();
  Text("AnimTitle",(activeFace?"Модель":"Кадр")+"   /   ключей "+KeysOf(current,activeFace).Count);
  B("Key").Content=Nearby(activeFace)==null?"◇  Ключ":"◆  Убрать";
  B("Key").Foreground=Ink(Nearby(activeFace)==null?"#E7E5F8":"#FFD683");
 }
 void Keyframe(){
  if(loaded==null)return;Stop();Change();
  var q=Read(activeFace);var near=Nearby(activeFace);var ks=KeysOf(current,activeFace);
  if(near==null)Store(activeFace,q,true);
  else {ks.Remove(near);if(ks.Count==0)Store(activeFace,q);}
  Sync();Timeline();Info("После первого ключа перемещайте курсор по клипу и меняйте рамку. Новые ключи появятся автоматически.");
 }
 void Jump(int dir){
  if(loaded==null)return;
  var q=KeysOf(current,activeFace).Where(a=>a.t>=current.start&&a.t<current.end&&(a.t-Now())*dir>Step*.5).OrderBy(a=>Math.Abs(a.t-Now())).FirstOrDefault();
  if(q==null)return;Stop();
  if(p.clips.Contains(current))Seek(Start(p.sel)+q.t-current.start);
  else{Load(current,q.t);Clock();}
 }
 void Layout(){
  var area=W<Grid>("ProgramArea");var portrait=W<Grid>("Portrait");
  double w=Math.Min(area.ActualWidth,area.ActualHeight*Aspect);portrait.Width=w;portrait.Height=w/Aspect;lower.Stretch=Fitted(current)?Stretch.Uniform:Stretch.Fill;
  ShowZone(w,portrait.Height);
  W<Border>("Safe").Margin=p.kind==0?new Thickness(w*.07,w*.16,w*.15,w*.34):new Thickness(w*.05,portrait.Height*.05,w*.05,portrait.Height*.05);
  var sb=W<Grid>("SourceBox");sb.Visibility=loaded==null?Visibility.Hidden:Visibility.Visible;
  W<TextBlock>("Empty").Visibility=loaded==null?Visibility.Visible:Visibility.Collapsed;
  W<R>("Top").Visibility=W<R>("Bottom").Visibility=loaded==null?Visibility.Hidden:Visibility.Visible;
  W<Canvas>("Words").Visibility=loaded==null?Visibility.Hidden:Visibility.Visible;
  var seam=W<Border>("Seam");seam.Visibility=loaded!=null&&current.opt[0]>0?Visibility.Visible:Visibility.Collapsed;
  if(loaded==null)return;
  var a=assets[loaded];var sa=W<Grid>("SourceArea");double sw=Math.Min(sa.ActualWidth,sa.ActualHeight*a.w/a.h),sh=sw*a.h/a.w;sb.Width=sw;sb.Height=sh;
  var overlay=W<Canvas>("Overlay");overlay.Children.Clear();
  double split=portrait.Height*current.opt[0]/100;
  W<R>("Bottom").Margin=new Thickness(0,Keyed(current)?0:split,0,0);W<R>("Top").Height=split;seam.Margin=new Thickness(0,Math.Max(0,split-5),0,0);
  foreach(bool face in new[]{!activeFace,activeFace}){
   if(face&&current.opt[0]==0)continue;Rect r=Box(current,face);
   (face?upper:lower).Viewbox=r;
   bool selected=face==activeFace;
   if(!selected&&onlyActive)continue;
   var color=Ink(face?"#64E7BE":"#C493FF");
   var outline=new R{Width=r.Width*sw,Height=r.Height*sh,StrokeThickness=selected?2:1,Stroke=color};
   if(!selected)outline.StrokeDashArray=new DoubleCollection{6,3};
   Put(overlay,outline,r.X*sw,r.Y*sh);
   var marker=new Border{Background=Ink("#DA101522"),CornerRadius=new CornerRadius(6),Padding=new Thickness(6,2,6,2),IsHitTestVisible=false,
    Child=new TextBlock{Text=face?"2  Модель":"1  Кадр",Foreground=color,FontSize=11,FontWeight=FontWeights.SemiBold}};
   Put(overlay,marker,r.X*sw+6,r.Y*sh+6);
   if(selected)foreach(double dx in new[]{r.Left,r.Right})foreach(double dy in new[]{r.Top,r.Bottom}){
    var knob=Block(overlay,Clamp(dx*sw-5,0,Math.Max(0,sw-10)),Clamp(dy*sh-5,0,Math.Max(0,sh-10)),10,10,"#FFFFFF");
    knob.RadiusX=knob.RadiusY=5;knob.Stroke=Ink("#121D32");knob.StrokeThickness=1;
   }
  }
  MarkShape(overlay,sw,sh);ApplyMatte();Caption(W<Canvas>("Words"),current,w,Now(),false);
 }
 Rect Pixels(Grid sb,bool face){var r=Box(current,face);return new Rect(r.X*sb.Width,r.Y*sb.Height,r.Width*sb.Width,r.Height*sb.Height);}
 int Corner(Rect r,Point pt){
  bool x=Math.Abs(pt.X-r.Left)<12,y=Math.Abs(pt.Y-r.Top)<12;
  if(!x&&Math.Abs(pt.X-r.Right)>=12||!y&&Math.Abs(pt.Y-r.Bottom)>=12)return -1;
  return (x?0:1)+(y?0:2);
 }
 void ZoomLayer(bool face,int delta){
  if(loaded==null)return;Stop();Change();activeFace=face;var q=Read(face);
  q.z*=Math.Pow(1.09,delta/120.0);Store(face,q);Sync();
 }
 void DragFrames(){
  var sb=W<Grid>("SourceBox");Point anchor=new Point(),pivot=new Point();Pose start=null;int corner=-1;bool marquee=false;
  sb.MouseLeftButtonDown+=(s,e)=>{
   if(loaded==null)return;Stop();anchor=e.GetPosition(sb);
   marquee=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
   if(marquee){Change();activeFace=true;if(current.opt[0]<5)current.opt[0]=42;sb.CaptureMouse();return;}
   var r=Pixels(sb,activeFace);corner=Corner(r,anchor);
   if(corner<0&&!onlyActive&&current.opt[0]>0&&Pixels(sb,!activeFace).Contains(anchor)&&(!r.Contains(anchor)||Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))){
    activeFace=!activeFace;r=Pixels(sb,activeFace);corner=Corner(r,anchor);
   }
   Change();start=Read(activeFace);
   if(corner>=0)pivot=new Point((corner&1)==0?r.Right:r.Left,(corner&2)==0?r.Bottom:r.Top);
   else if(!r.Contains(anchor)){start.x=100*anchor.X/sb.Width;start.y=100*anchor.Y/sb.Height;Store(activeFace,start.Copy());start=Read(activeFace);}
   Sync();sb.CaptureMouse();
  };
  sb.MouseMove+=(s,e)=>{
   if(loaded==null)return;var pt=e.GetPosition(sb);
   if(!sb.IsMouseCaptured){int hit=Corner(Pixels(sb,activeFace),pt);sb.Cursor=hit<0?Cursors.SizeAll:hit==0||hit==3?Cursors.SizeNWSE:Cursors.SizeNESW;return;}
   if(marquee){
    double px=Clamp(pt.X,0,sb.Width),py=Clamp(pt.Y,0,sb.Height);
    double width=Math.Abs(px-anchor.X)/sb.Width,height=Math.Abs(py-anchor.Y)/sb.Height;
    if(width<.008||height<.008)return;
    var a=assets[loaded];double aspect=width*a.w/(height*a.h);
    current.opt[0]=Math.Round(Clamp(100*Aspect/aspect,8,75));
    var all=FromPose(current,true,100,50,50);
    Store(true,new Pose{x=50*(px+anchor.X)/sb.Width,y=50*(py+anchor.Y)/sb.Height,z=100/Math.Max(width/all.Width,height/all.Height)});
    Sync();return;
   }
   var q=start.Copy();var v=pt-anchor;
   if(corner<0){q.x+=100*v.X/sb.Width;q.y+=100*v.Y/sb.Height;}
   else{
    var full=FromPose(current,activeFace,100,50,50);double ww=full.Width*sb.Width,hh=full.Height*sb.Height;
    int sx=(corner&1)==0?-1:1,sy=(corner&2)==0?-1:1;
    double factor=Clamp(100/start.z+(v.X*sx*ww+v.Y*sy*hh)/(ww*ww+hh*hh),1.0/12,1);
    q.z=100/factor;q.x=100*(pivot.X+sx*ww*factor/2)/sb.Width;q.y=100*(pivot.Y+sy*hh*factor/2)/sb.Height;
   }
   Store(activeFace,q);Sync();
  };
  sb.MouseLeftButtonUp+=(s,e)=>sb.ReleaseMouseCapture();
  sb.MouseWheel+=(s,e)=>{ZoomLayer(activeFace,e.Delta);e.Handled=true;};
  sb.MouseRightButtonDown+=(s,e)=>{if(current.opt[0]>0)FocusLayer(!activeFace);};
  foreach(string id in new[]{"Top","Bottom"}){
   bool face=id=="Top";var el=W<R>(id);el.Cursor=Cursors.SizeAll;Rect orig=new Rect();
   el.MouseLeftButtonDown+=(s,e)=>{if(loaded==null)return;Stop();Change();activeFace=face;anchor=e.GetPosition(el);orig=Box(current,face);start=Read(face);Sync();el.CaptureMouse();};
   el.MouseMove+=(s,e)=>{if(!el.IsMouseCaptured)return;var delta=e.GetPosition(el)-anchor;var q=start.Copy();
    q.x-=100*orig.Width*delta.X/el.ActualWidth;q.y-=100*orig.Height*delta.Y/el.ActualHeight;Store(face,q);Sync();};
   el.MouseLeftButtonUp+=(s,e)=>el.ReleaseMouseCapture();
   el.MouseWheel+=(s,e)=>{ZoomLayer(face,e.Delta);e.Handled=true;};
  }
  var seam=W<Border>("Seam");var display=W<Grid>("Portrait");
  seam.MouseLeftButtonDown+=(s,e)=>{Stop();Change();seam.CaptureMouse();};
  seam.MouseMove+=(s,e)=>{if(seam.IsMouseCaptured){current.opt[0]=Clamp(Math.Round(e.GetPosition(display).Y*100/display.Height),5,80);Sync();}};
  seam.MouseLeftButtonUp+=(s,e)=>seam.ReleaseMouseCapture();
 }
 bool editingCaption;
 string MotionExpr(Clip c,bool face,Func<Rect,double> prop){
  var ks=KeysOf(c,face);var val=ks.Select(q=>prop(FromPose(c,face,q))).ToArray();
  string expr=F(val[0]);
  for(int j=1;j<ks.Count;j++){
   var l=ks[j-1];var r=ks[j];double delta=val[j]-val[j-1];
   if(Math.Abs(delta)<.0000001)continue;
   string u="clip((on/"+FPS+"+"+F(c.start)+"-"+F(l.t)+")/"+F(r.t-l.t)+",0,1)";
   u=EaseExpr(c,u);
   expr+="+"+F(delta)+"*"+u;
  }
  return "("+expr+")";
 }
 string MotionCrop(Clip c,bool face,int w,int h,string label){
  string x="W*"+MotionExpr(c,face,r=>r.Left),y="H*"+MotionExpr(c,face,r=>r.Top);
  string right="W*"+MotionExpr(c,face,r=>r.Right),bottom="H*"+MotionExpr(c,face,r=>r.Bottom);
  return "fps="+FPS+",perspective=eval=frame:x0='"+x+"':y0='"+y+"':x1='"+right+"':y1='"+y+"':x2='"+x+"':y2='"+bottom+"':x3='"+right+"':y3='"+bottom+"',scale="+w+":"+h+",setsar=1["+label+"]";
 }
}
