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
using System.Diagnostics;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Windows.Input;
using System.Reflection;
using System.Security.Cryptography;

partial class Editor{
 static string[][] ReadCatalog(){
  using(var r=new StreamReader(typeof(Editor).Assembly.GetManifestResourceStream("tracks.json")))
   return new JavaScriptSerializer().Deserialize<string[][]>(r.ReadToEnd());
 }
 static readonly string[][] catalog=ReadCatalog();
 // До перехода на SHA-256 избранное сохранялось по SHA-1.
 static string FavoriteId(string hash){
  switch(hash){
   case "3c01990444594e4631f16586a3d82128a399234e": return "47cb6d79fb9fd5b59f01955bad8793efdea72bf0dc6f92544c477e0474b64b32";
   case "f5c2454a19e5f51469ba48d987bce0da2f6ffd16": return "25d990614c9c3c34db51c77af92aeea6b929b560d8cb3ee20557f1c7893fb9f8";
   case "bf15907f2cfbc22f07c738df7de76ac3d68cd379": return "5a8d8a79d61d8f62404b3a272e852836679b20ad701be6e64544bcb81eddfa63";
   case "cea7cdcb1e3a9b6250cdb7029698b58054a4b0a4": return "7a8f6eab16eee0529a15b0304bbcb8307a889422bb13b5ee39a5f40c95f622f8";
   default: return hash;
  }
 }
 static bool Matches(string path,string hash){
  if(!File.Exists(path))return false;
  using(HashAlgorithm sha=hash.Length==40?(HashAlgorithm)SHA1.Create():SHA256.Create())
   using(var stream=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant()==hash;
 }
 static readonly System.Net.Http.HttpClient client = new System.Net.Http.HttpClient {
  Timeout = TimeSpan.FromSeconds(90),
  MaxResponseContentBufferSize = 128L * 1024 * 1024
 };
 static void DownloadTrack(string url, string temp){
  try{
   using(var request=new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get,url)){
    request.Headers.UserAgent.ParseAdd("Kadrift/2.1.0 (desktop video editor, CC0 library)");
    using(var response=client.SendAsync(request).GetAwaiter().GetResult()){
     response.EnsureSuccessStatusCode();
     File.WriteAllBytes(temp,response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult());
    }
   }
  }catch(TaskCanceledException ex){
   Diagnostics.Log(ex);
   throw new IOException("Сервер фонотеки не ответил за 90 секунд. Повторите загрузку позже.",ex);
  }catch(System.Net.Http.HttpRequestException ex){
   Diagnostics.Log(ex);
   throw new IOException("Не удалось скачать трек. Проверьте подключение к интернету и доступность источника. "+ex.Message,ex);
  }
 }
 static readonly object[] locks=Enumerable.Range(0,32).Select(x=>new object()).ToArray();
 static string GetTrack(string[] song,string dir){
  lock(locks[song[3][0]%32]){
   Directory.CreateDirectory(dir);string name=song[2],file=Path.Combine(dir,name);
   if(Matches(file,song[3]))return file;
   if(File.Exists(file))throw new Exception("Изменённый файл в кэше. Переместите его перед загрузкой: "+file);
   string temp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".part");
   try{
    using(var embedded=typeof(Editor).Assembly.GetManifestResourceStream(song[2])){
     if(embedded!=null){using(var target=File.Create(temp))embedded.CopyTo(target);}
     else DownloadTrack(song[6],temp);
    }
    if(!Matches(temp,song[3]))throw new Exception("Не совпала контрольная сумма. Импорт отменён.");
    File.Move(temp,file);
    File.WriteAllText(file+".txt",song[0]+"\r\n"+song[1]+"\r\nCC0 1.0   https://creativecommons.org/publicdomain/zero/1.0/\r\n"+song[7]+"\r\n"+song[6]+"\r\n"+song[3]);
    return file;
   }finally{if(File.Exists(temp))File.Delete(temp);}
  }
 }
 void Library(){
  if(busy)return;Stop();var panel=new MusicPanel(this);
  panel.window.ShowDialog();
  if(panel.chosen!=null){Import(new[]{panel.chosen},true);Panel("Audio");}
 }
 sealed class MusicPanel{
  readonly Editor edit;
  readonly Grid ui;
  public Window window;
  public string chosen;
  static string CacheDirectory(){
   var root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
   var legacy=Path.Combine(root,"Framecut","CC0");
   var current=Path.Combine(root,"Kadrift","CC0");
   return Directory.Exists(legacy)&&!Directory.Exists(current)?legacy:current;
  }
  readonly string dir=CacheDirectory();
  readonly HashSet<string> stars=new HashSet<string>();
  readonly HashSet<string> included=new HashSet<string>(typeof(Editor).Assembly.GetManifestResourceNames());
  readonly Random random=new Random();
  readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(90)};
  readonly Dictionary<string,Button> categories=new Dictionary<string,Button>();
  readonly Dictionary<string[],Border> tiles=new Dictionary<string[],Border>();
  readonly Dictionary<string[],Button> toggles=new Dictionary<string[],Button>();
  readonly string[] colors={"#76D6C1","#F8B47A","#CDADFF","#8FC3FF","#F491AC","#9ED5A6","#EBCC87","#BDB9F8"};
  string category="Все треки",fav="★  Избранное",local="На устройстве";
  List<string[]> list=new List<string[]>();
  string[] selected;
  SoundBus audio;
  string playingFile;
  double origin,position;
  bool closing,loading,sliding;
  int ticket,sort,span;
  T Get<T>(string id)where T:class{return ui.FindName(id) as T;}
  Button Btn(string id){return Get<Button>(id);}
  void On(string id,Action callback){Btn(id).Click+=(s,e)=>callback();}
  void Msg(string s){var label=Get<TextBlock>("Current");label.Text=s;label.ToolTip=s;}
  string FavoritesPath{get{return Path.Combine(dir,"starred.txt");}}
  static double Sec(string[] song){return double.Parse(song[5],CultureInfo.InvariantCulture);}
  static string Duration(double value){int s=(int)Math.Round(value);return (s/60).ToString("00")+":"+(s%60).ToString("00");}
  bool IsLocal(string[] song){return included.Contains(song[2])||File.Exists(Path.Combine(dir,song[2]));}
  bool Playing{get{return audio!=null&&!audio.stopped;}}
  public MusicPanel(Editor parent){
   edit=parent;
   using(var stream=typeof(Editor).Assembly.GetManifestResourceStream("Library.xaml"))ui=(Grid)XamlReader.Load(stream);
   window=new Window{Owner=edit.win.IsVisible?edit.win:null,Width=975,Height=690,MinWidth=815,MinHeight=527,Title="Kadrift   /   Фонотека CC0",Content=ui,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ink("#171B25"),Foreground=Ink("#EDF2FD"),FontFamily=new FontFamily("Segoe UI"),FontSize=13,ShowInTaskbar=false,UseLayoutRounding=true};
   DarkChrome(window);window.Resources.MergedDictionaries.Add(edit.win.Resources);
   try{if(File.Exists(FavoritesPath))foreach(var s in File.ReadAllLines(FavoritesPath))stars.Add(FavoriteId(s));}catch(Exception failureToLog){Diagnostics.Log(failureToLog);}
   var genres=Get<StackPanel>("Genres");
   foreach(string tag in new[]{"Все треки",fav,local}.Concat(catalog.Select(x=>x[4]).Distinct().OrderBy(x=>x))){
    if(categories.Count==3)genres.Children.Add(new TextBlock{Text="КАТЕГОРИИ",FontSize=11,Foreground=Ink("#979DAD"),Margin=new Thickness(10,18,0,8)});
    var b=categories[tag]=new Button{HorizontalContentAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(0,1,0,1),Padding=new Thickness(3,9,3,9)};
    b.Click+=(s,e)=>{category=tag;RefreshList();};genres.Children.Add(b);
   }
   Get<TextBox>("Query").TextChanged+=(s,e)=>RefreshList();
   On("Clear",()=>Get<TextBox>("Query").Clear());
   On("Order",()=>{sort=(sort+1)%4;RefreshList();});
   On("Length",()=>{span=(span+1)%4;RefreshList();});
   On("Shuffle",()=>{if(list.Count==0)return;int n=random.Next(list.Count);if(list.Count>1&&selected==list[n])n=(n+1)%list.Count;Start(list[n],0,true);});
   On("BackSong",()=>StepSong(-1));On("NextSong",()=>StepSong(1));
   On("PlaySong",()=>{if(selected!=null)Toggle(selected);else if(list.Count>0)Start(list[0],0,true);});
   On("Halt",()=>{StopSong();position=0;UpdateBar();});
   On("AddSong",()=>{if(selected!=null)Add(selected);});
   var seek=Get<Slider>("SeekSong");
   seek.PreviewMouseLeftButtonDown+=(s,e)=>{if(selected==null)return;sliding=true;StopSong();};
   seek.AddHandler(Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler((s,e)=>{if(sliding){sliding=false;if(selected!=null)Start(selected,seek.Value,false);}}),true);
   timer.Tick+=(s,e)=>{
    if(audio==null||sliding)return;
    if(audio.error!=null){var message=audio.error;StopSong();Msg(message);return;}
    if(audio.stopped){StopSong();position=0;UpdateBar();return;}
    position=Math.Min(Sec(selected),origin+audio.finished*.02);UpdateBar();
   };
   window.PreviewKeyDown+=(s,e)=>{
    if(e.Key==Key.Escape){window.Close();return;}
    if(Keyboard.FocusedElement is TextBox&&e.Key!=Key.Enter)return;
    if(e.Key==Key.Space){if(selected!=null)Toggle(selected);else StepSong(1);e.Handled=true;}
    if(e.Key==Key.Enter&&list.Count>0){Keyboard.ClearFocus();Start(list[0],0,true);e.Handled=true;}
   };
   window.Closed+=(s,e)=>{closing=true;timer.Stop();StopSong();};
   window.Loaded+=(s,e)=>timer.Start();
   selected=catalog.FirstOrDefault(x=>Path.GetFileName(edit.p.music)==x[2]);
   RefreshList();UpdateBar();
  }
