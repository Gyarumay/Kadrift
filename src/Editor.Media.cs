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
 ContextMenu MediaMenu(Action replace,Action remove){
  var menu=new ContextMenu();
  var a=new MenuItem{Header="Заменить…"};a.Click+=(s,e)=>replace();
  var b=new MenuItem{Header="Удалить"};b.Click+=(s,e)=>remove();
  menu.Items.Add(a);menu.Items.Add(b);return menu;
 }
 void RemoveMedia(string file){
  if(busy)return;
  Stop();
  if(MessageBox.Show(win,"Убрать «"+Name(file)+"» из проекта и все его фрагменты с таймлайна? Связанные участки верхних дорожек тоже будут вырезаны. Файл останется на диске.","Удаление из проекта",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  Change();p.files.Remove(file);if(p.music==file)p.music=null;
  p.layers.RemoveAll(l=>l.file==file);
  for(int i=p.clips.Count-1;i>=0;i--)if(p.clips[i].file==file)RemoveSpan(i);
  p.sel=Math.Max(0,Math.Min(p.sel,p.clips.Count-1));Restore();Info("Убрано из проекта   •   Ctrl+Z — отменить");
 }
 async void ReplaceMedia(string file){
  if(busy)return;
  bool all=file!=null;
  if(!all&&selected==null&&p.clips.Count==0){Info("Выберите фрагмент на таймлайне");return;}
  Stop();var layer=selected;
  string old=all?file:layer!=null?layer.file:p.clips[p.sel].file;
  var dialog=new OpenFileDialog{Title=all?"Заменить во всём проекте":"Заменить выбранный фрагмент",Filter=assets[old].w==0?"Звук|*.mp3;*.wav;*.m4a;*.aac;*.flac;*.ogg":"Видео и фото|*.mp4;*.mov;*.mkv;*.avi;*.webm;*.m4v;*.png;*.jpg;*.jpeg;*.bmp;*.webp"};
  if(dialog.ShowDialog(win)!=true)return;
  string next=dialog.FileName;if(String.Equals(old,next,StringComparison.OrdinalIgnoreCase))return;
  busy=true;win.IsEnabled=false;
  try{
   await LoadAsset(next);var a=assets[next];
   if((a.w==0)!=(assets[old].w==0)||a.duration<Step)throw new Exception("Выберите другой файл того же типа.");
   Change();
   ApplyReplacement(old,next,all,layer);
   Restore();if(!all&&layer!=null){Seek(layer.start);Pick(layer);}
   else if(all&&a.w>0&&!p.clips.Any(c=>c.file==next)){current=Fresh(next);srcMode=true;Load(current,0);Refresh();}
   Info("Замена выполнена   •   Ctrl+Z — отменить");
  }catch(Exception ex){Error(ex.Message);}finally{busy=false;win.IsEnabled=true;}
 }

 void ApplyReplacement(string old,string next,bool all,Layer layer){
   var a=assets[next];
   if(all){p.files.Remove(old);if(p.music==old)p.music=next;}
   if(!p.files.Contains(next))p.files.Add(next);
   foreach(var c in p.clips.Where(c=>all?c.file==old:layer==null&&c==p.clips[p.sel])){
    double len=c.Length();bool whole=c.start==0&&Math.Abs(c.end*Rate(c)-assets[old].duration)<Step;
    c.file=next;c.stream=-1;
    double limit=a.duration/Rate(c);if(!all||a.still||c.start>=limit-Step)c.start=0;
    c.end=a.still?len:whole?limit:Math.Min(limit,c.start+len);
   }
   foreach(var l in p.layers.Where(l=>all?l.file==old:l==layer)){
    l.file=next;if(!all||a.still||l.offset>=a.duration-Step)l.offset=0;
    if(!a.still)l.duration=Math.Min(l.duration,a.duration-l.offset);
   }
 }
 void RemoveSpan(int i){
   double from=Start(i),to=from+p.Span(i);
   foreach(var layer in p.layers.ToArray()){
    if(layer.End()<=from)continue;
    if(layer.start>=to){layer.start-=to-from;continue;}
    double end=layer.End(),oldStart=layer.start;
    if(end>to){
     var tail=layer.Copy();tail.duration=end-to;tail.start=from;
     if(!assets[tail.file].still)tail.offset+=to-oldStart;p.layers.Add(tail);
    }
    if(oldStart<from)layer.duration=from-oldStart;else p.layers.Remove(layer);
   }
   p.clips.RemoveAt(i);if(p.clips.Count==0)p.layers.Clear();
 }
}
