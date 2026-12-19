// Kadrift. Copyright (C) 2026 [Gyarumay]
// Свободное ПО: вы можете распространять и изменять его на
// условиях GNU GPL версии 3 или (по вашему выбору) любой более
// поздней. Программа распространяется без каких-либо гарантий.
// Подробности в файле LICENSE.

using System;
using System.IO;

internal static class MediaTools {
    internal static string Find(string tool) {
        return Resolve(tool, AppDomain.CurrentDomain.BaseDirectory, Environment.GetEnvironmentVariable("PATH"));
    }

    internal static string Resolve(string tool, string folder, string path) {
        if (tool != "ffmpeg" && tool != "ffprobe") throw new ArgumentException("Неизвестная утилита", "tool");
        var name = tool + ".exe";
        var local = Path.Combine(folder, name);
        if (File.Exists(local)) return local;
        foreach (string entry in (path ?? "").Split(Path.PathSeparator)) {
            var dir = entry.Trim().Trim('"');
            if (dir.Length == 0) continue;
            try {
                if (!Path.IsPathRooted(dir)) continue;
                var file = Path.Combine(dir, name);
                if (File.Exists(file)) return Path.GetFullPath(file);
            } catch (ArgumentException ex) { Diagnostics.Log(ex); }
        }
        throw new FileNotFoundException("Не найден " + name + ". Поместите ffmpeg.exe и ffprobe.exe рядом с редактором или добавьте их папку в PATH.");
    }
}
