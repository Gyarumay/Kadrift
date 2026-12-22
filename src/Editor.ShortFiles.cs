// Kadrift. Copyright (C) 2026 [Gyarumay]
// Свободное ПО: вы можете распространять и изменять его на
// условиях GNU GPL версии 3 или (по вашему выбору) любой более
// поздней. Программа распространяется без каких-либо гарантий.
// Подробности в файле LICENSE.

using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

partial class Editor {
 internal static BitmapSource CutFrame(string file,double seconds){
  var pixels=Run("ffmpeg","-v error -nostdin -ss "+F(Math.Max(0,seconds))+" -threads 2 -i "+Q(file)+
   " -map 0:V:0 -an -sn -frames:v 1 -vf scale=160:90:force_original_aspect_ratio=increase,crop=160:90 -pix_fmt bgra -f rawvideo -");
  if(pixels.Length!=160*90*4)throw new IOException("Не удалось прочитать кадр для миниатюры.");
  var frame=BitmapSource.Create(160,90,96,96,PixelFormats.Bgra32,null,pixels,160*4);frame.Freeze();return frame;
 }
 void ToggleShort(Clip clip){
  if(busy||!p.clips.Contains(clip))return;
  Change();clip.shortFile=!clip.shortFile;Timeline();
  if(UiMotion.Ready(B("ShortFiles")))UiMotion.Pop(B("ShortFiles"),clip.shortFile?1.09:.94,335);
 }
 void ShortBadge(Clip clip,double x,double width){
  if(width<38||rowH<18)return;
  double size=Math.Min(19,rowH-6);
  var b=new Button{Width=size,Height=size,Margin=new Thickness(0),Padding=new Thickness(0),
   Content=clip.shortFile?"✓":"○",FontSize=12,FontWeight=FontWeights.Bold,
   Foreground=Brushes.White,Style=(Style)win.FindResource(typeof(Button)),
   Background=Ink(clip.shortFile?"#008576":"#C5182844"),
   ToolTip="Сохранить отдельным Shorts   •   X"};
  b.Click+=(s,e)=>ToggleShort(clip);
  Put(lane,b,x+width-size-12,vY+(rowH-size)/2-1);
 }
 static Project Isolate(Project copy,int index){
  double from=copy.AtTime(index);
  var c=copy.clips[index];
  double until=from+c.Length();
  foreach(var l in copy.layers.ToArray()){
   double left=Math.Max(l.start,from),right=Math.Min(l.End(),until);
   if(right<=left){copy.layers.Remove(l);continue;}
   l.offset+=left-l.start;l.start=left-from;l.duration=right-left;
  }
  copy.offset+=from;copy.sel=0;copy.marks.Clear();
  c.transition="";copy.clips=new List<Clip>{c};return copy;
 }
 Project ShortProject(string state,Job job,int index){
  var copy=PrepareJob(state,job);
  var c=copy.clips[index];
  if(p.kind!=0){c.opt[0]=0;c.fit=false;}
  return Isolate(copy,index);
 }
 void ExportShorts(){
  if(busy)return;
  if(p.clips.Count==0){Info("Добавьте видео и разделите его через Ctrl+B");return;}
  Stop();StackPanel body;var dialog=Form("Отдельные Shorts",out body);
  dialog.Width=570;dialog.MaxHeight=SystemParameters.WorkArea.Height-20;
  DialogHeading(body,"Отдельные Shorts",true);
  dialog.Content=null;dialog.Content=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  var items=new List<CutRow>();double position=0;
  for(int i=0;i<p.clips.Count;i++){
   var clip=p.clips[i];var asset=assets[clip.file];
   items.Add(new CutRow(i,Name(clip.file),position,clip.Length(),clip.shortFile,asset.pic,
    asset.still?null:clip.file,(clip.start+clip.Length()*.5)*Rate(clip)));
   position+=p.Span(i);
  }
  var pick=new CutPicker(items);body.Children.Add(pick);
  body.Children.Add(new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,10,4,12),Foreground=Ink("#C1D5EE"),
   Text=(p.kind==0?"9:16 · Рамки из проекта.":"Вертикальная обрезка 9:16. Для настройки рамок перейдите в Shorts.")+
    " Без переходов. "+p.width+" × "+(p.width*16/9)+" · "+FPS+" fps"});
  body.Children.Add(new TextBlock{Text="Кодировщик H.264",FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,Margin=new Thickness(4,3,4,0)});
  var codec=EncoderPicker(body);
  var norm=new CheckBox{Foreground=Brushes.White,Content="Нормализовать звук до −14 LUFS",Margin=new Thickness(4,7,0,9)};
  body.Children.Add(norm);
  string folder=null;
  var save=Command(body,"Выбрать папку и сохранить",()=>{
   using(var picker=new System.Windows.Forms.FolderBrowserDialog{Description="В выбранной папке будет создан новый каталог Shorts"}){
    if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
    folder=Directory.CreateDirectory(Path.Combine(picker.SelectedPath,"Shorts-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,5))).FullName;
   }
   dialog.DialogResult=true;
  });
  AccentAction(save);
  pick.Changed=()=>save.IsEnabled=items.Any(r=>r.Checked);
  pick.Changed();
  Command(body,"Запомнить отметки и закрыть",()=>dialog.DialogResult=false).Background=Brushes.Transparent;
#if SMOKE
  if(PreviewDialog(dialog,"Shorts"))return;
#endif
  dialog.ShowDialog();
  if(items.Any(r=>r.Checked!=p.clips[r.Index].shortFile)){
   Change();foreach(var r in items)p.clips[r.Index].shortFile=r.Checked;Timeline();
  }
  if(folder==null)return;
  var indices=items.Where(r=>r.Checked).Select(r=>r.Index).ToList();
  var jobs=indices.Select(i=>new Job{kind=0,fps=FPS,codec=codec.SelectedIndex,target=norm.IsChecked==true?1:-1}).ToList();
  RunQueue(jobs,folder,indices);
 }
}

