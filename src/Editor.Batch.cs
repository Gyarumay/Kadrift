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

 [ThreadStatic] static Project rendering;
 Project ContextProject{get{return rendering??p;}}
 public class Job {
  public int kind,fps,codec,target;
  public override string ToString(){
   return (kind==0?"9:16":"16:9")+"    "+fps+" fps    "+EncoderNames[codec]+"    "+(target<0?"без LUFS":Targets[target]);
  }
 }
 static bool ValidJob(Job job){
  return job!=null&&(job.fps==30||job.fps==60)&&(job.kind==0||job.kind==1)
   &&job.codec>=0&&job.codec<EncoderNames.Length&&job.target>=-1&&job.target<Targets.Length;
 }
 Project PrepareJob(string state,Job job){
  if(!ValidJob(job))throw new InvalidDataException("Проверьте параметры задания.");
  var copy=js.Deserialize<Project>(state);copy.fps=job.fps;
  if(copy.kind!=job.kind){
   foreach(var c in copy.clips){
    c.opt[0]=job.kind==0?c.lastTop:0;
    c.fit=job.kind==1&&c.game.Count==0&&c.opt[4]==100&&Math.Abs((double)assets[c.file].w/assets[c.file].h-16.0/9)>.005;
   }
   copy.kind=job.kind;
  }
  return copy;
 }
 void Batch(){
  var jobs=new List<Job>();StackPanel panel;var form=Form("Очередь экспорта",out panel);
  var format=Choices(panel,new[]{"9:16 • Shorts","16:9 • YouTube"},p.kind==0?0:1);
  var rate=Choices(panel,new[]{"30 fps","60 fps"},FPS==60?1:0);
  var codec=EncoderPicker(panel);
  var level=Choices(panel,new[]{"Без нормализации","−14 LUFS • YouTube","−14 LUFS • Shorts","−14 LUFS • TikTok"},0);
  var list=new ListBox{Height=94,ItemsSource=jobs};
  Command(panel,"＋ Добавить задание",()=>{
   jobs.Add(new Job{kind=format.SelectedIndex,fps=rate.SelectedIndex==1?60:30,codec=codec.SelectedIndex,target=level.SelectedIndex-1});
   list.Items.Refresh();list.SelectedIndex=jobs.Count-1;list.ScrollIntoView(list.SelectedItem);
  });
  panel.Children.Add(list);
  Command(panel,"Удалить выбранное",()=>{if(list.SelectedIndex>=0){jobs.RemoveAt(list.SelectedIndex);list.Items.Refresh();}});
  var presets=ReadSetting("queues",new Dictionary<string,List<Job>>());
  var name=new ComboBox{IsEditable=true,ItemsSource=presets.Keys.ToArray(),Text="Мой набор",Margin=new Thickness(2,8,2,2)};panel.Children.Add(name);
  Command(panel,"Сохранить набор",()=>{
   var key=name.Text.Trim();if(key==""||jobs.Count==0)return;
   presets[key]=jobs.ToList();SaveSetting("queues",presets);name.ItemsSource=presets.Keys.ToArray();name.Text=key;
  });
  Command(panel,"Загрузить набор",()=>{
   List<Job> saved;if(!presets.TryGetValue(name.Text,out saved)||saved==null||!saved.All(ValidJob))throw new Exception("Выберите корректный набор.");
   jobs.Clear();jobs.AddRange(saved);list.Items.Refresh();
  });
  string folder=null;
  Command(panel,"Выбрать папку и запустить",()=>{
   if(!jobs.Any())throw new Exception("Добавьте задание.");
   if(jobs.Any(j=>j.kind!=p.kind||j.kind==0&&p.clips.Any(c=>c.opt[0]==0))&&
     MessageBox.Show(form,"Формат изменится или отсутствуют рамки. Проверьте кадрирование. Продолжить со стандартной адаптацией?","Формат кадра",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   using(var picker=new System.Windows.Forms.FolderBrowserDialog()){
    if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
    folder=Directory.CreateDirectory(Path.Combine(picker.SelectedPath,"Kadrift-"+Guid.NewGuid().ToString("N").Substring(0,8))).FullName;
   }
   form.DialogResult=true;
  });
  if(form.ShowDialog()==true)RunQueue(jobs,folder);
 }
 async void RunQueue(List<Job> jobs,string folder){
  StackPanel panel;var dialog=Form("Рендер",out panel);
  var text=new TextBlock{TextWrapping=TextWrapping.Wrap};panel.Children.Add(text);
  var bar=new ProgressBar{Maximum=jobs.Count,Height=10,Margin=new Thickness(2,10,2,5)};panel.Children.Add(bar);
  int done=0;var messages=new List<string>();
  Action abort=()=>{
   cancelRender=true;var proc=encoder;
   try{if(proc!=null&&!proc.HasExited)proc.Kill();}catch(Exception e){Diagnostics.Log(e);}
  };
  Command(panel,"Отменить очередь",abort);dialog.Closing+=(s,e)=>{if(busy){e.Cancel=true;abort();}};
  busy=true;cancelRender=false;win.IsEnabled=false;dialog.Show();
  try{
   string state=State();
   foreach(var job in jobs){
    if(cancelRender)break;
    var copy=PrepareJob(state,job);var spec=new OutputSpec{codec=job.codec,target=job.target};
    string path=Path.Combine(folder,(done+1).ToString("D2")+"-"+copy.W()+"x"+copy.H()+"-"+job.fps+".mp4");
    await Task.Run(()=>{
     rendering=copy;
     try{
      Render(copy,path,(label,value)=>win.Dispatcher.Invoke(()=>{
       bar.Value=done+value;text.Text=(done+1)+" / "+jobs.Count+"   "+label+"   "+(int)(100*bar.Value/jobs.Count)+"%";
      }),spec);
     }finally{rendering=null;}
    });
    done++;if(spec.warning!=null)messages.Add(done+". "+spec.warning);
   }
  }catch(OperationCanceledException){cancelRender=true;}
  catch(Exception e){Diagnostics.Log(e);messages.Add(e.Message);}
  finally{busy=false;win.IsEnabled=true;dialog.Close();win.Activate();}
  MessageBox.Show(win,(cancelRender?"Отменено. ":"")+"Готово "+done+" из "+jobs.Count+"\n"+folder+"\n"+string.Join("\n",messages),"Kadrift");
 }
}
