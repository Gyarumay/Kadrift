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

 // Width, height, top, bottom, left, right, extra right column, column bottom from base.
 static readonly double[][] Zones={
  new double[]{1080,1920,288,672,48,192,0,0},
  new double[]{720,1280,160,440,80,80,120,720},
  new double[]{100,100,14,35,6,6,0,0}
 };
 int guide;
 void ShowZone(double width,double height){
  var canvas=W<Canvas>("SocialZones");canvas.Children.Clear();
  if(p.kind!=0||guide==0||loaded==null)return;
  var a=Zones[guide-1];double sx=width/a[0],sy=height/a[1];
  Action<double,double,double,double> shade=(x,y,w,h)=>{
   var box=new Border{Background=Ink("#59F56481"),Width=w*sx,Height=h*sy};
   Canvas.SetLeft(box,x*sx);Canvas.SetTop(box,y*sy);canvas.Children.Add(box);
  };
  shade(0,0,a[4],a[1]);shade(a[0]-a[5],0,a[5],a[1]);
  double inside=a[0]-a[4]-a[5];
  shade(a[4],0,inside,a[2]);shade(a[4],a[1]-a[3],inside,a[3]);
  if(a[6]>0)shade(a[0]-a[5]-a[6],a[1]-a[7],a[6],a[7]-a[3]);
 }
 static void ApplyFrames(Clip c,double[] values){
  if(values==null||values.Length!=7||values.Any(x=>double.IsNaN(x)||double.IsInfinity(x))||values[1]<=0||values[4]<=0)
   throw new InvalidDataException("Проверьте параметры шаблона.");
  Array.Copy(values,c.opt,7);
 }
 void ShortsPanel(){
  if(p.kind!=0||loaded==null){Info("Выберите клип в проекте 9:16");return;}
  Stop();StackPanel body;var dialog=Form("Shorts • раскладка и зоны",out body);
  var combo=Choices(body,new[]{"Зоны выключены","YouTube Shorts","TikTok","Reels"},guide);
  combo.SelectionChanged+=(s,e)=>{guide=combo.SelectedIndex;Layout();};
  var layouts=ReadSetting("shorts",new Dictionary<string,double[]>());
  var name=new ComboBox{IsEditable=true,ItemsSource=layouts.Keys.ToArray(),Text="Моя раскладка",Margin=new Thickness(2,8,2,8)};
  body.Children.Add(name);
  Command(body,"Сохранить рамки",()=>{
   string id=name.Text.Trim();if(id.Length==0)return;
   if(layouts.ContainsKey(id)&&MessageBox.Show(dialog,"Обновить шаблон?","Shorts",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   var values=current.opt.Take(7).ToArray();
   foreach(bool face in new[]{true,false}){
    int i=face?1:4;
    if(KeysOf(current,face).Count==0)continue;
    var q=Read(face);values[i]=q.z;values[i+1]=q.x;values[i+2]=q.y;
   }
   layouts[id]=values;SaveSetting("shorts",layouts);dialog.Close();
  });
  Command(body,"Применить к выбранным рамкам",()=>{
   double[] value;if(!layouts.TryGetValue(name.Text.Trim(),out value))throw new Exception("Выберите сохранённую раскладку.");
   if(current.game.Count+current.model.Count>0&&MessageBox.Show(dialog,"Заменить ключи рамок статичной раскладкой?","Shorts",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   Change();ApplyFrames(current,value);current.fit=false;current.game.Clear();current.model.Clear();Refresh();dialog.Close();
  });
  dialog.ShowDialog();
 }
}
