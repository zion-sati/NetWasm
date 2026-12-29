// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Tasks.Artifacts;
using NetWasm.FastEdits.Checks;
using NetWasm.FastEdits.Edits;
using NetWasm.FastEdits.Files;

namespace NetWasm.FastEdits.Tests.Checks;

public sealed class LoadedCodeCheckerTests : ILoadedCodeReader, IFileStateReader
{
    private static readonly FileState Noted = new(1, new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc));
    private static readonly LoadedCode Nothing = new([], [], []);

    private readonly Dictionary<string, FileState> _files = [];
    private LoadedCode _loaded = Nothing;

    LoadedCode ILoadedCodeReader.Read() => _loaded;

    FileState? IFileStateReader.Read(string path) => _files.TryGetValue(path, out var state) ? state : null;

    private LoadedCodeChecker Checker(LoadedCode? before = null) => new(this, this, new ArtifactPathResolver(), before ?? Nothing, "/dotnet", "/program/", ["/usr"]);

    private static SessionState State(params string[] inputs) => new(null!, inputs.ToImmutableDictionary(static path => path, static _ => Noted), null!, null!, null, null!, null!);

    private static string? Refused(LoadedCodeChecker checker, params string[] inputs) =>
        (Record.Exception(() => checker.Check(State(inputs), TestContext.Current.CancellationToken)) is { } failure ? Assert.IsType<NoFastEditsException>(failure) : null)?.Message;

    [Theory]
    [InlineData("/noted/generator.dll", true)]
    [InlineData("/dotnet/shared/Microsoft.NETCore.App/11.0.1/System.Runtime.dll", true)]
    [InlineData("/program/NetWasm.FastEdits.dll", true)]
    [InlineData("/program2/other.dll", false)]
    [InlineData("/dotnet/shared2/other.dll", false)]
    [InlineData("/dotnet/sdk/11.0.101/other.dll", false)]
    [InlineData("/usr/lib/other.dll", false)]
    [InlineData("/noted/other.dll", false)]
    public void AnAssemblyIsNotedOrOfThisProcess(string file, bool isKnown)
    {
        _loaded = Nothing with { Assemblies = [file] };

        Assert.Equal(isKnown ? null : $"A generator, an analyzer or a build task loads {file}, which the build does not name.", Refused(Checker(), "/noted/generator.dll"));
    }

    [Theory]
    [InlineData("/noted/native.so", true)]
    [InlineData("/dotnet/dotnet", true)]
    [InlineData("/dotnet/host/fxr/11.0.1/libhostfxr.so", true)]
    [InlineData("/dotnet/shared/Microsoft.NETCore.App/11.0.1/libcoreclr.so", true)]
    [InlineData("/program/native.so", true)]
    [InlineData("/usr/lib/libssl.so.3", true)]
    [InlineData("/dotnet/sdk/11.0.101/other.so", false)]
    [InlineData("/noted/other.so", false)]
    public void ANativeLibraryMayAlsoBeOfTheSystem(string file, bool isKnown)
    {
        _loaded = Nothing with { Modules = [file] };

        Assert.Equal(isKnown, Refused(Checker(), "/noted/native.so") is null);
    }

    // The system tells the file behind a link.
    [Theory]
    [InlineData("/real/native.so", 0, true)]
    [InlineData("/real/native.so", 1, false)]
    [InlineData("/real/other.so", 0, false)]
    public void ANativeLibraryCanBeNotedAsALink(string file, int later, bool isKnown)
    {
        _loaded = Nothing with { Modules = [file] };
        _files[file] = Noted with { Written = Noted.Written.AddTicks(later) };

        Assert.Equal(isKnown, Refused(Checker(), "/link/native.so") is null);
    }

    // .NET and this program can be reached through a link, of which the system knows nothing. A Mac's temporary folder is behind one too.
    [Theory]
    [InlineData("dotnet", "net/shared/runtime/native.so", true)]
    [InlineData("dotnet", "net/host/native.so", true)]
    [InlineData("dotnet", "net/native.so", true)]
    [InlineData("dotnet", "net/sdk/native.so", false)]
    [InlineData("dotnet", "package/native.so", true)]
    [InlineData("dotnet/shared", "elsewhere/runtime/native.so", true)]
    [InlineData("dotnet/shared", "net/native.so", false)]
    public void OwnCodeMayBeBehindALink(string link, string file, bool isKnown)
    {
        using var folder = new TestFolder();
        string At(string path) => Path.Combine(folder.Root, path);
        foreach (var path in new[] { "net/shared/runtime", "net/host", "net/sdk", "package", "elsewhere/runtime" }) Directory.CreateDirectory(At(path));
        if (link == "dotnet") Directory.CreateSymbolicLink(At("dotnet"), At("net"));
        else
        {
            Directory.CreateDirectory(At("dotnet"));
            Directory.CreateSymbolicLink(At(link), At("elsewhere"));
        }
        Directory.CreateSymbolicLink(At("program"), At("package"));
        File.WriteAllText(At(file), "");
        var checker = new LoadedCodeChecker(this, this, new ArtifactPathResolver(), Nothing, At("dotnet"), At("program"), []);

        _loaded = Nothing with { Modules = [At(file)] };
        Assert.Equal(isKnown, Refused(checker) is null);
        _loaded = Nothing with { Assemblies = [At(file)] };
        Assert.Equal(isKnown && file != "net/native.so", Refused(checker) is null);
    }

    [Fact]
    public void AnAssemblyWithoutAFileIsRefused()
    {
        _loaded = Nothing with { Unknown = ["Other, Version=1.0.0.0"] };

        Assert.Contains("Other, Version=1.0.0.0 without a file", Refused(Checker()), StringComparison.Ordinal);
    }

    [Fact]
    public void WhatWasThereBeforeIsNotOfTheProject()
    {
        _loaded = new(["/a.dll"], ["b"], ["/c.so"]);

        Assert.Null(Refused(Checker(_loaded)));
        Assert.Contains("/a.dll", Refused(Checker(_loaded with { Assemblies = [] })), StringComparison.Ordinal);
        Assert.Contains("b without", Refused(Checker(_loaded with { Unknown = [] })), StringComparison.Ordinal);
        Assert.Contains("/c.so", Refused(Checker(_loaded with { Modules = [] })), StringComparison.Ordinal);
    }

    [Fact]
    public void NeedsAState() => Assert.Throws<ArgumentNullException>("state", () => Checker().Check(null!, TestContext.Current.CancellationToken));

    [Fact]
    public void NeedsWhatWasThereBefore() => Assert.Throws<ArgumentNullException>("before", () => new LoadedCodeChecker(this, this, new ArtifactPathResolver(), null!, "", "", []));
}
