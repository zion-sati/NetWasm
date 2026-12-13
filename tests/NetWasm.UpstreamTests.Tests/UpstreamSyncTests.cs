// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Diagnostics;
using NetWasm.UpstreamTests;

namespace NetWasm.UpstreamTests.Tests;

public sealed class UpstreamSyncTests : IDisposable
{
    private const string TestFile = """
        using System.Globalization;
        using Xunit;

        namespace Lib.Tests
        {
            public class LibTests
            {
                [Fact]
                public void Turkish()
                {
                    var tr = new CultureInfo("tr-TR");
                    var de = CultureInfo.GetCultureInfo("de-DE");
                    var both = new CultureInfo("en-US", false);
                    var qualified = new System.Globalization.CultureInfo("fr-FR");
                    var qualifiedGet = System.Globalization.CultureInfo.GetCultureInfo("ja-JP");
                    var helper = Method.CreateDelegate<Func<int>>();
                }
            }
        }
        """;

    private readonly string _root = Directory.CreateTempSubdirectory("upstream-tests-").FullName;
    private readonly string _runtime;
    private readonly string _suite;
    private readonly string _commit;

    public UpstreamSyncTests()
    {
        _runtime = Path.Combine(_root, "runtime");
        _suite = Path.Combine(_root, "suite");
        Directory.CreateDirectory(Path.Combine(_runtime, "src/libraries/Lib/tests"));
        Directory.CreateDirectory(Path.Combine(_runtime, "src/libraries/Common/tests"));
        Directory.CreateDirectory(_suite);
        File.WriteAllText(Path.Combine(_runtime, "src/libraries/Lib/tests/LibTests.cs"), TestFile);
        File.WriteAllText(Path.Combine(_runtime, "src/libraries/Common/tests/Helper.cs"), "namespace System { public static class Helper { } }\n");
        Git("init", "-q");
        Git("add", ".");
        Git("-c", "user.name=t", "-c", "user.email=t@example.test", "commit", "-q", "-m", "c");
        _commit = Git("rev-parse", "HEAD");
    }

