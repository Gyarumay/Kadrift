// Kadrift. Copyright (C) 2026 [Gyarumay]
// Свободное ПО: вы можете распространять и изменять его на
// условиях GNU GPL версии 3 или (по вашему выбору) любой более
// поздней. Программа распространяется без каких-либо гарантий.
// Подробности в файле LICENSE.

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

partial class Editor {
 // Presentation only. Keep the editor clock, frame geometry and export state independent.
 static class UiMotion {
  internal static bool preferred=ReadSetting("motion",true);
  static bool registered;
  internal static bool Enabled {
   get {
#if SMOKE
    if(Capture!=null)return true;
#endif
    return preferred&&SystemParameters.ClientAreaAnimation&&!SystemParameters.HighContrast;
   }
  }
  internal static bool Ready(FrameworkElement element){
#if SMOKE
   if(Capture!=null)return true;
#endif
   return element.IsVisible&&element.IsLoaded&&Enabled;
  }
  // Step response of a damped spring, normalized to land exactly on the target.
  sealed class Spring : IEasingFunction {
   static double Response(double t){
    return 1-Math.Exp(-7*t)*(Math.Cos(6.5*t)+(7/6.5)*Math.Sin(6.5*t));
   }
   public double Ease(double t){return Response(t)/Response(1);}
  }
  internal static readonly IEasingFunction spring=new Spring();
  static readonly IEasingFunction smooth=new CubicEase{EasingMode=EasingMode.EaseOut};
#if SMOKE
  internal static Action<AnimationClock> Capture;
#endif
  // The base value is the resting state. Stop updating when the animation ends.
  internal static void Tween(IAnimatable target,DependencyProperty property,double from,double to,
   int ms,bool elastic=false,int wait=0,Action end=null){
   var animation=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
   animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.Zero)));
   if(wait>0)animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(wait))));
   animation.KeyFrames.Add(new EasingDoubleKeyFrame(to,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms+wait)),elastic?spring:smooth));
   if(end!=null)animation.Completed+=(s,e)=>end();
#if SMOKE
   if(Capture!=null){
    var clock=animation.CreateClock();
    target.ApplyAnimationClock(property,clock,HandoffBehavior.SnapshotAndReplace);
    Capture(clock);return;
   }