internal class CutRow {
 public int Index;
 public bool Checked;
 public string Title,Name,Start,Duration;
 public double Length;
 public ImageSource Preview;
 public readonly string File;
 public readonly double Midpoint;
 public CutRow(int index,string name,double start,double length,bool check,ImageSource preview=null,string file=null,double midpoint=0){
  File=file;Midpoint=midpoint;
  Index=index;Length=length;Checked=check;Preview=preview;
  Name=name;Start=Stamp(start);Duration=Stamp(length);
  Title=(index+1).ToString("D3")+"   "+name+"   "+Start+"   ·   "+Duration;
 }
 static string Stamp(double time){
  var t=TimeSpan.FromSeconds(time);
  return ((int)t.TotalMinutes).ToString("D2")+":"+t.Seconds.ToString("D2")+"."+t.Milliseconds.ToString("D3");
 }
}

internal class CutPicker:StackPanel {
 public Action Changed;
 readonly List<CutRow> rows;
 readonly TextBlock summary=new TextBlock{FontSize=17,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center};
 readonly StackPanel list=new StackPanel();
 readonly ScrollViewer viewport=new ScrollViewer{MaxHeight=192,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
 readonly Dictionary<CutRow,Border> thumbnails=new Dictionary<CutRow,Border>();
 bool fetching;
 async void LoadVisible(){
  if(fetching||!IsLoaded||viewport.ViewportHeight<=0)return;
  fetching=true;
  try{
   while(IsLoaded&&rows.Count>0){
    // ScrollViewer uses pixels. Use the measured row height to skip off-screen cuts.
    double step=list.ActualHeight/rows.Count;
    if(step<=0)break;
    int first=(int)(viewport.VerticalOffset/step);
    int end=Math.Min(rows.Count,(int)Math.Ceiling((viewport.VerticalOffset+viewport.ViewportHeight)/step));
    int i=first;
    while(i<end&&!thumbnails.ContainsKey(rows[i]))i++;
    if(i>=end)break;
    var row=rows[i];var target=thumbnails[row];thumbnails.Remove(row);
    try{
     var frame=await Task.Run(()=>Editor.CutFrame(row.File,row.Midpoint));
     if(IsLoaded)target.Background=new ImageBrush(frame){Stretch=Stretch.UniformToFill};
    }catch(Exception ex){Diagnostics.Log(ex);}
   }
  }finally{fetching=false;}
 }
 static TextBlock Label(string text,double width,Brush color){
  return new TextBlock{Text=text,Width=width,VerticalAlignment=VerticalAlignment.Center,Foreground=color,TextTrimming=TextTrimming.CharacterEllipsis};
 }
 public CutPicker(List<CutRow> items){
  rows=items;
  var buttons=new DockPanel{Margin=new Thickness(3,0,0,13)};
  foreach(var value in new[]{false,true}){
   bool mark=value;
   var b=new Button{Content=mark?"Все":"Снять все",Padding=new Thickness(11,6,11,6),Margin=new Thickness(2),Cursor=System.Windows.Input.Cursors.Hand};
   b.Click+=(s,e)=>SelectAll(mark);DockPanel.SetDock(b,Dock.Right);buttons.Children.Add(b);
  }
  buttons.Children.Add(summary);Children.Add(buttons);
  var titles=new DockPanel{Margin=new Thickness(17,0,19,7)};
  AddTimes(titles,"Начало","Длительность",Brushes.LightSteelBlue);
  titles.Children.Add(Label("Фрагмент",double.NaN,Brushes.LightSteelBlue));
  Children.Add(titles);
  foreach(var row in rows){
   var line=new DockPanel{Height=30};
   AddTimes(line,row.Start,row.Duration,Brushes.White);
   if(row.Preview!=null||row.File!=null){
    var tile=new Border{Background=new ImageBrush(row.Preview){Stretch=Stretch.UniformToFill},Width=50,Height=29,CornerRadius=new CornerRadius(6),Margin=new Thickness(0,0,10,0)};
    line.Children.Add(tile);if(row.File!=null)thumbnails[row]=tile;
   }
   var label=Label((row.Name==""?"Фрагмент ":"")+(row.Index+1).ToString("D3")+"    "+row.Name,double.NaN,Brushes.White);
   label.FontWeight=FontWeights.SemiBold;line.Children.Add(label);
   var check=new CheckBox{Tag="Cut",IsChecked=row.Checked,Content=line,ToolTip=row.Title,Margin=new Thickness(0,1,0,1)};
   System.Windows.Automation.AutomationProperties.SetName(check,row.Title);
   check.Click+=(s,e)=>{row.Checked=check.IsChecked==true;Update();};
   list.Children.Add(check);
  }
  Children.Add(new Border{CornerRadius=new CornerRadius(15),Padding=new Thickness(4),Background=new SolidColorBrush(Color.FromArgb(95,5,9,16)),
    Child=viewport});
  viewport.Content=list;
  Loaded+=(s,e)=>LoadVisible();
  viewport.ScrollChanged+=(s,e)=>LoadVisible();
  Update();
 }
 static void AddTimes(DockPanel panel,string start,string duration,Brush color){
  foreach(string text in new[]{duration,start}){
   var cell=Label(text,87,color);cell.TextAlignment=TextAlignment.Right;
   DockPanel.SetDock(cell,Dock.Right);panel.Children.Add(cell);
  }
 }
 internal void SelectAll(bool mark){
  for(int i=0;i<rows.Count;i++){
   rows[i].Checked=mark;
   ((CheckBox)list.Children[i]).IsChecked=mark;
  }
  Update();
 }
 void Update(){
  summary.Text=rows.Count(r=>r.Checked)+" из "+rows.Count+"    ·    "+rows.Where(r=>r.Checked).Sum(r=>r.Length).ToString("0.#")+" с";
  if(Changed!=null)Changed();
 }
}