#if TEST
  public void Check(string dir){
   if(list.Count!=catalog.Length)throw new Exception("filter");
   var query=Get<TextBox>("Query");query.Text="фонк";if(list.Count!=1)throw new Exception("search");query.Clear();
   category="Бои и экшен";RefreshList();if(list.Count<10)throw new Exception("tag");
   span=3;RefreshList();if(list.Any(x=>Sec(x)<60))throw new Exception("length");
   category="Все треки";span=0;sort=0;RefreshList();
   ui.Measure(new Size(960,640));ui.Arrange(new Rect(0,0,960,640));ui.UpdateLayout();
   var img=new System.Windows.Media.Imaging.RenderTargetBitmap(960,640,96,96,PixelFormats.Pbgra32);img.Render(ui);
   var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(img));using(var f=File.Create(Path.Combine(dir,"music.png")))png.Save(f);
   window.Close();
  }
#endif
  void StepSong(int direction){
   if(list.Count==0)return;int i=list.IndexOf(selected);
   Start(list[i<0?0:(i+direction+list.Count)%list.Count],0,true);
  }
  void StopSong(){
   ticket++;loading=false;
   if(audio!=null){audio.Cancel();audio=null;}
   Highlight();
  }
  void UpdateBar(){
   var slider=Get<Slider>("SeekSong");
   slider.IsEnabled=Btn("AddSong").IsEnabled=selected!=null;
   slider.Maximum=selected==null?1:Sec(selected);
   if(!sliding)slider.Value=position;
   Get<TextBlock>("Elapsed").Text=Duration(position)+"  /  "+Duration(selected==null?0:Sec(selected));
   if(!loading)Msg(selected==null?"Выберите трек, чтобы послушать его перед монтажом":selected[0]+"    /    "+selected[1]+"    •    "+selected[4]);
  }
  void Highlight(){
   foreach(var tile in tiles){
    bool active=tile.Key==selected;
    tile.Value.Background=Ink(active?"#284561":"#252B36");
    toggles[tile.Key].Content=active&&Playing?"Ⅱ":active&&loading?"…":"▶";
   }
   Btn("PlaySong").Content=Playing?"Ⅱ":"▶";
  }
  void Toggle(string[] song){
   if(song==selected&&(Playing||loading)){StopSong();UpdateBar();return;}
   Start(song,song==selected?position:0,false);
  }
  async void Add(string[] song){
   StopSong();selected=song;position=0;int id=ticket;loading=true;Highlight();
   Msg("Подготовка для A2   •   "+song[0]);
   try{var file=await Task.Run(()=>GetTrack(song,dir));if(id!=ticket||closing)return;chosen=file;window.Close();}
   catch(Exception ex){if(id==ticket){loading=false;Highlight();Msg("Не удалось добавить   •   "+ex.Message);}}
  }
  async void Start(string[] song,double at,bool scroll){
   StopSong();selected=song;origin=position=at>=Sec(song)-.05?0:at;UpdateBar();
   if(scroll&&tiles.ContainsKey(song))tiles[song].BringIntoView();
   int id=ticket;loading=true;Highlight();Msg((IsLocal(song)?"Открытие":"Загрузка")+"   •   "+song[0]);
   try{
    var file=await Task.Run(()=>GetTrack(song,dir));if(closing||id!=ticket)return;
    playingFile=file;loading=false;audio=new SoundBus();audio.play=true;
    audio.Start("-ss "+F(origin)+" -i "+Q(playingFile)+" -vn -af volume=0.25");
    Highlight();UpdateBar();
   }catch(Exception ex){if(id==ticket){loading=false;Highlight();Msg("Не удалось открыть   •   "+ex.Message);}}
  }
  void Favorite(string[] song,Button star){
   if(!stars.Add(song[3]))stars.Remove(song[3]);
   try{Directory.CreateDirectory(dir);File.WriteAllLines(FavoritesPath,stars);}catch(Exception ex){Msg(ex.Message);}
   StarStyle(song,star);
   if(category==fav)RefreshList();else Counts();
  }
  void StarStyle(string[] song,Button star){
   bool isFav=stars.Contains(song[3]);star.Content=isFav?"★":"☆";star.Foreground=Ink(isFav?"#FCD37A":"#969BAB");
  }
  bool In(string tag,string[] song){return tag=="Все треки"||tag==fav&&stars.Contains(song[3])||tag==local&&IsLocal(song)||tag==song[4];}
  void Counts(){
   foreach(var entry in categories){
    var row=new DockPanel{Width=140};
    var count=new TextBlock{Text=catalog.Count(x=>In(entry.Key,x)).ToString(),Foreground=Ink("#B9B2E5"),VerticalAlignment=VerticalAlignment.Center};
    DockPanel.SetDock(count,Dock.Right);row.Children.Add(count);
    row.Children.Add(new TextBlock{Text=entry.Key});entry.Value.Content=row;
    entry.Value.Background=Ink(entry.Key==category?"#2D5686":"#1E2530");
   }
  }
  void RefreshList(){
   string query=Get<TextBox>("Query").Text.Trim().ToLowerInvariant();Get<TextBlock>("Hint").Visibility=query==""?Visibility.Visible:Visibility.Collapsed;
   var terms=query.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
   var find=catalog.Where(x=>In(category,x)&&terms.All(t=>(x[0]+" "+x[1]+" "+x[4]+" "+x[8]).ToLowerInvariant().Contains(t))&&(span==0||span==1&&Sec(x)<30||span==2&&Sec(x)>=30&&Sec(x)<60||span==3&&Sec(x)>=60));
   list=(sort==0?find.OrderBy(x=>x[0]):sort==1?find.OrderBy(Sec):sort==2?find.OrderByDescending(Sec):find.OrderBy(x=>x[1])).ToList();
   Btn("Length").Content=new[]{"Любая длина","До 30 с","30–59 с","От минуты"}[span]+"   ▾";
   Btn("Order").Content=new[]{"По названию","Короткие первыми","Длинные первыми","По автору"}[sort]+"   ▾";
   Get<TextBlock>("Found").Text=category+"    /    "+list.Count;
   Get<TextBlock>("Summary").Text=catalog.Length+" треков    •    "+catalog.Select(x=>x[4]).Distinct().Count()+" категорий    •    "+Duration(catalog.Sum(x=>Sec(x))).Split(':')[0]+" мин";
   var rows=Get<StackPanel>("Rows");rows.Children.Clear();tiles.Clear();toggles.Clear();
   Counts();
   if(list.Count==0)rows.Children.Add(new TextBlock{Text=category==fav?"Нажмите ☆ рядом с треком, чтобы добавить его в избранное.":"Нет совпадений. Смените категорию или фильтр длины.",Margin=new Thickness(12,30,8,2),Foreground=Ink("#A8ACBC"),TextWrapping=TextWrapping.Wrap});
   foreach(var song in list){
    var row=new DockPanel{Margin=new Thickness(7,0,7,0)};
    var tile=tiles[song]=new Border{CornerRadius=new CornerRadius(12),Height=60,Margin=new Thickness(0,0,3,5),Child=row};
    var left=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,9,0)};DockPanel.SetDock(left,Dock.Left);row.Children.Add(left);
    var star=new Button{Background=Brushes.Transparent,FontSize=18,Padding=new Thickness(4),ToolTip="Избранное"};StarStyle(song,star);star.Click+=(s,e)=>Favorite(song,star);left.Children.Add(star);
    var play=toggles[song]=new Button{Width=33,Height=32,Padding=new Thickness(1),Background=Ink("#364154"),ToolTip="Прослушать полностью / пауза"};play.Click+=(s,e)=>Toggle(song);left.Children.Add(play);
    var actions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(actions,Dock.Right);row.Children.Add(actions);
    actions.Children.Add(new TextBlock{Text=song[4],Width=98,Foreground=Ink(colors[Array.IndexOf(catalog.Select(x=>x[4]).Distinct().ToArray(),song[4])%colors.Length]),FontSize=12,VerticalAlignment=VerticalAlignment.Center});
    actions.Children.Add(new TextBlock{Text=Duration(Sec(song)),FontFamily=new FontFamily("Consolas"),Width=53,VerticalAlignment=VerticalAlignment.Center});
    var page=new Button{Content="↗",FontSize=16,Background=Brushes.Transparent,ToolTip="Источник и лицензия   •   "+song[7]};page.Click+=(s,e)=>{try{Process.Start(new ProcessStartInfo(song[7]){UseShellExecute=true});}catch(Exception ex){Msg(ex.Message);}};actions.Children.Add(page);
    var add=new Button{Content="＋  A2",Background=Ink("#1E69C3"),ToolTip="Добавить в проект вместо текущего фона"};add.Click+=(s,e)=>Add(song);actions.Children.Add(add);
    var title=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Cursor=Cursors.Hand,ToolTip=song[0]+"   •   "+song[1]+"   •   CC0"};
    title.Children.Add(new TextBlock{Text=song[0],FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=14});
    title.Children.Add(new TextBlock{Text=song[1],Foreground=Ink("#ABAFBD"),FontSize=12,Margin=new Thickness(0,2,0,0),TextTrimming=TextTrimming.CharacterEllipsis});title.MouseLeftButtonDown+=(s,e)=>Toggle(song);row.Children.Add(title);
    rows.Children.Add(tile);
   }
   Highlight();Get<ScrollViewer>("Viewport").ScrollToHome();
  }
 }
}