#endif
   target.BeginAnimation(property,animation,HandoffBehavior.SnapshotAndReplace);
  }
  internal static void Pop(FrameworkElement element,double start,int ms,int wait=0){
   if(!Enabled)return;
   var scale=new ScaleTransform();
   element.RenderTransformOrigin=new Point(.5,.5);element.RenderTransform=scale;
   Tween(scale,ScaleTransform.ScaleXProperty,start,1,ms,true,wait);
   Tween(scale,ScaleTransform.ScaleYProperty,start,1,ms,true,wait);
  }
  internal static void Enter(FrameworkElement element,double y,double zoom,int ms,int wait=0,double x=0){
   if(!Enabled)return;
   var scale=new ScaleTransform();var shift=new TranslateTransform();
   var group=new TransformGroup();group.Children.Add(scale);group.Children.Add(shift);
   element.RenderTransformOrigin=new Point(.5,.5);element.RenderTransform=group;
   if(zoom!=1){
    Tween(scale,ScaleTransform.ScaleXProperty,zoom,1,ms,true,wait);
    Tween(scale,ScaleTransform.ScaleYProperty,zoom,1,ms,true,wait);
   }
   if(x!=0)Tween(shift,TranslateTransform.XProperty,x,0,ms,true,wait);
   if(y!=0)Tween(shift,TranslateTransform.YProperty,y,0,ms,true,wait);
   Tween(element,UIElement.OpacityProperty,0,1,Math.Min(190,ms*2/3),false,wait);
  }
  static FrameworkElement Part(Control control,string name){
   return control.Template==null||VisualTreeHelper.GetChildrenCount(control)==0?null:control.Template.FindName(name,control) as FrameworkElement;
  }
  static bool Card(Button button){return button.Name=="StartWide"||button.Name=="StartShorts";}
  internal static void Hover(Button button,bool over){
   var glow=Part(button,"Glow") as Border;
   if(glow==null)return;
   double before=glow.Opacity;
   glow.Opacity=over?1:0;
   if(!Ready(button)){
    glow.BeginAnimation(UIElement.OpacityProperty,null);
    var lift=Part(button,"CardLift");if(lift!=null)lift.RenderTransform=Transform.Identity;
    return;
   }
   Tween(glow,UIElement.OpacityProperty,before,over?1:0,over?125:185);
   if(!Card(button))return;
   var face=Part(button,"CardLift");
   if(face==null)return;
   var shift=face.RenderTransform as TranslateTransform;
   if(shift==null)face.RenderTransform=shift=new TranslateTransform();
   var y=shift.Y;shift.Y=over?-5:0;
   Tween(shift,TranslateTransform.YProperty,y,over?-5:0,340,true);
   if(over){
    var light=Part(button,"Shine") as Border;
    if(light==null)return;
    var sweep=new TranslateTransform(1.45,0);
    var brush=new LinearGradientBrush{StartPoint=new Point(0,.35),EndPoint=new Point(1,.65),RelativeTransform=sweep,SpreadMethod=GradientSpreadMethod.Pad};
    brush.GradientStops.Add(new GradientStop(Colors.Transparent,.18));
    brush.GradientStops.Add(new GradientStop(Color.FromArgb(49,255,255,255),.48));
    brush.GradientStops.Add(new GradientStop(Colors.Transparent,.72));
    light.Background=brush;
    Tween(sweep,TranslateTransform.XProperty,-.95,1.45,680);
   }
  }
  internal static void Press(Button button,bool down){
   var surface=Part(button,"Press");
   if(surface==null)return;
   if(!Ready(button)){surface.RenderTransform=Transform.Identity;return;}
   var previous=surface.RenderTransform as ScaleTransform;
   double before=previous==null?1:previous.ScaleX;
   double value=down?(Card(button)?.975:button.ActualWidth<62?.89:.96):1;
   var scale=new ScaleTransform(value,value);surface.RenderTransform=scale;
   if(!down&&previous!=null)before=Math.Min(before,Card(button)?.988:.977);
   Tween(scale,ScaleTransform.ScaleXProperty,before,value,down?85:310,!down);
   Tween(scale,ScaleTransform.ScaleYProperty,before,value,down?85:310,!down);
  }
  internal static void Switch(CheckBox box){
   if(!Ready(box))return;
   var tick=Part(box,"Tick");
   if(tick!=null){
    // WPF has already changed alignment. Start at the old visual position.
    var offset=tick.RenderTransform as TranslateTransform;
    double x=(offset==null?0:offset.X)+(box.IsChecked==true?-15:15);
    tick.RenderTransform=offset=new TranslateTransform();
    Tween(offset,TranslateTransform.XProperty,x,0,310,true);
   }else{
    var circle=Part(box,"Circle");
    if(circle!=null)Pop(circle,box.IsChecked==true?.68:1.16,330);
   }
  }
  internal static void Register(){
   if(registered)return;registered=true;
   EventManager.RegisterClassHandler(typeof(Button),Mouse.MouseEnterEvent,new MouseEventHandler((s,e)=>Hover((Button)s,true)),true);
   EventManager.RegisterClassHandler(typeof(Button),Mouse.MouseLeaveEvent,new MouseEventHandler((s,e)=>Hover((Button)s,false)),true);
   EventManager.RegisterClassHandler(typeof(Button),Mouse.GotMouseCaptureEvent,new MouseEventHandler((s,e)=>{if(s==e.OriginalSource)Press((Button)s,true);}),true);
   EventManager.RegisterClassHandler(typeof(Button),Mouse.LostMouseCaptureEvent,new MouseEventHandler((s,e)=>{if(s==e.OriginalSource)Press((Button)s,false);}),true);
   EventManager.RegisterClassHandler(typeof(CheckBox),ButtonBase.ClickEvent,new RoutedEventHandler((s,e)=>Switch((CheckBox)s)),true);
  }
  internal static void SlideSelection(Button before,Button after){
   if(before==null||before==after||!Ready(after)||before.ActualWidth<=0||after.ActualWidth<=0)return;
   var plate=Part(after,"Surface");
   if(plate==null)return;
   var old=Part(before,"Surface")??before;
   var start=old.TranslatePoint(new Point(0,0),after);
   var scale=new ScaleTransform();var shift=new TranslateTransform();
   var group=new TransformGroup();group.Children.Add(scale);group.Children.Add(shift);
   plate.RenderTransform=group;
   Tween(scale,ScaleTransform.ScaleXProperty,before.ActualWidth/after.ActualWidth,1,315,true);
   Tween(shift,TranslateTransform.XProperty,start.X,0,315,true);
  }
 }

 readonly Dictionary<string,Button> selectedSurfaces=new Dictionary<string,Button>();
 void SelectSurface(Button button,bool tab){
  string id=button.Name;
  string group=tab?(id.StartsWith("Page")?"page":"inspector"):
   id=="Wide"||id=="Shorts"?"format":id.StartsWith("Filter")?"filter":null;
  if(group==null)return;
  Button before;selectedSurfaces.TryGetValue(group,out before);
  if(before==button)return;
  selectedSurfaces[group]=button;
  UiMotion.SlideSelection(before,button);
 }

 void WelcomeMotion(){
  var glass=(Grid)W<Border>("Welcome").Child;
  if(!UiMotion.Enabled)return;
  // Move the glass and its blur mask as one layer. The wallpaper stays still.
  UiMotion.Enter(glass,32,.92,560);
  UiMotion.Enter(W<Border>("AppMark"),7,.76,470,55);
  UiMotion.Enter(B("StartWide"),19,.96,460,85);
  UiMotion.Enter(B("StartShorts"),19,.96,460,135);
  UiMotion.Enter(B("DropMedia"),12,1,395,175);
 }
 void EditorEntrance(){
  UiMotion.Enter(W<Grid>("Workspace"),13,.985,400);
  UiMotion.Enter(W<DockPanel>("TimelineDock"),15,1,360,45);
 }
 void SetupMotion(){
  UiMotion.Register();
  var welcome=W<Border>("Welcome");
  welcome.IsVisibleChanged+=(s,e)=>{
   if(!win.IsLoaded)return;
   if(welcome.IsVisible)WelcomeMotion();
   else if(UiMotion.Ready(W<Grid>("Workspace"))&&p.files.Count>0)EditorEntrance();
  };
  win.Loaded+=(s,e)=>{if(welcome.Visibility==Visibility.Visible)WelcomeMotion();};
  Click("MotionSwitch",()=>{
   bool preference=!UiMotion.preferred;
   try{SaveSetting("motion",preference);}
   catch(Exception ex){Diagnostics.Log(ex);Error("Не удалось сохранить настройку анимаций.");return;}
   UiMotion.preferred=preference;MotionLabel();
   if(UiMotion.Enabled)UiMotion.Pop(B("MotionSwitch"),.91,310);
  });
  MotionLabel();
 }
 void MotionLabel(){
  var button=B("MotionSwitch");
  button.IsEnabled=SystemParameters.ClientAreaAnimation&&!SystemParameters.HighContrast;
  button.Content=button.IsEnabled?(UiMotion.preferred?"Анимации включены":"Анимации выключены"):"Отключено в Windows";
 }

 // Measure only the old and new bounds. The layout and the timeline change once.
 Rect lastMonitor;
 double lastAreaWidth;
 bool layoutPending;
 void RememberMonitor(){
  var film=W<Grid>("Portrait");
  if(layoutPending||p.files.Count==0||running||!UiMotion.Ready(film)||film.ActualWidth<1||film.ActualHeight<1)return;
  var root=(Grid)win.Content;
  lastMonitor=film.TransformToAncestor(root).TransformBounds(new Rect(film.RenderSize));
  lastAreaWidth=W<Grid>("ProgramArea").ActualWidth;
  layoutPending=true;
  root.LayoutUpdated+=AnimateMonitor;
 }
 void AnimateMonitor(object sender,EventArgs args){
  var root=(Grid)win.Content;
  root.LayoutUpdated-=AnimateMonitor;layoutPending=false;
  var film=W<Grid>("Portrait");
  if(running||!UiMotion.Ready(film)||film.ActualWidth<1||film.ActualHeight<1)return;
  var area=W<Grid>("ProgramArea");
  film.RenderTransform=Transform.Identity;
  var rect=film.TransformToAncestor(root).TransformBounds(new Rect(film.RenderSize));
  if(rect.Width<1||rect.Height<1||rect==lastMonitor)return;
  var scale=new ScaleTransform();var shift=new TranslateTransform();
  var group=new TransformGroup();group.Children.Add(scale);group.Children.Add(shift);
  film.RenderTransformOrigin=new Point(.5,.5);film.RenderTransform=group;
  var ambient=W<Border>("Ambient");
  ambient.RenderTransform=Transform.Identity;
  double ratio=Math.Max(.64,Math.Min(1.38,lastMonitor.Height/rect.Height));
  // Limit travel when a large panel closes so a frame never disappears behind its neighbour.
  double travel=Math.Max(0,(area.ActualWidth-rect.Width*ratio)*.5);
  double x=Clamp(lastMonitor.X-rect.X+(lastMonitor.Width-rect.Width)*.5,-travel,travel);
  double y=Clamp(lastMonitor.Y-rect.Y+(lastMonitor.Height-rect.Height)*.5,-50,50);
  if(lastAreaWidth>0&&area.ActualWidth>lastAreaWidth+1&&ambient.Visibility==Visibility.Visible){
   var wash=new ScaleTransform();var follow=new TranslateTransform();
   var glow=new TransformGroup();glow.Children.Add(wash);glow.Children.Add(follow);
   ambient.RenderTransformOrigin=new Point(.5,.5);ambient.RenderTransform=glow;
   UiMotion.Tween(wash,ScaleTransform.ScaleXProperty,lastAreaWidth/area.ActualWidth,1,325);
   UiMotion.Tween(follow,TranslateTransform.XProperty,x,0,325);
  }
  UiMotion.Tween(scale,ScaleTransform.ScaleXProperty,ratio,1,325);
  UiMotion.Tween(scale,ScaleTransform.ScaleYProperty,ratio,1,325);
  UiMotion.Tween(shift,TranslateTransform.XProperty,x,0,325);
  UiMotion.Tween(shift,TranslateTransform.YProperty,y,0,325);
 }
 readonly Dictionary<string,Border> paneFrames=new Dictionary<string,Border>();
 void ShowPane(string id,bool visible){
  var pane=W<DockPanel>(id+"Pane");
  var wasHidden=pane.Visibility!=Visibility.Visible;
  pane.Visibility=W<GridSplitter>(id+"Split").Visibility=visible?Visibility.Visible:Visibility.Collapsed;
  if(!wasHidden||!visible||p.files.Count==0||!UiMotion.Ready(W<Grid>("Workspace")))return;
  double x=id=="Inspector"?22:-22;
  UiMotion.Enter(pane,0,1,315,0,x);
  UiMotion.Enter(paneFrames[pane.Name],0,1,315,0,x);
 }
 void ShowSection(string tab,bool visible){
  var panel=W<StackPanel>(tab+"Panel");
  bool opening=visible&&panel.Visibility!=Visibility.Visible;
  panel.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
  if(opening&&p.files.Count>0&&UiMotion.Ready(W<DockPanel>("InspectorPane")))UiMotion.Enter(panel,9,1,240);
 }

 bool closingCommands;
 int searchVersion;
 void ShowSearchMotion(){
  var layer=W<Grid>("CommandLayer");
  var card=W<Border>("CommandCard");
  searchVersion++;closingCommands=false;MotionLabel();
  layer.IsHitTestVisible=true;
  layer.BeginAnimation(UIElement.OpacityProperty,null);
  layer.Opacity=1;layer.Visibility=Visibility.Visible;
  card.BeginAnimation(UIElement.OpacityProperty,null);
  if(!UiMotion.Ready(layer)){card.RenderTransform=Transform.Identity;return;}
  UiMotion.Tween(layer,UIElement.OpacityProperty,0,1,135);
  UiMotion.Enter(card,21,.925,365);
 }
 void HideSearchMotion(bool immediately){
  var layer=W<Grid>("CommandLayer");
  int version=++searchVersion;
  if(immediately||!UiMotion.Ready(layer)){
   closingCommands=false;layer.Visibility=Visibility.Collapsed;return;
  }
  closingCommands=true;layer.IsHitTestVisible=false;
  var card=W<Border>("CommandCard");
  var zoom=new ScaleTransform(.97,.97);card.RenderTransform=zoom;
  UiMotion.Tween(zoom,ScaleTransform.ScaleXProperty,1,.97,135);
  UiMotion.Tween(zoom,ScaleTransform.ScaleYProperty,1,.97,135);
  double from=layer.Opacity;layer.Opacity=0;
  UiMotion.Tween(layer,UIElement.OpacityProperty,from,0,135,false,0,()=>{
   if(version!=searchVersion)return;
   layer.Visibility=Visibility.Collapsed;closingCommands=false;
  });
 }
}
