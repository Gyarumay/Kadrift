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

 void BindTools(){
  Click("ShortFiles",ExportShorts);
  Click("Subtitles",()=>{if(busy)return;if(loaded==null||assets[loaded].still)ChooseStudio();else{Stop();new Studio(win,loaded).ShowDialog();}});Click("ReplaceClip",()=>ReplaceMedia(null));Click("TimelineAuto",()=>{if(busy)return;string f=selected!=null?selected.file:loaded;if(f==null||assets[f].still){ChooseStudio();return;}Stop();new Studio(win,f).ShowDialog();});Click("Studio",ChooseStudio);
  Click("ShortsTools",ShortsPanel);Click("Moments",Moments);
  Click("GameFX",GamePanel);Click("ProxySettings",ProxySettings);
 }
 void DrawBeats(double width){
  if(p.bpm<30||p.bpm>300||scale<=0)return;
  double step=60*scale/p.bpm;
  if(step<3)step*=Math.Ceiling(3/step);
  for(double x=Math.Floor(scroll.HorizontalOffset/step)*step;x<Math.Min(width,scroll.HorizontalOffset+scroll.ViewportWidth+step);x+=step)
   Block(lane,x,0,1,24,"#BE98FF").IsHitTestVisible=false;
 }
 static double Rate(Clip c){return c.speed>=.25&&c.speed<=1?c.speed:1;}
 static string StretchTime(Clip c){return Rate(c)==1?"":"setpts=(PTS-STARTPTS)/"+F(Rate(c))+",";}
 static string Tempo(Clip c){double r=Rate(c);return r==1?"":r<.5?",atempo=0.5,atempo="+F(r*2):",atempo="+F(r);}
 double SourceLimit(){return assets[loaded].duration/Rate(current);}
 string ClipInput(Clip c,double start,double len){return MediaInput(c.file,start*Rate(c),len*Rate(c));}
 static void Retiming(Clip c,double speed){
  double factor=Rate(c)/speed;c.start*=factor;c.end*=factor;c.speed=speed;
  foreach(var q in c.game.Concat(c.model))q.t*=factor;
  foreach(var q in c.colors)q.t*=factor;
  foreach(var q in c.levels)q.t*=factor;
 }
 static double Beat(double t,double bpm){return bpm<=0?t:Math.Round(t*bpm/60)*60/bpm;}
 void AlignBeat(int i){
  if(i<1||p.bpm<=0)return;
  var prev=p.clips[i-1];double delta=Snap(Beat(Start(i),p.bpm))-Start(i);
  if(prev.end+delta>assets[prev.file].duration/Rate(prev))delta-=60/p.bpm;
  if(prev.Length()+delta>p.Overlap(i)+p.Overlap(i-1)+Step)prev.end+=delta;
 }
 void Speed(double speed,bool whole,double seconds){
  var c=current;if(assets[c.file].still)throw new Exception("Выберите видео.");
  int i=p.sel;double from=whole?c.start:Now(),to=whole?c.end:Math.Min(c.end,from+seconds);
  if(from-c.start<Step)from=c.start;if(c.end-to<Step)to=c.end;
  if(to-from<Step)throw new Exception("Слишком короткий диапазон.");
  Change();double before=p.Total(),boundary=Start(i)+to-c.start;
  var middle=c.Clone();middle.start=from;middle.end=to;
  if(to<c.end){var tail=c.Clone();tail.start=to;tail.transition="";p.clips.Insert(i+1,tail);}
  if(from>c.start){c.end=from;middle.transition="";p.clips.Insert(++i,middle);}
  else p.clips[i]=middle;
  Retiming(middle,speed);double shift=p.Total()-before;
  foreach(var l in p.layers)if(l.start>=boundary-.001)l.start+=shift;
  for(int j=0;j<p.marks.Count;j++)if(p.marks[j]>=boundary-.001)p.marks[j]+=shift;
  selected=null;Select(i,0);Info("Скорость "+F(speed*100)+" %   •   "+TC(p.Total()));
 }
 void Impact(bool shake){
  double start=Now(),length=Math.Min(shake?.42:.65,current.end-start);
  if(length<Step*4)throw new Exception("Поставьте курсор раньше конца клипа.");
  var q=Read(false);Change();current.fit=false;
  var keys=current.game;keys.RemoveAll(k=>k.t>=start&&k.t<=start+length);
  int n=shake?10:4;
  for(int i=0;i<=n;i++){
   var k=q.Copy();k.t=start+length*i/n;
   if(i>0&&i<n){
    k.z=Math.Min(1200,q.z*(shake?1.12:1.32));
    if(shake){k.x+=i%2==0?2:-2;k.y+=i%3-1;}
   }
   keys.Add(k);
  }
  keys.Sort((a,b)=>a.t.CompareTo(b.t));Refresh();
 }
 void AnchorCuts(double bpm){
  Change();p.bpm=bpm;for(int i=1;i<p.clips.Count;i++)AlignBeat(i);Select(p.sel,0);
 }
 void GamePanel(){
  if(!p.clips.Contains(current)){Info("Выберите клип на V1");return;}
  Stop();StackPanel body;var dialog=Form("Игровые эффекты",out body);
  Command(body,"Punch-in • быстрый наезд",()=>{Impact(false);dialog.Close();});
  Command(body,"Тряска кадра",()=>{Impact(true);dialog.Close();});
  var speed=Range(body,"Скорость, %",25,100,Rate(current)==1?50:Math.Round(100*Rate(current)));
  var whole=new CheckBox{Content="Весь выбранный клип",Foreground=Brushes.White,IsChecked=true};body.Children.Add(whole);
  var length=Range(body,"От курсора, секунд",1,60,2);length.IsEnabled=false;
  whole.Click+=(s,e)=>length.IsEnabled=whole.IsChecked!=true;
  Command(body,"Применить скорость со сдвигом",()=>{Speed(speed.Value/100,whole.IsChecked==true,length.Value);dialog.Close();});
  var beat=Range(body,"BPM",30,300,p.bpm>0?p.bpm:120);
  Command(body,"Привязать стыки и переходы",()=>{
   AnchorCuts(beat.Value);dialog.Close();
  });
  Command(body,"Отключить сетку",()=>{Change();p.bpm=0;Timeline();dialog.Close();});
 }
}
