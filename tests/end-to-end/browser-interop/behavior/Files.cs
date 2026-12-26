// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

#if HOST_BEHAVIOR_SERVICES
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.JavaScript;
using System.Threading;
using System.Threading.Tasks;

public static class Files
{
    [JSExport("writeAndRead")]
    public static string WriteAndRead(int length)
    {
        var path = Path.Combine(Path.GetTempPath(), "large.bin");
        var bytes = new byte[length];
        for (var index = 0; index < bytes.Length; index++) bytes[index] = (byte)(index * 31);
        File.WriteAllBytes(path, bytes);
        using (var file = new FileStream(path, FileMode.Open, FileAccess.ReadWrite))
        {
            file.Seek(length / 2, SeekOrigin.Begin);
            file.WriteByte(1);
            bytes[length / 2] = 1;
            file.SetLength(length - 1);
        }

        var same = File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes.AsSpan(0, length - 1));
        File.Delete(path);
        return $"{same} {File.Exists(path)}";
    }

    [JSExport("directories")]
    public static string Directories()
    {
        var root = Path.Combine(Path.GetTempPath(), "work");
        Directory.CreateDirectory(Path.Combine(root, "sub"));
        File.WriteAllText(Path.Combine(root, "a.txt"), "first");
        File.AppendAllText(Path.Combine(root, "a.txt"), " second");
        File.Move(Path.Combine(root, "a.txt"), Path.Combine(root, "sub", "b.txt"));
        File.CreateSymbolicLink(Path.Combine(root, "link"), "sub/b.txt");
        var time = new DateTime(2001, 2, 3, 4, 5, 6, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(Path.Combine(root, "sub", "b.txt"), time);
        var info = new FileInfo(Path.Combine(root, "sub", "b.txt"));
        var entries = Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories)
            .Select(entry => Path.GetRelativePath(root, entry)).Order(StringComparer.Ordinal);
        var text = $"{string.Join(',', entries)} {File.ReadAllText(Path.Combine(root, "link"))} "
            + $"{info.Length} {info.LastWriteTimeUtc == time} {File.ResolveLinkTarget(Path.Combine(root, "link"), false)!.Name}";
        Directory.Delete(root, recursive: true);
        return $"{text} {Directory.Exists(root)}";
    }

    [JSExport("readText")]
    public static string ReadText(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception exception)
        {
            return exception.GetType().Name;
        }
    }

    [JSExport("appendText")]
    public static string AppendText(string path, string text)
    {
        try
        {
            File.AppendAllText(path, text);
            return "appended";
        }
        catch (Exception exception)
        {
            return exception.GetType().Name;
        }
    }

    [JSExport("copyLater")]
    public static async Task<string> CopyLater(string text)
    {
        var path = Path.GetTempFileName();
        await File.WriteAllTextAsync(path, text);
        await Task.Yield();
        var read = await File.ReadAllTextAsync(path);
        File.Delete(path);
        return read;
    }

    [JSExport("asyncFiles")]
    public static async Task<string> UseAsyncFiles(string root)
    {
        if (root.Length != 0) return await AsyncFiles.UseAsync(root);
        root = Path.Combine(Path.GetTempPath(), "async");
        Directory.CreateDirectory(root);
        try { return await AsyncFiles.UseAsync(root); }
        finally { Directory.Delete(root, recursive: true); }
    }

    [JSExport("readBytesLater")]
    public static Task<string> ReadBytesLater(string path) => AsyncFiles.ReadBytesAsync(path);

    [JSExport("cancelRead")]
    public static Task<string> CancelRead(string path) => AsyncFiles.CancelledAsync(path);

    [JSExport("cancelLines")]
    public static Task<string> CancelLines(string path) => AsyncFiles.CancelledLinesAsync(path);

    private static IAsyncEnumerable<string>? s_lines;

    // Starts to open a file whose lines are read later, or never.
    [JSExport("openLines")]
    public static void OpenLines(string path) => s_lines = File.ReadLinesAsync(path);

    // Reads them all, or stops this reading, and no other, while the file is not there.
    [JSExport("countLines")]
    public static async Task<string> CountLines(bool stop)
    {
        using var source = new CancellationTokenSource();
        var counting = CountAsync(source.Token);
        if (stop) source.Cancel();
        try { return $"{await counting} lines"; }
        catch (OperationCanceledException) { return "stopped"; }

        static async Task<int> CountAsync(CancellationToken cancellationToken)
        {
            var count = 0;
            await foreach (var line in s_lines!.WithCancellation(cancellationToken)) count++;
            return count;
        }
    }

    [JSExport("forgetLines")]
    public static void ForgetLines()
    {
        s_lines = null;
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    [JSExport("inputLine")]
    public static string InputLine()
    {
        try { return Console.ReadLine() ?? "no input"; }
        catch (PlatformNotSupportedException) { return "refused"; }
    }
}
#endif
