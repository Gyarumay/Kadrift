// Kadrift. Copyright (C) 2026 [Gyarumay]
// Свободное ПО: вы можете распространять и изменять его на
// условиях GNU GPL версии 3 или (по вашему выбору) любой более
// поздней. Программа распространяется без каких-либо гарантий.
// Подробности в файле LICENSE.

using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;

partial class Editor {
 sealed class MenuAction {
  public readonly string Id,Title,Keys,Icon;
  public readonly bool NeedsClip;
  public MenuAction(string id,string title,string keys,string icon,bool clip=false){
   Id=id;Title=title;Keys=keys;Icon=icon;NeedsClip=clip;
  }
  public bool Matches(string query){
   var text=Title+" "+Keys+" "+Id;
   return query.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries)
    .All(word=>text.IndexOf(word,StringComparison.OrdinalIgnoreCase)>=0);
  }
 }
 static readonly MenuAction[] commands={
  new MenuAction("Open","Открыть проект","Ctrl+O","\uE8B7"),
  new MenuAction("Import","Импорт на таймлайн","Ctrl+I","\uE896"),
  new MenuAction("Subtitles","Автосубтитры","","\uE7F0"),
  new MenuAction("TimelineAuto","Автонарезка видео","","\uE8C6"),
  new MenuAction("ShortFiles","Экспорт отдельных Shorts","Ctrl+Shift+E","\uE898",true),
  new MenuAction("Export","Экспорт проекта","Ctrl+E","\uE898",true),
  new MenuAction("Library","Фонотека CC0","","\uE189"),
  new MenuAction("Save","Сохранить проект","Ctrl+S","\uE74E"),
  new MenuAction("New","Новый проект","Ctrl+N","\uE710"),
  new MenuAction("ProxySettings","Настройки прокси","","\uE713"),
  new MenuAction("Cut","Разрезать клип","Ctrl+B","\uE8C6",true),
  new MenuAction("AddMark","Поставить или убрать маркер","M","\uE7C1",true),
  new MenuAction("Moments","Найти моменты по звуку","","\uE995",true),
  new MenuAction("GameFX","Игровые эффекты","","\uE7FC",true),
  new MenuAction("ShortsTools","Shorts · Раскладки и безопасные зоны","","\uE7F4",true),
  new MenuAction("Transitions","Переходы","T","\uE8B1",true),
  new MenuAction("FocusView","Фокус · Скрыть или вернуть панели","F4","\uE740",true),
  new MenuAction("PageEdit","Монтаж","F5","\uE8B1",true),
  new MenuAction("PageMotion","Анимация","F6","\uE9D9",true),
  new MenuAction("PageColor","Цвет и FX","F7","\uE790",true),
  new MenuAction("PageSound","Звук","F8","\uE995",true),
  new MenuAction("DockReset","Сбросить расположение панелей","","\uE777",true),
  new MenuAction("MotionSwitch","Переключить анимации интерфейса","","\uE9D9"),
  new MenuAction("Help","Справка и горячие клавиши","F1","\uE897")
 };
 void SetupCommands(){
  W<TextBox>("Query").TextChanged+=(s,e)=>FilterCommands();
  Click("CloseCommands",()=>CloseCommands());
  var layer=W<Grid>("CommandLayer");
  layer.MouseDown+=(s,e)=>{if(e.OriginalSource==layer){e.Handled=true;CloseCommands();}};
  layer.PreviewDragOver+=(s,e)=>{e.Effects=DragDropEffects.None;e.Handled=true;};
  layer.PreviewDrop+=(s,e)=>e.Handled=true;
 }
 void ShowCommands(){
  if(busy)return;
  Stop();
  ShowSearchMotion();
  var query=W<TextBox>("Query");
  if(query.Text=="")FilterCommands();else query.Clear();
  query.Focus();
 }
 void CloseCommands(bool immediate=false){
  HideSearchMotion(immediate);
  Keyboard.ClearFocus();
 }
 bool CommandKeys(KeyEventArgs e){
  if(closingCommands||W<Grid>("CommandLayer").Visibility!=Visibility.Visible)return false;
  var list=W<ListBox>("Matches");
  if(e.Key==Key.Escape||e.Key==Key.K&&Keyboard.Modifiers==ModifierKeys.Control)CloseCommands();
  else if(e.Key==Key.Enter){
   var row=list.SelectedItem as ListBoxItem;
   if(row!=null&&!e.IsRepeat)InvokeCommand((MenuAction)row.Tag);
  }else if(e.Key==Key.Up||e.Key==Key.Down){
   var next=list.SelectedIndex+(e.Key==Key.Up?-1:1);
   if(next>=0&&next<list.Items.Count){list.SelectedIndex=next;list.ScrollIntoView(list.SelectedItem);}
  }else return true; // Keep typing, editing and IME input in the text box.
  e.Handled=true;return true;
 }
 void InvokeCommand(MenuAction entry){
  if(entry.Id!="MotionSwitch")CloseCommands(true);
  if(!busy&&B(entry.Id).IsEnabled)B(entry.Id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 }
 void FilterCommands(){
  string query=W<TextBox>("Query").Text;
  var list=W<ListBox>("Matches");list.Items.Clear();
  W<TextBlock>("CommandHint").Visibility=query==""?Visibility.Visible:Visibility.Collapsed;
  foreach(var entry in commands){
   if(entry.NeedsClip&&p.clips.Count==0||!entry.Matches(query)||!B(entry.Id).IsEnabled)continue;
   var row=new DockPanel{Background=Brushes.Transparent};
   var keys=new TextBlock{Text=entry.Keys,Foreground=Ink("#D6E4F9"),VerticalAlignment=VerticalAlignment.Center};
   DockPanel.SetDock(keys,Dock.Right);row.Children.Add(keys);
   row.Children.Add(new TextBlock{Text=entry.Icon,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=17,Width=34,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center});
   row.Children.Add(new TextBlock{Text=entry.Title,FontSize=14,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center});
   var item=new ListBoxItem{Content=row,Tag=entry};
   item.PreviewMouseLeftButtonDown+=(s,e)=>{e.Handled=true;InvokeCommand(entry);};
   list.Items.Add(item);
  }
  W<TextBlock>("NoActions").Visibility=list.Items.Count==0?Visibility.Visible:Visibility.Collapsed;
  if(list.Items.Count>0){list.SelectedIndex=0;list.ScrollIntoView(list.SelectedItem);}
 }
}
