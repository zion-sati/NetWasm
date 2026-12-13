// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace NetWasm.UpstreamTests;

/// <summary>
/// Brings dotnet/runtime's xUnit tests for a library into a NetWasm TUnit suite (see
/// <c>tests/libraries/Common/Upstream/README.md</c>):
/// <list type="bullet">
/// <item><c>sync &lt;suite&gt; &lt;runtime-checkout&gt; [--update]</c> copies the manifest's files and regenerates.</item>
/// <item><c>generate &lt;suite&gt;</c> regenerates the TUnit tests from the copied files.</item>
/// <item><c>check &lt;suite&gt;</c> fails if the generated tests are not what the copied files give.</item>
/// </list>
/// </summary>
internal static class Program
{
    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage(Justification = "The entry point only passes the console to Run, which the tests call.")]
    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    internal static int Run(string[] args, TextWriter output, TextWriter error)
    {
        try
        {
            switch (args)
            {
                case ["sync", var suite, var runtime, .. var rest] when rest is [] or ["--update"]:
                    UpstreamManifest manifest = UpstreamSync.Run(suite, runtime, updateCommit: rest is ["--update"], output);
                    Generate(suite, manifest, output);
                    return 0;
                case ["generate", var suite]:
                    Generate(suite, UpstreamManifest.Read(suite), output);
                    return 0;
                case ["check", var suite]:
                    return Check(suite, output, error);
                default:
                    error.WriteLine("usage: NetWasm.UpstreamTests sync <suite> <runtime-checkout> [--update] | generate <suite> | check <suite>");
                    return 2;
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or InvalidOperationException or UnauthorizedAccessException)
        {
            error.WriteLine(exception.Message);
            return 1;
        }
    }

    internal static SortedDictionary<string, string> Expected(string suite, UpstreamManifest manifest)
    {
        string upstream = Path.Combine(suite, UpstreamSync.UpstreamDirectory);
        var files = Directory.EnumerateFiles(upstream, "*.cs", SearchOption.AllDirectories)
            .ToDictionary(f => Path.GetRelativePath(upstream, f).Replace('\\', '/'), File.ReadAllText, StringComparer.Ordinal);
        return TUnitTestWriter.Write(files, manifest.Skips, manifest.ExpectedFailures);
    }

    private static void Generate(string suite, UpstreamManifest manifest, TextWriter output)
    {
        SortedDictionary<string, string> generated = Expected(suite, manifest);
        string directory = Path.Combine(suite, TUnitTestWriter.GeneratedDirectory);
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }

        foreach ((string relative, string text) in generated)
        {
            string path = Path.Combine(directory, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }

        output.WriteLine($"Wrote {generated.Count} generated files.");
    }

    private static int Check(string suite, TextWriter output, TextWriter error)
    {
        SortedDictionary<string, string> expected = Expected(suite, UpstreamManifest.Read(suite));
        string directory = Path.Combine(suite, TUnitTestWriter.GeneratedDirectory);
        var actual = Directory.Exists(directory)
            ? Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
                .ToDictionary(f => Path.GetRelativePath(directory, f).Replace('\\', '/'), File.ReadAllText, StringComparer.Ordinal)
            : [];
        var stale = expected.Keys.Union(actual.Keys)
            .Where(k => !expected.TryGetValue(k, out string? e) || !actual.TryGetValue(k, out string? a) || Normalize(e) != Normalize(a))
            .Order(StringComparer.Ordinal)
            .ToList();
        if (stale.Count > 0)
        {
            error.WriteLine($"Generated tests are out of date ({string.Join(", ", stale)}); run: NetWasm.UpstreamTests generate {suite}");
            return 1;
        }

        output.WriteLine($"{expected.Count} generated files are current.");
        return 0;
    }

    private static string Normalize(string text) => text.Replace("\r\n", "\n");
}
