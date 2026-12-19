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

 const string Loud="loudnorm=I=-14:TP=-1.5:LRA=11";
 static readonly string[] Targets={"YouTube","Shorts","TikTok"};
 class OutputSpec {
  public int target=-1,codec;
  public string warning;
 }
 Window Form(string title, out StackPanel panel){
  panel=new StackPanel{Margin=new Thickness(18)};
  return new Window{Owner=win,Title="Kadrift  /  "+title,Background=Ink("#241E32"),Foreground=Brushes.White,
   Width=455,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,
   ShowInTaskbar=false,Content=panel};
 }
 Button Command(Panel panel,string title,Action action){
  var b=new Button{Content=title,Style=(Style)win.FindResource(typeof(Button)),Margin=new Thickness(2,5,2,2)};
  b.Click+=(s,e)=>{try{action();}catch(Exception ex){Diagnostics.Log(ex);Error(ex.Message);}};
  panel.Children.Add(b);return b;
 }
 static ComboBox Choices(Panel panel,string[] items,int selected){
  var c=new ComboBox{ItemsSource=items,SelectedIndex=selected,Margin=new Thickness(2,6,2,6),Padding=new Thickness(5)};
  panel.Children.Add(c);return c;
 }
 OutputSpec Options(){
  StackPanel body;var dialog=Form("Параметры экспорта",out body);
  var enabled=new CheckBox{Content="Нормализовать громкость",Foreground=Brushes.White,IsChecked=false};
  body.Children.Add(enabled);
  var goal=Choices(body,Targets.Select(t=>t+"   •   −14 LUFS / −1,5 dBTP").ToArray(),0);
  goal.IsEnabled=false;enabled.Click+=(s,e)=>goal.IsEnabled=enabled.IsChecked==true;
  var spec=new OutputSpec();var picker=EncoderPicker(body);
  Command(body,"Выбрать файл…",()=>{spec.codec=picker.SelectedIndex;SaveSetting("encoder",spec.codec);if(enabled.IsChecked==true)spec.target=goal.SelectedIndex;dialog.DialogResult=true;});
  bool queue=false;
  Command(body,"Пакетный экспорт и пресеты…",()=>{queue=true;dialog.Close();});
  bool ok=dialog.ShowDialog()==true;if(queue)Batch();return ok?spec:null;
 }
 static string SecondPass(string log){
  int i=log.LastIndexOf('{'),j=log.LastIndexOf('}');
  if(i<0||j<=i)throw new InvalidDataException("Нет отчёта loudnorm.");
  var data=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,string>>(log.Substring(i,j-i+1));
  var names=new[]{"input_i","input_tp","input_lra","input_thresh","target_offset"};
  var args=new[]{"measured_I","measured_TP","measured_LRA","measured_thresh","offset"};
  string filter=Loud;
  for(int n=0;n<names.Length;n++){
   double value;
   if(!double.TryParse(data[names[n]],NumberStyles.Float,CultureInfo.InvariantCulture,out value)||double.IsInfinity(value)||double.IsNaN(value))
    return Loud; // Silence or an ungated programme.
   filter+=":"+args[n]+"="+F(value);
  }
  return filter+":linear=true";
 }
 string Master(OutputSpec spec,string folder,double duration,Action<string,double> progress){
  if(spec==null||spec.target<0)return "";
  string label="Анализ звука • "+Targets[spec.target];
  progress(label,.90);
  string log=Encode("-hide_banner -nostdin -f concat -safe 0 -i parts.txt -map 0:a -af "+Loud+":print_format=json -f null -",folder,
   v=>progress(label,.90+.06*v),duration);
  return " -af "+SecondPass(log)+" -ar 48000";
 }
}
