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
        return 0;
    }
}
