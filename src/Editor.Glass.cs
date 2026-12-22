// Kadrift. Copyright (C) 2026 [Gyarumay]
// Свободное ПО: вы можете распространять и изменять его на
// условиях GNU GPL версии 3 или (по вашему выбору) любой более
// поздней. Программа распространяется без каких-либо гарантий.
// Подробности в файле LICENSE.

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Editor {
 internal static Brush Frost(){
  var brush=new LinearGradientBrush(Color.FromArgb(230,44,51,67),Color.FromArgb(239,25,29,39),78);
  brush.GradientStops.Add(new GradientStop(Color.FromArgb(218,32,37,48),.48));
  brush.Freeze();return brush;
 }
 void GlassPanel(string name){
  var pane=W<DockPanel>(name);var grid=(Grid)pane.Parent;
  var frame=new Border{Margin=new Thickness(1),CornerRadius=new CornerRadius(16),Background=Frost(),
   BorderBrush=new LinearGradientBrush(Color.FromArgb(61,235,245,255),Color.FromArgb(24,178,204,255),70),
   BorderThickness=new Thickness(1),IsHitTestVisible=false};
  Grid.SetColumn(frame,Grid.GetColumn(pane));Grid.SetRow(frame,Grid.GetRow(pane));
  frame.SetBinding(UIElement.VisibilityProperty,new System.Windows.Data.Binding("Visibility"){Source=pane});
  grid.Children.Insert(0,frame);paneFrames[name]=frame;
  pane.Margin=new Thickness(2);pane.Background=Brushes.Transparent;
  pane.SizeChanged+=(s,e)=>pane.Clip=new RectangleGeometry(new Rect(0,0,pane.ActualWidth,pane.ActualHeight),14,14);
 }
 // Windows retains its standard system menu, resizing and snap layouts.
 [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
 static extern int DwmSetWindowAttribute(IntPtr hwnd,int option,ref int value,int size);
 internal static void DarkChrome(Window window,bool sheet=true){
  if(sheet)window.Loaded+=(sender,args)=>{
   var content=window.Content as FrameworkElement;
   if(content!=null)UiMotion.Enter(content,12,.976,320);
  };
  window.SourceInitialized+=(s,e)=>{
   if(SystemParameters.HighContrast)return;
   try{
    int dark=1;
    DwmSetWindowAttribute(new System.Windows.Interop.WindowInteropHelper(window).Handle,20,ref dark,sizeof(int));
   }catch(Exception ex){Diagnostics.Log(ex);}
  };
 }
 TextBlock DialogHeading(System.Windows.Controls.Panel panel,string title,bool primary=false){
  var caption=new TextBlock{Text=title,FontSize=primary?22:14,FontWeight=FontWeights.SemiBold,
   Foreground=Brushes.White,Margin=new Thickness(3,primary?0:10,3,primary?11:3)};
  panel.Children.Add(caption);return caption;
 }
 Button AccentAction(Button button){
  button.Background=(Brush)win.FindResource("Accent");button.FontWeight=FontWeights.SemiBold;
  button.Padding=new Thickness(8,10,8,10);button.FontSize=14;return button;
 }
 void SurfaceButton(string name,bool active,bool tab){
  var b=B(name);
  if(active)SelectSurface(b,tab);
  b.Background=active?Ink(tab?"#374455":"#304A6B"):Brushes.Transparent;
  b.Foreground=Ink(active?"#FFFFFF":"#BBC6D8");b.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
  b.BorderBrush=active?(Brush)win.FindResource("Edge"):Brushes.Transparent;
  b.BorderThickness=new Thickness(tab?1:0);
 }
 bool focusedView,priorPool,priorInspector,priorBig;
 GridLength priorSource,priorProgram,priorTimeline;
 void ToggleFocusView(){
  if(!focusedView&&p.files.Count==0)return;
  RememberMonitor();
  var columns=W<Grid>("Workspace").ColumnDefinitions;
  var rows=((Grid)win.Content).RowDefinitions;
  if(!focusedView){
   priorTimeline=rows[3].Height;rows[3].Height=new GridLength(210);
   priorPool=pool;priorInspector=inspector;priorBig=big;
   priorSource=columns[2].Width;priorProgram=columns[4].Width;
   Fold(true,false);Fold(false,false);big=true;
  }else{
   rows[3].Height=priorTimeline;
   Fold(true,priorPool);Fold(false,priorInspector);big=priorBig;
  }
  focusedView=!focusedView;Shade("FocusView",focusedView);
  W<Border>("FileBar").Visibility=focusedView?Visibility.Collapsed:Visibility.Visible;
  rows[0].Height=new GridLength(focusedView?42:92);
  PaneSize();
  if(!focusedView){columns[2].Width=priorSource;columns[4].Width=priorProgram;}
  FitDesk();
 }
 void LeaveFocusView(){
  if(focusedView)ToggleFocusView();
 }
 // Bake a soft wash from the source thumbnail only when the file changes.
 // This visual is behind the preview, never part of a decoded frame.
 void AmbientPreview(Asset asset){
  Brush fill=null;
  if(asset!=null&&asset.pic!=null){
   var tile=new Border{Background=new ImageBrush(asset.pic){Stretch=Stretch.UniformToFill},
    Effect=new System.Windows.Media.Effects.BlurEffect{Radius=26}};
   tile.Measure(new Size(162,122));tile.Arrange(new Rect(-21,-21,162,122));tile.UpdateLayout();
   var picture=new System.Windows.Media.Imaging.RenderTargetBitmap(120,80,96,96,PixelFormats.Pbgra32);
   picture.Render(tile);picture.Freeze();
   fill=new ImageBrush(picture);fill.Freeze();
  }
  W<Border>("Ambient").Background=fill;W<Border>("SourceGlow").Background=fill;
 }
 void GlassUI(){
  DarkChrome(win,false);SetupCommands();SetupMotion();
  Click("FocusView",ToggleFocusView);Click("DropMedia",()=>Choose(false));
  Click("HomeCommands",ShowCommands);Click("Commands",ShowCommands);
  foreach(var id in new[]{"Cut","Layer","Transitions","ReplaceClip","Delete","Fit","ZoomOut","ZoomIn","Big","ClearSearch","In","Out"}){
   B(id).Background=Brushes.Transparent;
  }
  Shade("FocusView",false);
  B("Delete").Foreground=Ink("#FFAFAD");
  B("TimelineAuto").Foreground=Ink("#AFDAFF");
  B("TimelineAuto").FontWeight=FontWeights.SemiBold;
  foreach(var name in new[]{"PoolPane","SourcePane","ProgramPane","InspectorPane","TimelineDock"})GlassPanel(name);
  var welcome=W<Border>("Welcome");
  var sheet=(Border)welcome.Child;
  var importAction=B("DropMedia");var hint=importAction.Content;
  var loading=new TextBlock{TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=665,FontSize=14};
  loading.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("Text"){Source=W<TextBlock>("Status")});
  welcome.IsEnabledChanged+=(s,e)=>importAction.Content=welcome.IsEnabled?hint:loading;
  var blur=new System.Windows.Shapes.Rectangle{Fill=(Brush)win.FindResource("Ocean"),Effect=new System.Windows.Media.Effects.BlurEffect{Radius=45},IsHitTestVisible=false};
  var mask=new Grid();mask.Children.Add(blur);welcome.Child=null;
  var glass=new Grid();glass.Children.Add(mask);glass.Children.Add(sheet);welcome.Child=glass;
  SizeChangedEventHandler updateClip=(a,b)=>{
   if(sheet.ActualWidth==0)return;
   var area=new Rect((glass.ActualWidth-sheet.ActualWidth)/2,(glass.ActualHeight-sheet.ActualHeight)/2,sheet.ActualWidth,sheet.ActualHeight);
   var prev=mask.Clip as RectangleGeometry;
   if(prev==null||prev.Rect!=area)mask.Clip=new RectangleGeometry(area,32,32);
  };
  glass.SizeChanged+=updateClip;sheet.SizeChanged+=updateClip;
  var root=(Grid)win.Content;
  var inspector=(StackPanel)B("InspectorSwitch").Content;
  var drop=B("DropMedia");var start=drop.Background;var hover=Ink("#80459CFF");
  welcome.PreviewDragOver+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))drop.Background=hover;};
  welcome.PreviewDragLeave+=(s,e)=>drop.Background=start;
  welcome.PreviewDrop+=(s,e)=>drop.Background=start;
  root.SizeChanged+=(s,e)=>{
   bool small=root.ActualWidth<1210;
   B("Fit").Content=root.ActualWidth<1110?"↔":"Вписать";
   W<Slider>("Zoom").Width=root.ActualWidth<1110?48:69;
   inspector.Children[1].Visibility=small?Visibility.Collapsed:Visibility.Visible;
   B("Back").Padding=B("Forward").Padding=new Thickness(small?3:7,5,small?3:7,5);
   foreach(string id in new[]{"Cut","Layer","Transitions","ReplaceClip","Delete"})B(id).Padding=new Thickness(small?4:9,4,small?4:9,4);
   ((StackPanel)B("FocusView").Content).Children[1].Visibility=root.ActualWidth<1060?Visibility.Collapsed:Visibility.Visible;
   B("Help").Visibility=small?Visibility.Collapsed:Visibility.Visible;
  };
 }
}