    public void Dispose()
    {
        foreach (string file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void RewritesNamedCulturesAndLeavesTheRest()
    {
        string text = UpstreamSync.RewriteNamedCultures(TestFile);
        Assert.Contains("var tr = UpstreamCulture.Get(\"tr-TR\");", text);
        Assert.Contains("var de = UpstreamCulture.Get(\"de-DE\");", text);
        Assert.Contains("var both = new CultureInfo(\"en-US\", false);", text);
        Assert.Contains("var qualified = UpstreamCulture.Get(\"fr-FR\");", text);
        Assert.Contains("var qualifiedGet = UpstreamCulture.Get(\"ja-JP\");", text);
        Assert.Equal("class C { }", UpstreamSync.RewriteNamedCultures("class C { }"));
    }

    [Fact]
    public void SyncCopiesRewritesReplacesAndGenerates()
    {
        WriteManifest(_commit, Replacement("Method.CreateDelegate<Func<int>>()"));
        File.WriteAllText(Path.Combine(_suite, "stale.txt"), "kept");
        Directory.CreateDirectory(Path.Combine(_suite, "upstream"));
        File.WriteAllText(Path.Combine(_suite, "upstream", "Removed.cs"), "class Removed { }");

        var output = new StringWriter();
        Assert.Equal(0, Program.Run(["sync", _suite, _runtime], output, TextWriter.Null));

        string copied = File.ReadAllText(Path.Combine(_suite, "upstream", "LibTests.cs"));
        Assert.Contains("UpstreamCulture.Get(\"tr-TR\")", copied);
        Assert.Contains("(Func<int>)Method.CreateDelegate(typeof(Func<int>))", copied);
        Assert.True(File.Exists(Path.Combine(_suite, "upstream", "Common", "Helper.cs")));
        Assert.False(File.Exists(Path.Combine(_suite, "upstream", "Removed.cs")));
        Assert.True(File.Exists(Path.Combine(_suite, "stale.txt")));
        Assert.True(File.Exists(Path.Combine(_suite, "generated", "LibTests.g.cs")));
        Assert.Contains("Copied 2 files", output.ToString());
        Assert.Contains("Wrote 1 generated files.", output.ToString());

        Assert.Equal(0, Program.Run(["check", _suite], TextWriter.Null, TextWriter.Null));

        File.AppendAllText(Path.Combine(_suite, "generated", "LibTests.g.cs"), "// edited\n");
        var error = new StringWriter();
        Assert.Equal(1, Program.Run(["check", _suite], TextWriter.Null, error));
        Assert.Contains("LibTests.g.cs", error.ToString());

        Assert.Equal(0, Program.Run(["generate", _suite], TextWriter.Null, TextWriter.Null));
        Assert.Equal(0, Program.Run(["check", _suite], TextWriter.Null, TextWriter.Null));

        Directory.Delete(Path.Combine(_suite, "generated"), recursive: true);
        Assert.Equal(1, Program.Run(["check", _suite], TextWriter.Null, TextWriter.Null));
    }

    [Fact]
    public void SyncRefusesAnotherCommitUnlessUpdating()
    {
        WriteManifest("0000000000000000000000000000000000000000");
        var error = new StringWriter();
        Assert.Equal(1, Program.Run(["sync", _suite, _runtime], TextWriter.Null, error));
        Assert.Contains("--update", error.ToString());

        var output = new StringWriter();
        Assert.Equal(0, Program.Run(["sync", _suite, _runtime, "--update"], output, TextWriter.Null));
        Assert.Contains($"Moving from 0000000000000000000000000000000000000000 to {_commit}.", output.ToString());
        Assert.Equal(_commit, UpstreamManifest.Read(_suite).Commit);
        Assert.EndsWith("}\n", File.ReadAllText(Path.Combine(_suite, UpstreamManifest.FileName)));
    }

    [Theory]
    [InlineData("not in the file")]
    [InlineData("var ")]
    public void ReplacementsMustMatchOnce(string old)
    {
        WriteManifest(_commit, Replacement(old));
        var error = new StringWriter();
        Assert.Equal(1, Program.Run(["sync", _suite, _runtime], TextWriter.Null, error));
        Assert.Contains("exactly once", error.ToString());
    }

    [Fact]
    public void ReportsMissingFilesReplacementsAndCheckouts()
    {
        WriteManifest(_commit, """{ "file": "Other.cs", "old": "a", "new": "b", "reason": "r" }""");
        var error = new StringWriter();
        Assert.Equal(1, Program.Run(["sync", _suite, _runtime], TextWriter.Null, error));
        Assert.Contains("Other.cs", error.ToString());

        WriteManifest(_commit, extraFile: "Missing.cs");
        error = new StringWriter();
        Assert.Equal(1, Program.Run(["sync", _suite, _runtime], TextWriter.Null, error));
        Assert.Contains("Missing.cs", error.ToString());

        error = new StringWriter();
        Assert.Equal(1, Program.Run(["sync", _suite, _suite], TextWriter.Null, error));
        Assert.Contains("not a git checkout", error.ToString());

        File.WriteAllText(Path.Combine(_suite, UpstreamManifest.FileName), """{ "repository": "r", "commit": "", "sources": [] }""");
        error = new StringWriter();
        Assert.Equal(1, Program.Run(["generate", _suite], TextWriter.Null, error));
        Assert.Contains("needs a commit", error.ToString());
    }

    [Theory]
    [InlineData("src/libraries/Lib/tests", "", "../../../Escape.cs")]
    [InlineData("src/libraries/Lib/tests", "", "nested/../../Escape.cs")]
    [InlineData("src/libraries/Lib/tests", "", "")]
    [InlineData("src/libraries/Lib/tests", "/abs", "LibTests.cs")]
    [InlineData("src/libraries/Lib/tests", "C:/elsewhere", "LibTests.cs")]
    [InlineData("src/libraries/Lib/tests", "..\\outside", "LibTests.cs")]
    [InlineData("../outside", "", "LibTests.cs")]
    public void ManifestPathsMustStayInsideTheirDirectories(string from, string to, string file)
    {
        File.WriteAllText(Path.Combine(_suite, UpstreamManifest.FileName), $$"""
            {
              "repository": "r",
              "commit": "{{_commit}}",
              "sources": [{ "from": "{{from.Replace("\\", "\\\\")}}", "to": "{{to.Replace("\\", "\\\\")}}", "files": ["{{file}}"] }]
            }
            """);
        var error = new StringWriter();
        Assert.Equal(1, Program.Run(["sync", _suite, _runtime], TextWriter.Null, error));
        Assert.Contains("must be a relative path that stays inside its directory", error.ToString());
        Assert.False(File.Exists(Path.Combine(_root, "Escape.cs")));
    }

    [Fact]
    public void SourceFromTheCheckoutRootChecksTheWholeCheckout()
    {
        File.WriteAllText(Path.Combine(_suite, UpstreamManifest.FileName), $$"""
            {
              "repository": "r",
              "commit": "{{_commit}}",
              "sources": [{ "from": "", "to": "", "files": ["src/libraries/Common/tests/Helper.cs"] }]
            }
            """);
        Assert.Equal(0, Program.Run(["sync", _suite, _runtime], TextWriter.Null, TextWriter.Null));
        Assert.True(File.Exists(Path.Combine(_suite, "upstream", "src", "libraries", "Common", "tests", "Helper.cs")));

        File.WriteAllText(Path.Combine(_runtime, "untracked.txt"), "x");
        var error = new StringWriter();
        Assert.Equal(1, Program.Run(["sync", _suite, _runtime], TextWriter.Null, error));
        Assert.Contains("untracked.txt", error.ToString());
    }

    [Fact]
    public void SyncRefusesLocalChangesInTheSources()
    {
        WriteManifest(_commit);
        File.AppendAllText(Path.Combine(_runtime, "src/libraries/Lib/tests/LibTests.cs"), "// local edit\n");
        var error = new StringWriter();
        Assert.Equal(1, Program.Run(["sync", _suite, _runtime], TextWriter.Null, error));
        Assert.Contains("local changes", error.ToString());
        Assert.Contains("LibTests.cs", error.ToString());
    }

    [Fact]
    public void FailedSyncKeepsThePreviousCopy()
    {
        WriteManifest(_commit, extraFile: "Missing.cs");
        Directory.CreateDirectory(Path.Combine(_suite, "upstream"));
        File.WriteAllText(Path.Combine(_suite, "upstream", "Kept.cs"), "class Kept { }");
        Assert.Equal(1, Program.Run(["sync", _suite, _runtime], TextWriter.Null, TextWriter.Null));
        Assert.True(File.Exists(Path.Combine(_suite, "upstream", "Kept.cs")));
    }

    [Theory]
    [InlineData]
    [InlineData("generate")]
    [InlineData("sync", "a", "b", "--force")]
    public void PrintsUsageForUnknownCommands(params string[] args)
    {
        var error = new StringWriter();
        Assert.Equal(2, Program.Run(args, TextWriter.Null, error));
        Assert.StartsWith("usage:", error.ToString());
    }

    [Fact]
    public void ManifestWithoutReplacementsOrSkipsReadsAsEmpty()
    {
        File.WriteAllText(Path.Combine(_suite, UpstreamManifest.FileName), """{ "repository": "r", "commit": "c", "sources": [] }""");
        UpstreamManifest manifest = UpstreamManifest.Read(_suite);
        Assert.Empty(manifest.Replacements);
        Assert.Empty(manifest.Skips);
    }

    private static string Replacement(string old) =>
        $$"""{ "file": "LibTests.cs", "old": "{{old}}", "new": "(Func<int>)Method.CreateDelegate(typeof(Func<int>))", "reason": "no generic overload" }""";

    private void WriteManifest(string commit, string? replacement = null, string? extraFile = null)
    {
        string files = extraFile is null ? "\"LibTests.cs\"" : $"\"LibTests.cs\", \"{extraFile}\"";
        File.WriteAllText(Path.Combine(_suite, UpstreamManifest.FileName), $$"""
            {
              "repository": "https://github.com/dotnet/runtime",
              "commit": "{{commit}}",
              "sources": [
                { "from": "src/libraries/Lib/tests", "to": "", "files": [{{files}}] },
                { "from": "src/libraries/Common/tests", "to": "Common/", "files": ["Helper.cs"] }
              ],
              "replacements": [{{replacement}}],
              "skips": []
            }
            """);
    }

    private string Git(params string[] args)
    {
        var start = new ProcessStartInfo("git") { RedirectStandardOutput = true, WorkingDirectory = _runtime };
        foreach (string arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        using Process git = Process.Start(start)!;
        string output = git.StandardOutput.ReadToEnd().Trim();
        git.WaitForExit();
        Assert.Equal(0, git.ExitCode);
        return output;
    }
}
