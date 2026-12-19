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
class SoundBus {
 [StructLayout(LayoutKind.Sequential,Pack=2)]struct Format {public ushort tag,channels;public uint rate,bytes;public ushort align,bits,extra;}
 [DllImport("winmm.dll")]static extern int waveOutOpen(out IntPtr h,int device,ref Format format,IntPtr callback,IntPtr user,int flags);
 [DllImport("winmm.dll")]static extern int waveOutPrepareHeader(IntPtr h,IntPtr header,int size);
 [DllImport("winmm.dll")]static extern int waveOutUnprepareHeader(IntPtr h,IntPtr header,int size);
 [DllImport("winmm.dll")]static extern int waveOutWrite(IntPtr h,IntPtr header,int size);
 [DllImport("winmm.dll")]static extern int waveOutReset(IntPtr h);
 [DllImport("winmm.dll")]static extern int waveOutClose(IntPtr h);
 [DllImport("winmm.dll")]static extern int waveOutPause(IntPtr h);
 [DllImport("winmm.dll")]static extern int waveOutRestart(IntPtr h);
 public volatile int peak,submitted,finished;
 public volatile bool stopped;
 public volatile string error;
 public readonly TaskCompletionSource<bool> primed=new TaskCompletionSource<bool>();
 public volatile bool play;
 volatile Process process;
 const int Size=48,Chunk=3840;
 void Check(int code){if(code!=0)throw new Exception("Windows Audio, код "+code+". Проверьте устройство вывода.");}
 public void Cancel(){stopped=true;primed.TrySetResult(false);var pr=process;if(pr!=null)try{if(!pr.HasExited)pr.Kill();}catch(Exception failureToLog){Diagnostics.Log(failureToLog);}}
 public void Start(string cmd){
  Task.Run(()=>Pump(cmd));
 }
 void Pump(string cmd){
  IntPtr h=IntPtr.Zero;var bufs=new IntPtr[5];var ready=new bool[5];
  try{
   var format=new Format{tag=1,channels=2,rate=48000,bytes=192000,align=4,bits=16};
   Check(waveOutOpen(out h,-1,ref format,IntPtr.Zero,IntPtr.Zero,0));Check(waveOutPause(h));
   var pi=new ProcessStartInfo(MediaTools.Find("ffmpeg"),"-v error -nostdin "+cmd+" -ar 48000 -ac 2 -f s16le -"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
   using(var pr=Process.Start(pi)){
    process=pr;
    try{
     var log=pr.StandardError.ReadToEndAsync();var stdout=pr.StandardOutput.BaseStream;var bytes=new byte[Chunk];int ix=0;
     while(!stopped){
      var b=bufs[ix];
      if(b==IntPtr.Zero){
       b=bufs[ix]=Marshal.AllocHGlobal(Size+Chunk);for(int j=0;j<Size;j+=4)Marshal.WriteInt32(b,j,0);
       Marshal.WriteIntPtr(b,IntPtr.Add(b,Size));Marshal.WriteInt32(b,8,Chunk);
       Check(waveOutPrepareHeader(h,b,Size));ready[ix]=true;
      }else{
       while(!stopped&&(Marshal.ReadInt32(b,24)&1)==0)System.Threading.Thread.Sleep(2);
       if(stopped)break;finished++;
      }
      int count=0;while(count<Chunk&&!stopped){int n=stdout.Read(bytes,count,Chunk-count);if(n==0)break;count+=n;}
      if(count==0||stopped)break;
      int pk=0;for(int j=0;j<count-1;j+=2)pk=Math.Max(pk,Math.Abs((int)BitConverter.ToInt16(bytes,j)));
      peak=pk;Marshal.Copy(bytes,0,IntPtr.Add(b,Size),count);Marshal.WriteInt32(b,8,count);
      Check(waveOutWrite(h,b,Size));submitted++;ix=(ix+1)%bufs.Length;
      if(submitted==1){primed.TrySetResult(true);while(!play&&!stopped)System.Threading.Thread.Sleep(1);if(!stopped)Check(waveOutRestart(h));}
     }
     if(!stopped){
      pr.WaitForExit();if(pr.ExitCode!=0)throw new Exception(log.Result);
      foreach(var b in bufs)if(b!=IntPtr.Zero)while(!stopped&&(Marshal.ReadInt32(b,24)&1)==0)System.Threading.Thread.Sleep(2);
      finished=submitted;
     }
    }finally{process=null;try{if(!pr.HasExited)pr.Kill();}catch(Exception failureToLog){Diagnostics.Log(failureToLog);}}
   }
  }catch(Exception e){if(!stopped)error=e.Message;}
  finally{
   primed.TrySetResult(false);
   if(h!=IntPtr.Zero){waveOutReset(h);for(int i=0;i<bufs.Length;i++)if(bufs[i]!=IntPtr.Zero){if(ready[i])waveOutUnprepareHeader(h,bufs[i],Size);Marshal.FreeHGlobal(bufs[i]);}waveOutClose(h);}
   peak=0;stopped=true;
  }
 }
}
partial class Editor{
 SoundBus bus;
 double lastPeak;
 string SoundGraph(Project project,Clip c,ref string input,out int next,double sourceTime,double timelineTime,bool original){
  int tracks=assets[c.file].tracks;next=1;
  string graph="",src="[0:a:"+Math.Min(Math.Max(0,c.stream),Math.Max(0,tracks-1))+"]";
  if(tracks==0){input+=" -f lavfi -i anullsrc=r=48000:cl=stereo";src="[1:a]";next++;}
  else if(c.stream<0&&tracks>1){
   for(int i=0;i<tracks;i++)graph+="[0:a:"+i+"]";
   graph+="amix=inputs="+tracks+":duration=longest:normalize=0[all];";src="[all]";
  }
  string format="aresample=48000,aformat=sample_fmts=fltp:channel_layouts=stereo,asetpts=PTS-STARTPTS,asetnsamples=n=480:p=0";
  string a=src+format;
  if(c.lowcut)a+=",highpass=f=85";
  if(c.clean)a+=",afftdn=nr=12:nf=-35";
  if(c.bass!=0)a+=",bass=g="+F(c.bass)+":f=130";
  if(c.treble!=0)a+=",treble=g="+F(c.treble)+":f=4500";
  if(c.compressor)a+=",acompressor=threshold=0.1:ratio=4:attack=10:release=180:makeup=1.6";
  if(c.pan!=0)a+=",pan=stereo|c0="+F(1-Math.Max(c.pan,0)/100)+"*c0|c1="+F(1+Math.Min(c.pan,0)/100)+"*c1";
  string t="(t+"+F(sourceTime)+")";
  string gain=Envelope(c,t,false);
  if(!original){
   if(c.attack>0)gain+="*clip(("+t+"-"+F(c.start)+")/"+F(c.attack)+",0,1)";
   if(c.release>0)gain+="*clip(("+F(c.end)+"-"+t+")/"+F(c.release)+",0,1)";
  }
  graph+=a+",volume='"+F(c.muted?0:c.opt[7]/100)+"*"+gain+"':eval=frame,apad[voice];";
  string last="[voice]";
  if(!original&&project.music!=null&&!project.quiet&&project.level>0){
   var music=project.music;
   double skip=(timelineTime+project.offset)%assets[music].duration;
   input+=" -stream_loop -1 -ss "+F(skip)+" -i "+Q(music);
   string level=F(project.level/100)+"*"+Envelope(c,t,true);
   if(project.musicFade>0)level+="*clip((t+"+F(timelineTime)+")/"+F(project.musicFade)+",0,1)*clip(("+F(project.Total()-timelineTime)+"-t)/"+F(project.musicFade)+",0,1)";
   graph+="["+next+":a:0]"+format+",volume='"+level+"':eval=frame[bed];";next++;
   if(project.duck)graph+="[voice]asplit[main][side];[bed][side]sidechaincompress=threshold=0.03:ratio=6:attack=20:release=420[soft];[main][soft]";
   else graph+="[voice][bed]";
   graph+="amix=inputs=2:duration=first:normalize=0[mixed];";last="[mixed]";
  }
  if(!original){
   foreach(var layer in VisibleLayers(project,timelineTime,timelineTime+c.end-sourceTime)){
    if(layer.gain<=0||!assets[layer.file].audio)continue;
    double skip=layer.offset+Math.Max(0,timelineTime-layer.start),delay=Math.Max(0,layer.start-timelineTime);
    input+=" -ss "+F(skip)+" -t "+F(layer.duration+layer.offset-skip)+" -i "+Q(layer.file);
    graph+="["+next+":a:0]"+format+",volume="+F(layer.gain/100)+",adelay="+(int)Math.Round(delay*1000)+":all=1[la"+next+"];"+last+"[la"+next+"]amix=inputs=2:duration=first:normalize=0[sum"+next+"];";
    last="[sum"+next+"]";next++;
   }
  }
  return graph+last+"volume="+F(project.master/100)+",alimiter=limit=0.95:level=0:latency=1[s]";
 }
 string Envelope(Clip c,string t,bool music){
  if(c.levels.Count==0)return F(Math.Pow(10,(music?c.bed:c.db)/20));
  Func<MixKey,double> value=k=>music?k.bed:k.db;
  string sum=F(value(c.levels[0]));
  for(int i=1;i<c.levels.Count;i++){
   var l=c.levels[i-1];var r=c.levels[i];double diff=value(r)-value(l);if(diff==0)continue;
   string u="clip(("+t+"-"+F(l.t)+")/"+F(r.t-l.t)+",0,1)";
   if(c.smoothAudio)u="("+u+"*"+u+"*(3-2*"+u+"))";
   sum+="+"+F(diff)+"*"+u;
  }
  return "pow(10,("+sum+")/20)";
 }
 SoundBus PrepareAudio(double t){
  Silence();string input=MediaInput(loaded,t,assets[loaded].duration-t);int next;
  string graph=srcMode?SoundGraph(p,current,ref input,out next,t,pos,true):CrossAudio(p,p.sel,Math.Max(0,t-current.start),ref input,out next);
  if(!assets[loaded].audio&&(srcMode||p.Overlap(p.sel)==0&&p.music==null&&!p.layers.Any(l=>l.gain>0))){if(!assets[loaded].still)Info("В файле нет аудиопотока");return null;}
  var b=bus=new SoundBus();b.Start(input+" -filter_complex "+Q(graph)+" -map [s] -t "+F(Math.Max(.02,(srcMode?assets[loaded].duration:current.end)-t)));
  return b;
 }
 void Silence(){
  var old=bus;bus=null;if(old!=null)old.Cancel();lastPeak=0;Meter(0);
 }
 void Meter(int value){
  lastPeak=Math.Max(lastPeak*.78,value);
  double db=20*Math.Log10(Math.Max(1,lastPeak)/32768);
  W<R>("Signal").Width=Clamp((db+60)*1.45,0,87);
  W<R>("Signal").Fill=Ink(db>-1?"#F37870":db>-8?"#F8CB62":"#62DDB8");
  Text("Level",db< -60?"−∞ dB":Math.Round(db)+" dB");
 }
 void PollSound(){
  if(bus==null)return;Meter(bus.peak);
  if(bus.error!=null){Info("Звук   •   "+bus.error);bus.error=null;}
 }
 MixKey CloseKey(){return current.levels.FirstOrDefault(q=>Math.Abs(q.t-Now())<Step*.5);}
 void Gain(MixKey value,bool insert){
  var ks=current.levels;var near=CloseKey();
  if(ks.Count==0&&!insert){current.db=value.db;current.bed=value.bed;return;}
  if(near!=null){ks.Remove(near);value.t=near.t;}
  ks.Add(value);ks.Sort((a,b)=>a.t.CompareTo(b.t));Timeline();B("MixPoint").Content="◆  Убрать";
 }
 void AddGain(){
  if(loaded==null)return;Stop();Change();var q=Levels();var hit=CloseKey();
  if(hit==null)Gain(q,true);else{current.levels.Remove(hit);if(current.levels.Count==0)Gain(q,false);}
  Timeline();UpdateFx();Header();
 }
 void MixerSetup(){
  var plot=W<Canvas>("GainPlot");plot.SizeChanged+=(s,e)=>GainPlot();plot.IsVisibleChanged+=(s,e)=>GainPlot();
  plot.MouseLeftButtonDown+=(s,e)=>{if(p.clips.Contains(current))Seek(Start(p.sel)+Clamp(e.GetPosition(plot).X/plot.ActualWidth,0,.99999)*current.Length());};
  Click("AudioTab",()=>Panel("Audio"));Click("FxTab",()=>Panel("Fx"));
  Click("MixPoint",AddGain);
  foreach(string id in new[]{"PrevGain","NextGain"})Click(id,()=>{
   int d=id=="PrevGain"?-1:1;
   var k=current.levels.Where(x=>x.t>=current.start&&x.t<current.end&&(x.t-Now())*d>Step*.5).OrderBy(x=>Math.Abs(x.t-Now())).FirstOrDefault();
   if(k!=null&&p.clips.Contains(current))Seek(Start(p.sel)+k.t-current.start);
  });
  Click("Stream",()=>{if(loaded==null)return;Stop();Change();int n=assets[loaded].tracks;
   if(n<2){Info("В этом файле "+n+" аудиопотоков");return;}
   current.stream=current.stream+1>=n?-1:current.stream+1;UpdateFx();Header();Info("Выбран аудиопоток для текущего клипа. Пробел — прослушать.");});
  refreshFx.Add(()=>{
   int n=loaded==null?0:assets[loaded].tracks;
   B("Stream").Content=n==0?"Нет аудиопотока":n==1?"Аудиодорожка 1 / 1":current.stream<0?"Все дорожки ("+n+")   ▾":"Дорожка "+(current.stream+1)+" / "+n+"   ▾";
   GainPlot();B("ColorKey").Content=ColorHit()==null?"◇   Ключ цвета":"◆   Убрать ключ цвета";B("MixPoint").Content=CloseKey()==null?"◇  Ключ":"◆  Убрать";
  });
  Switch("MuteVoice","Без A1",()=>current.muted,b=>current.muted=b);
  Switch("MuteMusic","Без A2",()=>p.quiet,b=>p.quiet=b);
  Switch("Compress","Компрессор",()=>current.compressor,b=>current.compressor=b);
  Switch("Denoise","Шумоподавление",()=>current.clean,b=>current.clean=b);
  Switch("HighPass","Срез ниже 85 Гц",()=>current.lowcut,b=>current.lowcut=b);
  Switch("Duck","Приглушать A2 от A1",()=>p.duck,b=>p.duck=b);
  Switch("Smooth","Плавные ключи",()=>current.smoothAudio,b=>current.smoothAudio=b);
  Adjust("Gains","A1, дБ",-60,18,1,()=>Levels().db,x=>{var q=Levels();q.db=x;Gain(q,false);});
  Adjust("Gains","A2, дБ",-60,18,1,()=>Levels().bed,x=>{var q=Levels();q.bed=x;Gain(q,false);});
  Adjust("Master","Мастер, %",0,160,1,()=>p.master,x=>p.master=x);
  Adjust("Channel","Панорама",-100,100,1,()=>current.pan,x=>current.pan=x);
  Adjust("Channel","Низ, дБ",-12,12,1,()=>current.bass,x=>current.bass=x);
  Adjust("Channel","Верх, дБ",-12,12,1,()=>current.treble,x=>current.treble=x);
  Adjust("Channel","Вход, с",0,5,.1,()=>current.attack,x=>current.attack=x);
  Adjust("Channel","Выход, с",0,5,.1,()=>current.release,x=>current.release=x);
  Adjust("MusicFx","Сдвиг, с",0,120,.5,()=>p.offset,x=>{p.offset=x;Timeline();});
  Adjust("MusicFx","Фейды, с",0,6,.1,()=>p.musicFade,x=>p.musicFade=x);
  Click("VoicePreset",()=>{Stop();Change();current.lowcut=current.compressor=true;current.treble=2;current.bass=-2;p.duck=true;Sync();});
  Click("SoundReset",()=>{Stop();Change();current.stream=-1;current.muted=current.clean=current.lowcut=current.compressor=false;current.db=current.bed=current.pan=current.bass=current.treble=current.attack=current.release=0;current.levels.Clear();current.opt[7]=100;p.master=100;p.level=15;p.quiet=p.duck=false;p.musicFade=p.offset=0;Sync();Timeline();});
  Switch("Vignette","Виньетка",()=>current.vignette,b=>current.vignette=b,true);
  Switch("Flip","Зеркало",()=>current.flip,b=>current.flip=b,true);
  Click("FxReset",()=>{Stop();Change();current.colors.Clear();current.sepia=current.negative=current.pixel=current.edges=current.trail=current.grain=false;current.warm=0;Timeline();current.vignette=current.flip=false;current.blur=current.sharp=current.brightness=0;current.saturation=current.contrast=100;Sync();if(loaded!=null)Decode(false);});
  Adjust("FxPanel","Яркость",-65,65,1,()=>ColorAt().b,x=>{var k=ColorAt();k.b=x;SetColor(k);});
  Adjust("FxPanel","Контраст",0,220,1,()=>ColorAt().c,x=>{var k=ColorAt();k.c=x;SetColor(k);});
  Adjust("FxPanel","Насыщен.",0,240,1,()=>ColorAt().s,x=>{var k=ColorAt();k.s=x;SetColor(k);});
  Adjust("FxPanel","Размытие",0,15,.5,()=>current.blur,x=>current.blur=x);
  Adjust("FxPanel","Резкость",0,150,1,()=>current.sharp,x=>current.sharp=x);
  Click("Mono",()=>{Stop();Change();var q=ColorAt();q.s=0;SetColor(q);UpdateFx();Header();if(loaded!=null)Decode(false);});
  Click("Punch",()=>{if(loaded==null)return;Stop();Change();if(!activeFace)current.fit=false;var q=Read(activeFace);var list=KeysOf(current,activeFace);
   double start=Now(),end=Math.Min(current.end-.001,start+.45);if(end-start<.1){Info("Оставьте минимум 0,1 с до края клипа");return;}
   list.RemoveAll(a=>a.t>=start-.0167&&a.t<=end+.0167);
   q.t=start;list.Add(q);var mid=q.Copy();mid.t=start+(end-start)*.35;mid.z=Math.Min(1200,q.z*1.35);list.Add(mid);var last=q.Copy();last.t=end;list.Add(last);
   list.Sort((a,b)=>a.t.CompareTo(b.t));Sync();Timeline();});
  Click("TestAudio",()=>{Stop();var b=bus=new SoundBus();b.play=true;b.Start("-f lavfi -i anoisesrc=color=pink:amplitude=0.07:duration=1.2");Info("Проверка выхода Windows   •   1,2 с тихого шума");});
  Click("Library",Library);Click("BrowseMusic",Library);
 }

}
