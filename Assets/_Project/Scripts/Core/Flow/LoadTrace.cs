using System;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;

namespace TheWayBack.Core.Flow
{
    /// <summary>
    /// Crash breadcrumbs for scene loads. Every step is appended to a text file and flushed to disk straight away,
    /// so after a native crash (the whole Unity editor dying) the last line shows how far loading got.
    /// File: <c>LoadTrace.log</c> in <see cref="Application.persistentDataPath"/> (also echoed to the Console).
    /// </summary>
    public static class LoadTrace
    {
        private static string _path;

        /// <summary>Full path of the trace file.</summary>
        public static string Path => _path ??= System.IO.Path.Combine(Application.persistentDataPath, "LoadTrace.log");

        /// <summary>Appends one line with time and memory figures, and flushes it to disk.</summary>
        public static void Step(string message)
        {
            string line = $"{DateTime.Now:HH:mm:ss.fff} f{Time.frameCount} " +
                          $"mono={Profiler.GetMonoUsedSizeLong() / 1048576}MB total={Profiler.GetTotalAllocatedMemoryLong() / 1048576}MB " +
                          $"reserved={Profiler.GetTotalReservedMemoryLong() / 1048576}MB gfx={Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576}MB | {message}";
            Debug.Log("[LoadTrace] " + message);
            try
            {
                using (var stream = new FileStream(Path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                using (var writer = new StreamWriter(stream))
                {
                    writer.WriteLine(line);
                    writer.Flush();
                    stream.Flush(true);
                }
            }
            catch (Exception) { /* tracing must never break loading */ }
        }

        /// <summary>Writes a header with machine details; call once per load.</summary>
        public static void Begin(string sceneName)
        {
            Step($"==== load '{sceneName}' | RAM {SystemInfo.systemMemorySize}MB, VRAM {SystemInfo.graphicsMemorySize}MB, GPU {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}) ====");
        }
    }
}
