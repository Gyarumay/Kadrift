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
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;

partial class Editor
{
    static void Require(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }

    static bool PreviewDialog(Window dialog,string name){
        var folder=Environment.GetEnvironmentVariable("KADRIFT_PREVIEW");
        if(string.IsNullOrEmpty(folder))return false;
        var panel=new Border{Background=dialog.Background,Width=dialog.Width,Height=dialog.Height,Resources=dialog.Resources};
        System.Windows.Documents.TextElement.SetForeground(panel,Brushes.White);
        var view=(UIElement)dialog.Content;dialog.Content=null;panel.Child=view;
        panel.Measure(new Size(dialog.Width,Math.Min(800,dialog.MaxHeight)));
        panel.Arrange(new Rect(panel.DesiredSize));panel.UpdateLayout();
        var img=new RenderTargetBitmap((int)panel.ActualWidth,(int)Math.Ceiling(panel.ActualHeight),96,96,PixelFormats.Pbgra32);
        img.Render(panel);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(img));
        using(var stream=File.Create(Path.Combine(folder,name+".png")))png.Save(stream);
        return true;
    }
    void PreviewScreens(string folder){
        p=new Project{kind=0};WorkspaceMode("Edit");Restore();
        Snapshot(Path.Combine(folder,"Start.png"),1320,800);
        foreach(string id in new[]{"StartWide","StartShorts"}){
            var art=(Canvas)((Grid)((Viewbox)((StackPanel)B(id).Content).Children[0]).Child).Children[0];
            var dv=new DrawingVisual();
            using(var dc=dv.RenderOpen())dc.DrawRectangle(new VisualBrush(art){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(64,0,512,288)},null,new Rect(0,0,1024,576));
            var image=new RenderTargetBitmap(1024,576,96,96,PixelFormats.Pbgra32);image.Render(dv);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
            var pic=new BitmapImage();
            using(var buf=new MemoryStream()){
                png.Save(buf);buf.Position=0;pic.BeginInit();pic.CacheOption=BitmapCacheOption.OnLoad;
                pic.StreamSource=buf;pic.EndInit();pic.Freeze();
            }
            var file=Path.Combine(folder,id=="StartWide"?"Закат.mp4":"Озеро.mp4");
            var wave=new byte[128*400];var rng=new Random(14);
            for(int i=0;i<wave.Length;i++)wave[i]=(byte)(128+rng.Next(-65,65)*(.6+.25*Math.Cos(i*.009)+.14*Math.Sin(i*.002)));
            assets[file]=new Asset{w=1920,h=1080,duration=128,pic=pic,audio=true,tracks=1,wave=wave};p.files.Add(file);
        }
        for(int i=0;i<4;i++){var part=Fresh(p.files[i%2]);part.start=22*i;part.end=part.start+new[]{17,22,14,20}[i];part.shortFile=i%2==0;p.clips.Add(part);}
        Restore();Select(1,0);Snapshot(Path.Combine(folder,"Editor.png"),1320,800);
        ShowCommands();Snapshot(Path.Combine(folder,"Commands.png"),1320,800);CloseCommands();
        ToggleFocusView();Snapshot(Path.Combine(folder,"Focus.png"),1320,800);ToggleFocusView();
        Snapshot(Path.Combine(folder,"Compact.png"),1030,685);
        ExportShorts();Batch();Options();
        WorkspaceMode("Motion");Snapshot(Path.Combine(folder,"Motion.png"),1480,880);
        WorkspaceMode("Color");Snapshot(Path.Combine(folder,"Color.png"),1320,800);
        WorkspaceMode("Sound");Snapshot(Path.Combine(folder,"Sound.png"),1320,800);
        PreviewDialog(new Studio(win,p.files[0]),"Studio");
        var library=new MusicPanel(this);PreviewDialog(library.window,"Music");library.window.Close();
    }
    void MotionSmoke(){
        var original=State();bool previous=UiMotion.preferred;
        var clocks=new System.Collections.Generic.List<AnimationClock>();
        Action<int> seek=ms=>{
            foreach(var clock in clocks.ToArray())clock.Controller.SeekAlignedToLastTick(TimeSpan.FromMilliseconds(ms),TimeSeekOrigin.BeginTime);
        };
        try{
            UiMotion.preferred=false;
            var surface=new Border();UiMotion.Enter(surface,20,.8,420);
            Require(!UiMotion.Enabled&&surface.Opacity==1&&surface.RenderTransform.Value.IsIdentity,"Reduced motion");
            UiMotion.Capture=clock=>{clock.Controller.Pause();clocks.Add(clock);};
            UiMotion.Enter(surface,20,.8,420,65);
            seek(35);
            Require(surface.Opacity==0&&Math.Abs(surface.RenderTransform.Value.OffsetY-20)<.001,"Staggered entry");
            seek(135);
            Require(surface.Opacity>0&&surface.Opacity<1&&surface.RenderTransform.Value.OffsetY<20,"Animated entry");
            seek(510);
            Require(surface.RenderTransform.Value.IsIdentity&&surface.Opacity==1,"No residual transform");
            Require(UiMotion.spring.Ease(.48)>1&&UiMotion.spring.Ease(.48)<1.05,"Subtle spring");
            var toggle=new CheckBox{Style=(Style)win.FindResource(typeof(CheckBox)),IsChecked=false};
            toggle.ApplyTemplate();toggle.IsChecked=true;
            toggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent,toggle));
            var knob=(FrameworkElement)toggle.Template.FindName("Tick",toggle);seek(20);
            Require(knob.RenderTransform.Value.OffsetX<0,"Toggle slides on click");
            seek(400);Require(knob.RenderTransform.Value.IsIdentity,"Toggle at rest");
            ShowCommands();seek(60);
            Require(W<Grid>("CommandLayer").Opacity>0&&W<Grid>("CommandLayer").Opacity<1,"Command overlay enters");
            CloseCommands();seek(45);
            Require(closingCommands&&!W<Grid>("CommandLayer").IsHitTestVisible,"Closing overlay releases input");
            ShowCommands();seek(450);
            Require(!closingCommands&&W<Grid>("CommandLayer").IsHitTestVisible&&W<Grid>("CommandLayer").Opacity==1,"Rapid reopen");
            CloseCommands(true);
            Require(W<Grid>("ProgramArea").ClipToBounds,"Keep animated frame inside its monitor");
            var chip=B("Shorts");chip.ApplyTemplate();UiMotion.Press(chip,true);seek(90);
            var face=(FrameworkElement)chip.Template.FindName("Press",chip);
            Require(face.RenderTransform.Value.M11<1,"Press feedback");
            UiMotion.Press(chip,false);seek(360);
            Require(face.RenderTransform.Value.IsIdentity,"Button returns to normal size");
            Require(State()==original,"Motion leaves project unchanged");
        }finally{
            UiMotion.Capture=null;UiMotion.preferred=previous;
        }
        Console.WriteLine("OK - UI spring, stagger, toggle, rapid reopen, reduced motion");
    }
    public int Smoke()
    {
        var version=typeof(Editor).Assembly.GetName().Version.ToString(3);
        Require(win.Title.Contains("Kadrift "+version), "Editor title and assembly version");
        Require(IsProject("N.KADRIFT") && IsProject("old.Framecut") && !IsProject("image.png"), "Project extension");
        Require(IsLegacy("old.framecut") && !IsLegacy("new.kadrift"), "Legacy detection");
        Require(catalog.Length == 168 && catalog.Select(t => t[2]).Distinct().Count() == catalog.Length, "Track catalog");
        var library = new MusicPanel(this);
        Require(library.window.Title.Contains("Kadrift"), "Library initialization");
        library.window.Close();
        Require(js.Deserialize<Project>("{}").kind == 0, "Previous default");
        var project = new Project {kind=1, fps=60, width=1080};
        project.clips.Add(new Clip {file="A.mp4", end=3});
        project.clips.Add(new Clip {file="B.mp4", end=2, transition="fade", seconds=.5});
        var copy = js.Deserialize<Project>(js.Serialize(project));
        Require(copy.W()==1920 && copy.H()==1080 && Math.Abs(copy.Total()-4.5)<.00001,"Project round trip");
        Require(win.FindName("StartWide")!=null && win.FindName("StartShorts")!=null && win.FindName("StartSquare")==null,"Format picker");
        Require(catalog.All(t=>t[3].Length==64), "SHA256");
        Require(FavoriteId("3c01990444594e4631f16586a3d82128a399234e")==catalog[0][3],"Old favorites");
        Require(new Project().Total()==0,"Empty timeline");
        var root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")));
        var local=Path.Combine(root.FullName,"ffmpeg.exe");
        var other=root.CreateSubdirectory("tools");
        var fallback=Path.Combine(other.FullName,"ffmpeg.exe");
        try {
            File.WriteAllText(fallback,"");
            Require(MediaTools.Resolve("ffmpeg",root.FullName,other.FullName)==fallback,"PATH fallback");
            File.WriteAllText(local,"");
            Require(MediaTools.Resolve("ffmpeg",root.FullName,other.FullName)==local,"Prefer local");
            bool missing=false;
            try { MediaTools.Resolve("ffprobe",root.FullName,null); }
            catch(FileNotFoundException e) { missing=e.Message.Contains("ffprobe.exe"); }
            Require(missing,"Missing tool diagnostic");
        } finally {
            File.Delete(local); File.Delete(fallback); other.Delete(); root.Delete();
        }
        Require(new OutputSpec().target==-1 && SecondPass("{\"input_i\":\"-21\",\"input_tp\":\"-5\",\"input_lra\":\"2\",\"input_thresh\":\"-31\",\"target_offset\":\"0\"}").Contains("measured_I=-21"),"loudnorm");
        Require(PickEncoder(0,new[]{3,4})==3&&PickEncoder(2,new[]{4})==1&&CodecArgs(4,60).Contains("32M"),"GPU fallback");
        var framed=new Clip{end=4};ApplyFrames(framed,new double[]{40,120,30,50,130,50,50});
        Require(framed.opt[0]==40&&framed.end==4&&framed.opt[7]==100&&Zones.Length==3,"Shorts");
        var detector=new PeaksDetector{threshold=-18,gap=3};
        detector.Feed(0,-5);detector.Feed(1,-30);detector.Feed(2,-8);detector.Feed(4,-9);detector.Feed(5,-30);detector.Feed(6,-6);
        Require(detector.times.SequenceEqual(new[]{0.0,6.0}),"Peak threshold and interval");
        var slow=js.Deserialize<Clip>("{\"start\":1,\"end\":3}");Require(Rate(slow)==1,"Legacy rate");Retiming(slow,.25);
        Require(slow.Length()==8&&Tempo(slow)==",atempo=0.5,atempo=0.5"&&Beat(1.43,120)==1.5,"Speed and beat");
        Require(Heavy(new Asset{w=1920,fps=FrameRate("60000/1001")})&&!Heavy(new Asset{w=1920,fps=30})&&ProxyCommand("a","b").Contains("-an"),"Proxy");
        var job=new Job{fps=30,kind=1,codec=1,target=-1};Require(ValidJob(job)&&!ValidJob(new Job{fps=40}),"Queue parameters");
        var adapted=PrepareJob(js.Serialize(new Project{kind=0,fps=60}),job);
        Require(adapted.W()==1920&&adapted.fps==30,"Export snapshot");
        var marked=new Project{offset=1.5};
        marked.clips.Add(new Clip{file="before",end=3});
        marked.clips.Add(new Clip{file="keep",start=1,end=3,transition="fade",seconds=.5,shortFile=true});
        marked.layers.Add(new Layer{file="overlay",start=2,duration=4,offset=.1});
        marked.layers.Add(new Layer{file="outside",start=6,duration=1});
        var solo=Isolate(js.Deserialize<Project>(js.Serialize(marked)),1);
        Require(solo.clips.Count==1&&solo.clips[0].shortFile&&solo.clips[0].transition==""&&solo.offset==4&&solo.Total()==2,"Shorts isolation");
        Require(solo.layers.Count==1&&solo.layers[0].start==0&&Math.Abs(solo.layers[0].offset-.6)<.001&&solo.layers[0].duration==2,"Shorts layer alignment");
        Require(!js.Deserialize<Clip>("{}").shortFile,"Old clip defaults");
        var saved=p;
        try {
            foreach(int rate in new[]{30,60}) {
                p=new Project{fps=rate};
                p.clips.Add(new Clip{file="a",start=1,end=4});
                p.clips.Add(new Clip{file="b",end=1,transition="fade",seconds=3});
                p.clips.Add(new Clip{file="c",end=2,transition="wipeleft",seconds=.2});
                double overlap=(rate==30?13.0:27.0)/rate;
                Require(Math.Abs(p.Overlap(1)-overlap)<1e-6,"Short clip overlap cap");
                Require(Math.Abs(p.AtTime(2)-(4-overlap-.2))<1e-6,"Second transition");
                Require(Math.Abs(p.Total()-(6-overlap-.2))<1e-6,"Transition duration");
                var cmd=SegmentCommand("-i \"Файл 1.mp4\"",1.25,"0.mkv");
                Require(cmd.Contains("-i \"Файл 1.mp4\" -/filter_complex filters.txt -map [v] -map [s] -t 1.25 -r "+rate+" ") &&
                        cmd.Contains("-c:v libx264") && cmd.EndsWith("-c:a pcm_s16le -ac 2 0.mkv"), "FFmpeg segment");
                var final=JoinCommand(p,"мой фильм.mp4");
                Require(final.Contains("-f concat -safe 0 -i parts.txt -map 0:a -map 0:v -c:v copy -video_track_timescale "+rate) &&
                        final.EndsWith("-c:a aac -b:a 192k -t "+F(6-overlap-.2)+" -movflags +faststart \"мой фильм.mp4\""),"FFmpeg MP4");
            }
        } finally { p=saved; }
        Console.WriteLine("OK - FFmpeg segment/concat, transitions 30/60, old favorites");
        var panel=(Grid)win.Content;
        foreach (var mode in pages) {
            WorkspaceMode(mode);
            panel.Measure(new Size(1400,850));
            panel.Arrange(new Rect(0,0,1400,850));
            panel.UpdateLayout();
        }
        Require(AEscript(Path.Combine(Path.GetTempPath(),"Kadrift.mp4")).Contains("Kadrift"), "AE bridge");
        Console.WriteLine("OK - XAML, workspaces, project formats, catalog, timeline, AE script");
        Require(B("Subtitles")!=null && B("ReplaceClip")!=null,"Visible commands");
        Require((string)B("TimelineAuto").Content=="Автонарезка" && B("TimelineAuto").Parent==B("Cut").Parent && B("TimelineAuto").ActualWidth>0,"Timeline auto button");
        saved=p;p=new Project();
        assets["A.mp4"]=new Asset{w=640,h=360,duration=10};
        assets["B.mp4"]=new Asset{w=640,h=360,duration=6};
        p.files.Add("A.mp4");Bin();
        Require(((Border)W<StackPanel>("Bin").Children[0]).ContextMenu.Items.Count==2,"Bin actions");
        p.clips.Add(new Clip{file="A.mp4",end=10});p.clips.Add(new Clip{file="A.mp4",start=1,end=4});
        p.sel=0;ApplyReplacement("A.mp4","B.mp4",false,null);
        Require(p.clips[0].end==6&&p.clips[1].file=="A.mp4"&&p.files.Count==2,"Single replacement");
        ApplyReplacement("A.mp4","B.mp4",true,null);
        Require(p.clips[1].file=="B.mp4"&&p.files.Count==1,"Project replacement");
        RemoveSpan(1);Edit("Delete");
        Require(p.clips.Count==0&&loaded==null&&source.ImageSource==null,"Clear timeline");
        p=saved;
        Console.WriteLine("OK - media commands, replacement, delete, preview");
        Require(Studio.Segments("00:00:00,000 --> 00:00:05,000\nA\n\n00:00:08,000 --> 00:00:28,000\nB",15).Count==3,"Speech cuts");
        Require(Studio.Parts(78.28,30).Count==3&&Studio.Parts(60,15).Count==4,"Auto cuts");
        Require(commands.All(entry=>B(entry.Id)!=null),"Command bindings");
        ShowCommands();
        var query=W<TextBox>("Query");var results=W<ListBox>("Matches");
        query.Text="СУБТИТРЫ";
        Require(results.Items.Count==1&&((MenuAction)((ListBoxItem)results.SelectedItem).Tag).Id=="Subtitles","Command search");
        query.Text="Ctrl+Shift+E";
        Require(results.Items.Count==(p.clips.Count>0?1:0),"Command availability");
        query.Text="нет такого инструмента";
        Require(results.SelectedIndex==-1,"No stale selection");CloseCommands();
        var cuts=new System.Collections.Generic.List<CutRow>{new CutRow(0,"Sample",0,10,true),new CutRow(1,"Sample",10,8,false)};
        var picker=new CutPicker(cuts);picker.SelectAll(true);Require(cuts.All(x=>x.Checked),"Select all cuts");
        picker.SelectAll(false);Require(cuts.All(x=>!x.Checked),"Deselect all cuts");
        var prior=p;p=new Project{kind=0};p.files.Add("A.mp4");var before=State();
        WorkspaceMode("Edit");ToggleFocusView();
        Require(focusedView&&!pool&&!inspector&&big,"Focus mode");
        ToggleFocusView();Require(!focusedView&&pool&&inspector&&!big&&before==State(),"Restore panels");
        Fold(true,false);ShowCommands();InvokeCommand(commands.Single(x=>x.Id=="FocusView"));
        Require(focusedView&&W<Grid>("CommandLayer").Visibility==Visibility.Collapsed,"Command execution");
        LeaveFocusView();Require(!pool&&inspector&&!big,"Restore custom panels");WorkspaceMode("Edit");
        p=prior;
        Console.WriteLine("OK - command search, focus mode, cut selection");
        MotionSmoke();
        var preview=Environment.GetEnvironmentVariable("KADRIFT_PREVIEW");
        if(!string.IsNullOrEmpty(preview)){PreviewScreens(preview);return 0;}
        string speech=Environment.GetEnvironmentVariable("KADRIFT_TEST_STUDIO");
        if(!string.IsNullOrEmpty(speech)){
            var studio=new Studio(null,speech);
            Require(studio.Title.Contains("Kadrift "+version),"Studio title and assembly version");
            var test=studio.VerifyMedia();
            var loop=new System.Windows.Threading.DispatcherFrame();
            test.ContinueWith(t=>win.Dispatcher.BeginInvoke(new Action(()=>loop.Continue=false)));
            System.Windows.Threading.Dispatcher.PushFrame(loop);
            test.GetAwaiter().GetResult();
            studio.Close();
        }
        string sample=Environment.GetEnvironmentVariable("KADRIFT_TEST_VIDEO");
        if(!string.IsNullOrEmpty(sample)) MediaSmoke(sample);
        return 0;
    }

    void MediaSmoke(string sample)
    {
        string folder=Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(sample)),"Kadrift-smoke-"+Guid.NewGuid().ToString("N"))).FullName;
        Console.WriteLine(folder);
        assets[sample]=Probe(sample);
        var original=assets[sample];
        var image=CutFrame(sample,1.5);
        Require(image.IsFrozen&&image.PixelWidth==160&&image.PixelHeight==90,"Shorts thumbnail from video");
        Console.WriteLine("OK - decoded thumbnail at 1.5 seconds");
        Require(original.audio&&original.duration>=3,"3s test video + sound");
        string proxy=Path.Combine(folder,"proxy.mp4");
        Run("ffmpeg",ProxyCommand(sample,proxy));
        Require(Probe(proxy).fps==30,"Proxy fps");
        Console.WriteLine("Hardware: "+string.Join(",",Detect().Result));
        p=new Project{kind=1,width=720,fps=30};p.files.Add(sample);
        var c=Fresh(sample);c.end=1;Retiming(c,.5);p.clips.Add(c);
        var other=Fresh(sample);other.start=1;other.end=2;other.transition="fade";other.seconds=.2;p.clips.Add(other);
        var hits=Scan(c,-50,1,System.Threading.CancellationToken.None,new Progress<double>());
        Console.WriteLine("Markers: "+hits.Count);
        var backup=State();
        current=p.clips[0];loaded=sample;p.sel=0;srcTime=.25;
        Impact(false);Require(current.game.Count==5,"Punch keys");
        History(true);Require(p.clips[0].game.Count==0,"Undo punch");
        srcTime=.2;Impact(true);Require(current.game.Count==11,"Shake keys");
        History(true);Require(p.clips[0].game.Count==0,"Undo shake");
        srcTime=.25;Speed(.25,false,.5);
        Require(p.clips.Count==4&&Rate(p.clips[1])==.25,"Partial slow motion");
        History(true);Require(p.clips.Count==2&&Math.Abs(p.Total()-2.8)<.001,"Undo speed");
        var oldProject=js.Deserialize<Project>("{\"clips\":[{\"file\":\"old\",\"end\":2}]}");
        Require(oldProject.bpm==0&&Rate(oldProject.clips[0])==1,"Legacy project fields");
        AnchorCuts(120);
        Require(Math.Abs(Start(1)-2)<.01,"Transition on beat");
        History(true);Require(p.bpm==0&&Math.Abs(Start(1)-1.8)<.001,"Undo BPM");
        Console.WriteLine("OK - punch, shake, speed, BPM, undo");
        p=js.Deserialize<Project>(backup);current=p.clips[0];CancelDecoder();
        string state=State();
        foreach(var job in new[]{new Job{kind=1,fps=30,codec=1,target=0},new Job{kind=0,fps=60,codec=1,target=-1}}){
            var project=PrepareJob(state,job);
            string dest=Path.Combine(folder,job.fps+".mp4");
            rendering=project;
            try{Render(project,dest,(label,v)=>{},new OutputSpec{codec=job.codec,target=job.target});}
            finally{rendering=null;}
            var output=Probe(dest);
            Require(output.audio&&output.fps==job.fps&&output.w==project.W()&&output.h==project.H()&&Math.Abs(output.duration-project.Total())<.12,"Real render");
        }
        int unavailable=Enumerable.Range(2,3).FirstOrDefault(id=>!Detect().Result.Contains(id));
        if(unavailable!=0){
            var cpu=new OutputSpec{codec=unavailable};
            Render(p,Path.Combine(folder,"fallback.mp4"),(label,v)=>{},cpu);
            Require(cpu.warning!=null,"Unavailable GPU fallback");
            Console.WriteLine("OK - fallback "+Codecs[unavailable]+" -> CPU");
        }
        foreach(int id in Detect().Result){
            var project=PrepareJob(state,new Job{kind=1,fps=60,codec=id,target=0});
            project.width=1080;
            var spec=new OutputSpec{codec=id,target=0};
            string output=Path.Combine(folder,Codecs[id]+".mp4");
            rendering=project;
            try{Render(project,output,(label,v)=>{},spec);}finally{rendering=null;}
            Require(spec.warning==null&&Probe(output).w==1920,"Hardware Full HD "+Codecs[id]);
            Console.WriteLine("OK - Full HD 60 fps "+Codecs[id]);
        }
        Require(State()==state,"Batch keeps project intact");
        var first=p.clips[0];var third=other.Clone();third.start=2;third.end=3;
        p.clips.Add(third);ToggleShort(first);ToggleShort(third);
        string shortState=State();
        var shortJob=new Job{kind=0,fps=30,codec=1,target=-1};
        for(int i=0;i<p.clips.Count;i++){
            if(!p.clips[i].shortFile)continue;
            var one=ShortProject(shortState,shortJob,i);
            string dest=ShortPath(folder,i);
            rendering=one;
            try{Render(one,dest,(label,v)=>{},new OutputSpec{codec=1});}finally{rendering=null;}
            var output=Probe(dest);
            Require(output.audio&&output.w==720&&output.h==1280&&Math.Abs(output.duration-p.clips[i].Length())<.12,"Separate vertical clip");
        }
        Require(State()==shortState&&!File.Exists(ShortPath(folder,1))&&Directory.GetFiles(folder,"Shorts-*.mp4").Length==2,"Only selected clips");
        Console.WriteLine("OK - separate Shorts #1 and #3, unmarked #2 skipped");
        Console.WriteLine("OK - media smoke");
    }
}

partial class Studio
{
    internal async System.Threading.Tasks.Task VerifyMedia()
    {
        await Transcribe();
        if(Segments(subs.Text,30).Count==0)throw new Exception("No speech");
        await Burn();
        if(!File.Exists(active)||active==input)throw new Exception("Subtitle export");
        length.Text="4";
        await MakeClips(false);
        var clips=Directory.GetFiles(folder,"Clip-*.mp4",SearchOption.AllDirectories);
        if(clips.Length!=Parts(Editor.VideoDuration(input),4).Count)throw new Exception("Clip count");
        if(clips.Length>=3){
            await MakeClips(false,true,new[]{0,2});
            var shorts=Directory.GetFiles(folder,"Shorts-*.mp4",SearchOption.AllDirectories);
            if(shorts.Length!=2||shorts.Any(f=>f.EndsWith("002.mp4")))throw new Exception("Shorts selection");
            Console.WriteLine("OK - vertical auto cuts #1 and #3");
        }
        Console.WriteLine("OK - Whisper, SRT, MP4, clips: "+clips.Length+" "+folder);
    }
}
