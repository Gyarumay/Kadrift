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

partial class Editor
{
    static void Require(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }

    public int Smoke()
    {
        Require(win.Title.Contains("Kadrift"), "Application title");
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
        string speech=Environment.GetEnvironmentVariable("KADRIFT_TEST_STUDIO");
        if(!string.IsNullOrEmpty(speech)){
            var studio=new Studio(null,speech);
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
        Console.WriteLine("OK - Whisper, SRT, MP4, clips: "+clips.Length+" "+folder);
    }
}
