// Kadrift. Copyright (C) 2026 [Gyarumay]
// Свободное ПО: вы можете распространять и изменять его на
// условиях GNU GPL версии 3 или (по вашему выбору) любой более
// поздней. Программа распространяется без каких-либо гарантий.
// Подробности в файле LICENSE.

using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;

internal static class Diagnostics {
    static readonly object Gate = new object();
    internal static void Log(Exception error, [CallerMemberName] string caller = "") {
        string line = DateTime.Now.ToString("s") + " " + caller + " " + error + Environment.NewLine;
        try {
            lock (Gate) File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Kadrift.log"), line);
        } catch (Exception failure) {
            Trace.WriteLine(line + failure);
        }
    }
}
