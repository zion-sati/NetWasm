// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

#if HOST_BEHAVIOR_SERVICES
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// What File's async methods do in a directory that is there and empty. It gives the same text on desktop .NET.
public static class AsyncFiles
{
    private static readonly Encoding Marked = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    public static async Task<string> UseAsync(string root)
    {
        var report = new List<string>();
        string In(string name) => Path.Combine(root, name);

        await File.WriteAllTextAsync(In("text"), "a longer text");
        await File.WriteAllTextAsync(In("text"), "caf\u00e9");
        await File.AppendAllTextAsync(In("text"), " au lait", Marked);
        report.Add($"text {await File.ReadAllTextAsync(In("text"))}");
        await File.AppendAllTextAsync(In("marked"), "new", Marked);
        report.Add($"marked {Convert.ToHexString(await File.ReadAllBytesAsync(In("marked")))}");

        await File.WriteAllLinesAsync(In("lines"), ["one", "two"]);
        await File.AppendAllLinesAsync(In("lines"), ["three"]);
        await File.AppendAllLinesAsync(In("more"), ["four"]);
        report.Add($"lines {string.Join('|', await File.ReadAllLinesAsync(In("lines")))}");
        var lines = File.ReadLinesAsync(In("lines"));
        for (var time = 0; time < 2; time++)
        {
            await foreach (var line in lines) report.Add($"line {line}");
        }

        await foreach (var line in File.ReadLinesAsync(In("more"))) report.Add($"line {line}");

        var bytes = new byte[300_000];
        for (var index = 0; index < bytes.Length; index++) bytes[index] = (byte)(index * 31);
        await File.WriteAllBytesAsync(In("bytes"), bytes);
        await File.AppendAllBytesAsync(In("bytes"), bytes);
        await File.AppendAllBytesAsync(In("few"), new byte[] { 1, 2 });
        report.Add($"bytes {(await File.ReadAllBytesAsync(In("bytes"))).AsSpan().SequenceEqual([.. bytes, .. bytes])}");
        report.Add($"few {Convert.ToHexString(await File.ReadAllBytesAsync(In("few")))}");
        await File.WriteAllBytesAsync(In("few"), Array.Empty<byte>());
        report.Add($"empty {(await File.ReadAllBytesAsync(In("few"))).Length} {(await File.ReadAllLinesAsync(In("few"))).Length}");

        foreach (var name in new[] { "missing", "nowhere/file", "text/file", "." })
        {
            report.Add($"{name}: read {await FailuresAsync(Readers(In(name)))}");
            if (name != "missing") report.Add($"{name}: write {await FailuresAsync(Writers(In(name)))}");
        }

        report.Add($"no path: {await FailuresAsync([.. Readers(""), .. Writers("")])}");
        var cancelled = new CancellationToken(canceled: true);
        report.Add($"cancelled: {await FailuresAsync([.. Readers(In("text"), cancelled), .. Writers(In("text"), cancelled)])}");
        report.Add($"after {await File.ReadAllTextAsync(In("text"))}");
        return string.Join('\n', report);
    }

    // Reads a file and tells whether a failure came from the call or from the task.
    public static async Task<string> ReadBytesAsync(string path)
    {
        Task<byte[]> reading;
        try { reading = File.ReadAllBytesAsync(path); }
        catch (Exception exception) { return $"call {exception.GetType().Name}"; }
        try { return $"{(await reading).Length} bytes"; }
        catch (Exception exception) { return $"task {exception.GetType().Name}"; }
    }

    // Reads a file, which is cancelled when the host has been asked for it.
    public static async Task<string> CancelledAsync(string path)
    {
        using var source = new CancellationTokenSource();
        var reading = File.ReadAllTextAsync(path, source.Token);
        source.Cancel();
        try { return await reading; }
        catch (OperationCanceledException exception) { return $"cancelled {exception.CancellationToken == source.Token}"; }
    }

    // Writes lines, of which the third cancels the write: what the caller sees is the cancellation.
    public static async Task<string> CancelledLinesAsync(string path)
    {
        using var source = new CancellationTokenSource();
        IEnumerable<string> Lines()
        {
            yield return "one";
            yield return "two";
            source.Cancel();
            yield return "three";
        }

        try { await File.WriteAllLinesAsync(path, Lines(), source.Token); }
        catch (OperationCanceledException) { return $"cancelled, wrote {await File.ReadAllTextAsync(path) is "one\ntwo\n"}"; }
        return "written";
    }

    private static Func<Task>[] Readers(string path, CancellationToken cancellationToken = default) =>
    [
        () => File.ReadAllTextAsync(path, cancellationToken),
        () => File.ReadAllLinesAsync(path, cancellationToken),
        () => File.ReadAllBytesAsync(path, cancellationToken),
        async () => { await foreach (var line in File.ReadLinesAsync(path, cancellationToken)) { } },
    ];

    private static Func<Task>[] Writers(string path, CancellationToken cancellationToken = default) =>
    [
        () => File.WriteAllTextAsync(path, "a", cancellationToken),
        () => File.AppendAllTextAsync(path, "a", cancellationToken),
        () => File.WriteAllBytesAsync(path, new byte[1], cancellationToken),
        () => File.AppendAllBytesAsync(path, new byte[1], cancellationToken),
        () => File.WriteAllLinesAsync(path, ["a"], cancellationToken),
        () => File.AppendAllLinesAsync(path, ["a"], cancellationToken),
    ];

    private static async Task<string> FailuresAsync(Func<Task>[] actions)
    {
        var names = new List<string>();
        foreach (var action in actions)
        {
            try
            {
                await action();
                names.Add("done");
            }
            catch (Exception exception)
            {
                names.Add(exception.GetType().Name.Replace("Exception", ""));
            }
        }

        return string.Join(' ', names.Distinct());
    }
}
#endif
