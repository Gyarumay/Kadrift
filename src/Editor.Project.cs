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
public class MixKey{public double t,db,bed;public MixKey Copy(){return (MixKey)MemberwiseClone();}}

public class Pose{
 public double t,x,y,z;
 public Pose Copy(){return (Pose)MemberwiseClone();}
}
public class GradeKey{public double t,b,c,s;public GradeKey Copy(){return (GradeKey)MemberwiseClone();}}
public class Clip{
 public double speed=1;
 public bool shortFile;
 public double lastTop=32,seconds=.5;
 public string transition="";
 public bool fit;
 public List<double> mask=new List<double>();
 public int cut,keyRGB=65280;
 public double tolerance=18,feather=8,warm;
 public bool sepia,negative,edges,grain,pixel,trail;
 public List<GradeKey> colors=new List<GradeKey>();public int curve;
 public List<MixKey> levels=new List<MixKey>();
 public int stream=-1;
 public double db,bed,pan,bass,treble,attack,release,brightness,contrast=100,saturation=100,blur,sharp;
 public bool muted,compressor,lowcut,clean,smoothAudio=true,vignette,flip;
 public List<Pose> game=new List<Pose>(),model=new List<Pose>();
 public bool ease=true,fade=false,plate=true,gold=false;
 public string caption="";
 public double font=72,alpha=100,angle=0,cx=50,cy=65;
 public string file;
 public double start,end;
 public double[] opt={32,320,80,35,100,50,50,100};
 public double Length(){return end-start;}
 public Clip Clone(){var c=(Clip)MemberwiseClone();c.mask=mask.ToList();c.opt=(double[])opt.Clone();c.colors=colors.Select(k=>k.Copy()).ToList();c.levels=levels.Select(a=>a.Copy()).ToList();c.game=game.Select(a=>a.Copy()).ToList();c.model=model.Select(a=>a.Copy()).ToList();return c;}
}
 public class Layer{
  public string file;
  public int track;
  public double start,offset,duration,width=85,x=50,y=50,opacity=100,gain;
  public Layer Copy(){return (Layer)MemberwiseClone();}
  public double End(){return start+duration;}
 }
public class Project{
 public double bpm;
 public List<double> marks=new List<double>();
 public List<Layer> layers=new List<Layer>();
 public int fps=30,rows=2;
 public double offset,musicFade,master=100;public bool duck,quiet;
 public List<string> files=new List<string>();
 public List<Clip> clips=new List<Clip>();
 public int width=1080;
 public double level=15;
 public string music;
 public int sel;
 public int kind;
 public int W(){return kind==1?width*16/9:width;}
 public int H(){return kind==0?width*16/9:width;}
 public double Overlap(int i){
  if(i<1||i>=clips.Count||string.IsNullOrEmpty(clips[i].transition))return 0;
  double limit=Math.Min(clips[i-1].Length(),clips[i].Length())*.45;
  double rate=fps==60?60:30;
  return Math.Floor(Math.Min(limit,Math.Min(2,Math.Max(.1,clips[i].seconds)))*rate+.00001)/rate;
 }
 public double Span(int i){return clips[i].Length()-Overlap(i+1);}
 public double AtTime(int i){double t=0;for(int j=0;j<i&&j<clips.Count;j++)t+=Span(j);return t;}
 public double Total(){return AtTime(clips.Count);}
}
class Asset{
 public double fps;public string proxy;public BitmapImage proxyPic;
 public double duration;
 public int w,h;
 public bool still,audio;public int tracks;
 public BitmapImage pic;
 public byte[] wave;
}
partial class Editor{
 string State(){return js.Serialize(p);}
 void Change(){var s=State();if(undo.Count==0||undo.Peek()!=s)undo.Push(s);redo.Clear();}
 void History(bool back){
  var a=back?undo:redo;var b=back?redo:undo;if(a.Count==0)return;
  double hold=pos;b.Push(State());p=js.Deserialize<Project>(a.Pop());Restore();if(p.clips.Count>0)Seek(hold);
 }
 void Error(string msg){MessageBox.Show(win,msg,"Kadrift",MessageBoxButton.OK,MessageBoxImage.Warning);}
 bool Confirm(){
  if(State()==clean)return true;
  var r=MessageBox.Show(win,"Сохранить изменения проекта?","Kadrift",MessageBoxButton.YesNoCancel);
  return r==MessageBoxResult.No||r==MessageBoxResult.Yes&&Save(false);
 }
 static bool IsLegacy(string path){return path!=null&&path.EndsWith(".framecut",StringComparison.OrdinalIgnoreCase);}
 static bool IsProject(string path){return IsLegacy(path)||path.EndsWith(".kadrift",StringComparison.OrdinalIgnoreCase);}
 bool Save(bool choose){
  if(choose||projectPath==null||IsLegacy(projectPath)){
   var d=new SaveFileDialog{Filter="Проект Kadrift|*.kadrift",FileName=projectPath==null?"Мой монтаж":Path.GetFileNameWithoutExtension(projectPath),DefaultExt=".kadrift",AddExtension=true};
   if(d.ShowDialog(win)!=true)return false;projectPath=d.FileName;
  }
  try{var s=State();File.WriteAllText(projectPath,s);clean=s;Refresh();Info("Проект сохранён   •   "+projectPath);return true;}catch(Exception e){Error(e.Message);return false;}
 }
 async void Open(string file){
  if(busy||!Confirm())return;
  if(file==null){var d=new OpenFileDialog{Filter="Проекты Kadrift и Framecut|*.kadrift;*.framecut|Kadrift|*.kadrift|Framecut|*.framecut"};if(d.ShowDialog(win)!=true)return;file=d.FileName;}
  busy=true;Stop();
  try{
   var temp=js.Deserialize<Project>(File.ReadAllText(file));if(temp.files.Any(x=>!Path.IsPathRooted(x)||new Uri(x).IsUnc||!new Uri(x).IsFile))throw new Exception("Проект должен ссылаться на локальные файлы.");
   foreach(var f in temp.files){if(!File.Exists(f))throw new Exception("Не найден исходник: "+f);await LoadAsset(f);}
   if(temp.marks==null||temp.kind<0||temp.kind>2||temp.clips.Any(c=>!transitions.Contains(c.transition))||temp.rows<1||temp.rows>6||temp.layers.Any(l=>!temp.files.Contains(l.file)||l.track<0||l.track>=temp.rows||l.duration<=0||l.width<1||l.width>210)||temp.clips.Any(c=>c.mask.Count%2!=0||c.curve<0||c.curve>3)||temp.width!=720&&temp.width!=1080||temp.music!=null&&!temp.files.Contains(temp.music)||temp.clips.Any(c=>!temp.files.Contains(c.file)||c.opt.Length!=8||c.Length()<=0||assets[c.file].w==0))throw new Exception("Повреждён проект");
   projectPath=file;p=temp;undo.Clear();redo.Clear();Restore();clean=State();Refresh();Info("Проект открыт");
  }catch(Exception e){Error(e.Message);}finally{busy=false;}
 }
 void Restore(){
  fileFilter=0;W<TextBox>("Search").Clear();
  selected=null;polygon=pickColor=false;Stop();CancelLayers();W<Image>("Inserts").Source=null;Music();Bin();pos=0;
  if(p.clips.Count>0)Select( Math.Max(0,Math.Min(p.sel,p.clips.Count-1)),0);
  else{current=new Clip();CancelDecoder();Silence();loaded=null;srcMode=false;screen=null;source.ImageSource=upper.ImageSource=lower.ImageSource=null;srcTime=0;Refresh();}
 }
}
