// Kadrift. Copyright (C) 2026 [Gyarumay]
// Свободное ПО: вы можете распространять и изменять его на
// условиях GNU GPL версии 3 или (по вашему выбору) любой более
// поздней. Программа распространяется без каких-либо гарантий.
// Подробности в файле LICENSE.

using System.Net.Http;
using System.Net.Http.Headers;
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

partial class Editor {
 internal static double VideoDuration(string file){return Probe(file).duration;}
 void ChooseStudio(){
  if(busy)return;
  var pick=new OpenFileDialog{Filter="Видео|*.mp4;*.mov;*.mkv;*.webm;*.avi"};
  if(pick.ShowDialog(win)==true){Stop();new Studio(win,pick.FileName).ShowDialog();}
 }
}
partial class Studio:Window {
 readonly string input,folder;
 string active;
 TextBox subs=new TextBox{AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,TextWrapping=TextWrapping.Wrap,Background=Brushes.Transparent,BorderThickness=new Thickness(0),CaretBrush=Brushes.White,Foreground=Brushes.White,Padding=new Thickness(4),FontSize=14};
 TextBlock status=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=Brush("#B2C7E0"),Margin=new Thickness(4,8,4,0)};
 ComboBox lang=new ComboBox{ItemsSource=new[]{"auto","ru","en","uk","de","fr","es","ja","zh"},SelectedIndex=0,Width=75,Margin=new Thickness(4)};
 ComboBox length=new ComboBox{ItemsSource=new[]{"5","10","15","20","30","45","60","90","120","180","300","600"},IsEditable=true,Text="30",Width=80,Margin=new Thickness(4),ToolTip="Выберите или введите число секунд"};
 ComboBox mode=new ComboBox{ItemsSource=new[]{"Всё видео","По речи"},SelectedIndex=0,Width=125,Margin=new Thickness(4)};
 StackPanel panel=new StackPanel();
 WrapPanel row;
 bool running;
 volatile Process worker;
 volatile bool cancelled;
 static SolidColorBrush Brush(string hex){return (SolidColorBrush)new BrushConverter().ConvertFromString(hex);}
 void Row(string title){
  row=new WrapPanel();
  panel.Children.Add(new Border{Child=row,Background=Brush("#16FFFFFF"),Padding=new Thickness(12,6,9,6),CornerRadius=new CornerRadius(14),Margin=new Thickness(0,0,0,7)});
  row.Children.Add(new TextBlock{Text=title,Width=109,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,Foreground=Brush("#E6EBF6")});
 }
 void ActionButton(string title,Func<Task> run){
  var b=new Button{Content=title,Padding=new Thickness(12,7,12,7),Margin=new Thickness(3),Foreground=Brushes.White,Background=Brush("#384760"),BorderThickness=new Thickness(0)};
  if(title=="Автосубтитры"||title=="Нарезать")b.Background=Brush("#1378ED");
  row.Children.Add(b);
  b.Click+=async(s,e)=>{
   if(running)return;
   try{running=true;cancelled=false;subs.IsReadOnly=true;panel.IsEnabled=false;await run();}
   catch(OperationCanceledException){status.Text="Обработка остановлена.";}
   catch(Exception ex){status.Text=ex.Message.Substring(0,Math.Min(340,ex.Message.Length));}
   finally{running=false;panel.IsEnabled=true;subs.IsReadOnly=false;}
  };
 }
 Task Done(){return Task.FromResult(0);}
 public Studio(Window owner,string path){
  Editor.DarkChrome(this);
  if(owner!=null)Resources.MergedDictionaries.Add(owner.Resources);
  Owner=owner!=null&&owner.IsLoaded?owner:null;WindowStartupLocation=WindowStartupLocation.CenterOwner;Width=830;Height=640;MinHeight=540;MinWidth=740;
  Background=Editor.Frost();Foreground=Brushes.White;Title="Kadrift 2.1.0   /   Субтитры, автонарезка и публикация";
  input=active=path;
  folder=Path.Combine(Path.GetDirectoryName(input),"Kadrift-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,5));
  var dock=new DockPanel{Margin=new Thickness(20)};Content=dock;
  DockPanel.SetDock(panel,Dock.Top);dock.Children.Add(panel);
  DockPanel.SetDock(status,Dock.Bottom);dock.Children.Add(status);
  var editor=new Grid();editor.Children.Add(subs);
  var empty=new TextBlock{Text="Здесь появятся субтитры. Распознайте речь или откройте SRT.",Foreground=Brush("#A7B3C5"),Margin=new Thickness(6),FontSize=14,IsHitTestVisible=false,TextWrapping=TextWrapping.Wrap};
  editor.Children.Add(empty);
  subs.TextChanged+=(s,e)=>empty.Visibility=subs.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
  dock.Children.Add(new Border{Background=Brush("#62091018"),Padding=new Thickness(10),CornerRadius=new CornerRadius(14),Child=editor});
  panel.Children.Add(new TextBlock{Text=Path.GetFileName(input),ToolTip=input,FontSize=22,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(2,0,0,17)});
  Row("Язык речи");row.Children.Add(lang);
  ActionButton("Автосубтитры",Transcribe);
  ActionButton("Открыть SRT",()=>{var d=new OpenFileDialog{Filter="Субтитры|*.srt"};if(d.ShowDialog(this)==true)subs.Text=File.ReadAllText(d.FileName);return Done();});
  ActionButton("Сохранить SRT",()=>{var d=new SaveFileDialog{Filter="Субтитры|*.srt",FileName=Path.GetFileNameWithoutExtension(input)};if(d.ShowDialog(this)==true){
   if(!d.FileName.EndsWith(".srt",StringComparison.OrdinalIgnoreCase))throw new IOException("Сохраните файл с расширением .srt");
   File.WriteAllText(d.FileName,subs.Text);
  }return Done();});
  ActionButton("Вшить в MP4",Burn);
  Row("Автонарезка");row.Children.Add(mode);row.Children.Add(length);row.Children.Add(new TextBlock{Text="сек.",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(2,0,8,0)});ActionButton("Нарезать",Clips);
  ActionButton("Папка результатов",()=>{Directory.CreateDirectory(folder);Process.Start("explorer.exe",Quote(folder));return Done();});
  Row("Публикация");ActionButton("Выбрать MP4",()=>{var d=new OpenFileDialog{Filter="Видео|*.mp4"};if(d.ShowDialog(this)==true)active=d.FileName;Ready();return Done();});
  ActionButton("Просмотр",()=>{Process.Start(new ProcessStartInfo(active){UseShellExecute=true});return Done();});
  ActionButton("YouTube • лично",()=>Upload(false));ActionButton("TikTok • черновик",()=>Upload(true));
  panel.Children.Add(new TextBlock{Text="«Всё видео» делит запись по времени. «По речи» выбирает до пяти фрагментов заданной длины или короче.",TextWrapping=TextWrapping.Wrap,Foreground=Brush("#B9C9E0"),Margin=new Thickness(3,5,3,14)});
  Closing+=(s,e)=>{
   if(!running)return;
   e.Cancel=true;
   var pr=worker;
   if(pr!=null&&MessageBox.Show(this,"Остановить обработку?","Kadrift",MessageBoxButton.YesNo)==MessageBoxResult.Yes){
    cancelled=true;
    try{if(!pr.HasExited)pr.Kill();}catch(InvalidOperationException ex){Diagnostics.Log(ex);}
   }
  };Ready();
 }
 void Ready(){status.Text="Для просмотра и загрузки   ·   "+Path.GetFileName(active);status.ToolTip=active;}
 static string Quote(string s){return "\""+s+"\"";}
 static string root=AppDomain.CurrentDomain.BaseDirectory;
 async Task Execute(string exe,string args,string cwd){
  await Task.Run(()=>{
   using(var pr=Process.Start(new ProcessStartInfo(exe=="ffmpeg"?MediaTools.Find(exe):Path.Combine(root,exe+".exe"),args){WorkingDirectory=cwd,UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true})){
    worker=pr;
    var output=pr.StandardOutput.ReadToEndAsync();string err=pr.StandardError.ReadToEnd();pr.WaitForExit();output.Wait();
    worker=null;
    if(cancelled)throw new OperationCanceledException();
    if(pr.ExitCode!=0)throw new Exception(exe+" • "+err.Substring(Math.Max(0,err.Length-300)));
   }
  });
 }
 Task FF(string args,string cwd){return Execute("ffmpeg","-v error -nostdin -n "+args,cwd);}
 async Task Transcribe(){
  if(subs.Text.Length>0&&MessageBox.Show(this,"Заменить текущий текст?","Распознавание",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  if(!File.Exists(Path.Combine(root,"whisper-cli.exe"))||!File.Exists(Path.Combine(root,"ggml-base.bin")))throw new FileNotFoundException("Распакуйте whisper-cli.exe, его DLL и ggml-base.bin рядом с Kadrift.exe.");
  var temp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"))).FullName;
  try{
   status.Text="Извлечение звука…";
   await FF("-i "+Quote(input)+" -vn -ac 1 -ar 16000 -c:a pcm_s16le speech.wav",temp);
   status.Text="Whisper распознаёт речь на этом компьютере…";
   await Execute("whisper-cli","-m "+Quote(Path.Combine(root,"ggml-base.bin"))+" -f speech.wav -l "+lang.SelectedItem+" -osrt -ml 35 -sow",temp);
   subs.Text=File.ReadAllText(Path.Combine(temp,"speech.wav.srt"));
   status.Text=subs.Text.Trim().Length==0?"Речь не найдена.":"Распознавание завершено. Проверьте текст и сохраните SRT.";
  }finally{foreach(var n in new[]{"speech.wav","speech.wav.srt"})File.Delete(Path.Combine(temp,n));Directory.Delete(temp);}
 }
 static string Num(double n){return n.ToString("0.###",CultureInfo.InvariantCulture);}
 const string Encode=" -map 0:v:0 -map 0:a:0? -c:v libx264 -preset veryfast -crf 18 -pix_fmt yuv420p -c:a aac -b:a 192k -movflags +faststart ";
 async Task Burn(){
  Segments(subs.Text,30);
  Directory.CreateDirectory(folder);string name=Guid.NewGuid().ToString("N").Substring(0,8);
  File.WriteAllText(Path.Combine(folder,name+".srt"),subs.Text);
  status.Text="Создание копии с субтитрами…";
  await FF("-i "+Quote(input)+" -vf \"subtitles="+name+".srt:force_style='FontName=Arial,FontSize=15,Bold=1,Outline=2,MarginV=28'\""+Encode+name+".mp4",folder);
  active=Path.Combine(folder,name+".mp4");Ready();
 }
 internal static List<double[]> Segments(string text,int limit){
  var result=new List<double[]>();double start=-1,end=0,last=-1;
  foreach(Match m in Regex.Matches(text,@"(?m)^(\d\d:\d\d:\d\d,\d{3})\s+-->\s+(\d\d:\d\d:\d\d,\d{3})")){
   double a=TimeSpan.ParseExact(m.Groups[1].Value,@"hh\:mm\:ss\,fff",CultureInfo.InvariantCulture).TotalSeconds;
   double b=TimeSpan.ParseExact(m.Groups[2].Value,@"hh\:mm\:ss\,fff",CultureInfo.InvariantCulture).TotalSeconds;
   if(b<=a||a<last||limit<=0)throw new Exception("Проверьте порядок и длительность реплик.");
   last=a;
   if(start>=0&&(a-end>2||b-start>limit)){result.Add(new[]{start,end});start=-1;}
   if(start<0){start=a;end=b;}else end=Math.Max(end,b);
   while(end-start>limit){result.Add(new[]{start,start+limit});start+=limit;}
  }
  if(start>=0)result.Add(new[]{start,end});
  if(result.Count==0)throw new Exception("Сначала распознайте речь или откройте SRT.");
  return result.OrderByDescending(x=>x[1]-x[0]).Take(5).OrderBy(x=>x[0]).ToList();
 }
 internal static List<double[]> Parts(double duration,int seconds){
  if(seconds<1||!(duration>0)||double.IsInfinity(duration))throw new Exception("Проверьте длительность видео.");
  var parts=new List<double[]>();
  for(double t=0;t<duration;t+=seconds)parts.Add(new[]{t,Math.Min(t+seconds,duration)});
  return parts;
 }
 Task Clips(){return MakeClips(true);}
 async Task MakeClips(bool reveal,bool vertical=false,int[] selectedParts=null){
  int seconds;
  if(!int.TryParse(length.Text,out seconds)||seconds<1)throw new Exception("Введите целое число секунд от 1.");
  List<double[]> list;
  if(mode.SelectedIndex==0){
   status.Text="Определение длительности…";
   double duration=await Task.Run(()=>Editor.VideoDuration(input));
   list=Parts(duration,seconds);
  }else{
  if(string.IsNullOrWhiteSpace(subs.Text))await Transcribe();
  list=Segments(subs.Text,seconds);
  }
  if(selectedParts!=null&&selectedParts.Length==0)return;
  int[] numbers=Enumerable.Range(1,list.Count).ToArray();
  if(reveal){
   var rows=list.Select((x,id)=>new CutRow(id,"",x[0],x[1]-x[0],true,null,input,(x[0]+x[1])*.5)).ToList();
   var pick=new CutPicker(rows);var stack=new StackPanel{Margin=new Thickness(20)};stack.Children.Add(pick);
   var dialog=new Window{Owner=this,Title="Автонарезка  /  Выбор фрагментов",Width=520,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Brush("#252B37"),Foreground=Brushes.White,Content=stack};
   Editor.DarkChrome(dialog);
   if(Owner!=null)dialog.Resources.MergedDictionaries.Add(Owner.Resources);
   dialog.Background=Editor.Frost();
   var crop=new CheckBox{Content="Shorts 9:16 • обрезать по центру, 1080 × 1920",IsChecked=false,Foreground=Brushes.White,Margin=new Thickness(0,14,0,10)};
   stack.Children.Add(crop);
   var ok=new Button{Background=Brush("#177BEF"),Content="Сохранить отдельными MP4",Padding=new Thickness(12,9,12,9)};
   ok.Click+=(s,e)=>dialog.DialogResult=true;stack.Children.Add(ok);
   pick.Changed=()=>ok.IsEnabled=rows.Any(row=>row.Checked);
   if(dialog.ShowDialog()!=true){Ready();return;}
   vertical=crop.IsChecked==true;selectedParts=rows.Where(row=>row.Checked).Select(row=>row.Index).ToArray();
  }
  if(selectedParts!=null){
   numbers=selectedParts.Select(index=>index+1).ToArray();
   list=selectedParts.Select(index=>list[index]).ToList();
  }
  var dir=Directory.CreateDirectory(Path.Combine(folder,"Clips-"+Guid.NewGuid().ToString("N").Substring(0,6))).FullName;
  int i=0;
  foreach(var x in list){
   status.Text="Автонарезка  •  "+(++i)+" / "+list.Count;
   await FF("-ss "+Num(x[0])+" -i "+Quote(input)+" -t "+Num(x[1]-x[0])+(vertical?" -vf scale=1080:1920:force_original_aspect_ratio=increase,crop=1080:1920,setsar=1":"")+Encode+(vertical?"Shorts-":"Clip-")+numbers[i-1].ToString("D3")+".mp4",dir);
  }
  status.Text="Готово клипов: "+i+". Для публикации нажмите «Выбрать MP4».";
  if(reveal)Process.Start("explorer.exe",Quote(dir));
 }

 static string Url(string s){return Uri.EscapeDataString(s);}
 static string Base64(byte[] b){return Convert.ToBase64String(b).TrimEnd('=').Replace('+','-').Replace('/','_');}
 static async Task<string> SignIn(bool tik,string key,string secret,HttpClient http){
  string state=Guid.NewGuid().ToString("N"),verifier=Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N");
  byte[] hash=System.Security.Cryptography.SHA256.Create().ComputeHash(Encoding.ASCII.GetBytes(verifier));
  string challenge=tik?BitConverter.ToString(hash).Replace("-","").ToLowerInvariant():Base64(hash);
  string redirect="http://127.0.0.1:49327/callback/";
  string auth=(tik?"https://www.tiktok.com/v2/auth/authorize/?scope=video.upload&client_key=":"https://accounts.google.com/o/oauth2/v2/auth?scope=https%3A%2F%2Fwww.googleapis.com%2Fauth%2Fyoutube.upload&client_id=")+Url(key)+"&response_type=code&redirect_uri="+Url(redirect)+"&state="+state+"&code_challenge="+challenge+"&code_challenge_method=S256";
  string code;
  using(var server=new HttpListener()){
   server.Prefixes.Add(redirect);server.Start();
   Process.Start(new ProcessStartInfo(auth){UseShellExecute=true});
   var wait=server.GetContextAsync();
   if(await Task.WhenAny(wait,Task.Delay(180000))!=wait)throw new Exception("Время входа истекло.");
   var ctx=await wait;var query=ctx.Request.QueryString;
   ctx.Response.Close(Encoding.UTF8.GetBytes("Return to Kadrift."),false);
   code=query["code"];
   if(query["state"]!=state||String.IsNullOrEmpty(code))throw new Exception("Вход не подтверждён.");
  }
  var form=new Dictionary<string,string>{{tik?"client_key":"client_id",key},{"client_secret",secret},{"code",code},{"redirect_uri",redirect},{"grant_type","authorization_code"},{"code_verifier",verifier}};
  var res=await http.PostAsync(tik?"https://open.tiktokapis.com/v2/oauth/token/":"https://oauth2.googleapis.com/token",new FormUrlEncodedContent(form));
  if(!res.IsSuccessStatusCode)throw new Exception("Ошибка OAuth. Проверьте настройки приложения и права.");
  return new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(await res.Content.ReadAsStringAsync())["access_token"].ToString();
 }
 async Task Upload(bool tik){
  string service=tik?"TikTok":"YouTube";
  string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Kadrift",service+".json");
  if(!File.Exists(config)){
   if(MessageBox.Show(this,"Для прямой загрузки настройте "+config+" по инструкции 1.1. Открыть страницу загрузки в браузере и показать файл?","Kadrift",MessageBoxButton.YesNo)==MessageBoxResult.Yes){
    Process.Start("explorer.exe","/select,"+Quote(active));
    Process.Start(new ProcessStartInfo(tik?"https://www.tiktok.com/upload":"https://www.youtube.com/upload"){UseShellExecute=true});
   }return;
  }
  if(!active.EndsWith(".mp4",StringComparison.OrdinalIgnoreCase))throw new Exception("Выберите MP4.");
  var json=new JavaScriptSerializer();
  var cfg=json.Deserialize<Dictionary<string,string>>(File.ReadAllText(config));
  if(MessageBox.Show(this,"После входа загрузить "+(tik?"в черновики TikTok":"на YouTube с доступом «Только я»")+"?\n"+active,"Kadrift",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  status.Text="Подтвердите вход в браузере…";
  using(var file=File.OpenRead(active))
  using(var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromMinutes(90)}){
   string token=await SignIn(tik,cfg["id"],cfg["secret"],http);
   status.Text="Загрузка в "+service+"…";
   long size=file.Length,chunk=Math.Min(size,16L*1024*1024);
   if(chunk==0)throw new Exception("Пустой файл.");
   long count=size/chunk;
   var init=new HttpRequestMessage(HttpMethod.Post,tik?"https://open.tiktokapis.com/v2/post/publish/inbox/video/init/":"https://www.googleapis.com/upload/youtube/v3/videos?uploadType=resumable&part=snippet,status");
   init.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
   string title=Path.GetFileNameWithoutExtension(active).Replace("<","").Replace(">","");
   if(title.Length>95)title=title.Substring(0,95);
   init.Content=new StringContent(tik?json.Serialize(new{source_info=new{source="FILE_UPLOAD",video_size=size,chunk_size=chunk,total_chunk_count=count}}):json.Serialize(new{snippet=new{title=title},status=new{privacyStatus="private"}}),Encoding.UTF8,"application/json");
   if(!tik){init.Headers.Add("X-Upload-Content-Length",size.ToString());init.Headers.Add("X-Upload-Content-Type","video/mp4");}
   var start=await http.SendAsync(init);start.EnsureSuccessStatusCode();
   Uri target;
   if(tik){
    dynamic obj=json.DeserializeObject(await start.Content.ReadAsStringAsync());
    if(obj["error"]["code"]!="ok")throw new Exception("TikTok: "+obj["error"]["code"]);
    target=new Uri((string)obj["data"]["upload_url"]);
   }else target=start.Headers.Location;
   if(target==null||target.Scheme!="https")throw new Exception("Нет адреса загрузки.");
   if(!tik){
    var put=new HttpRequestMessage(HttpMethod.Put,target);
    put.Content=new StreamContent(file);put.Content.Headers.ContentType=new MediaTypeHeaderValue("video/mp4");
    var result=await http.SendAsync(put);result.EnsureSuccessStatusCode();
    status.Text="Загружено. Откройте YouTube Studio для проверки и публикации.";
   }else{
    for(long i=0;i<count;i++){
     long pos=file.Position;int len=(int)(i==count-1?size-pos:chunk);
     byte[] part=new byte[len];
     for(int read=0;read<len;){int n=await file.ReadAsync(part,read,len-read);if(n==0)throw new EndOfStreamException();read+=n;}
     using(var body=new ByteArrayContent(part)){
      body.Headers.ContentType=new MediaTypeHeaderValue("video/mp4");body.Headers.ContentRange=new ContentRangeHeaderValue(pos,pos+len-1,size);
      var result=await http.PutAsync(target,body);result.EnsureSuccessStatusCode();
     }
     status.Text="TikTok  •  "+(i+1)+" / "+count;
    }
    status.Text="Файл передан. Завершите публикацию через уведомление в TikTok.";
   }
  }
 }
}
