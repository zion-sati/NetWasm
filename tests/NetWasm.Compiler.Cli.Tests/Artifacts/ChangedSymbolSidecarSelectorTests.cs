// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.Artifacts;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Cli.Tests.Artifacts;

public sealed class ChangedSymbolSidecarSelectorTests
{
    private readonly PlacedFiles _placed = new("bin/types", "bin/methods");

    [Fact]
    public void NamesThatAreInPlaceAndStayTheSameAreLeftOut() => Assert.Equal(new(null, null), Select(types: true, methods: true));

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void ChangedNamesAreWritten(bool types, bool methods)
    {
        var selected = Select(types, methods);

        Assert.Equal(types ? null : "edit/types", selected.Type?.Path);
        Assert.Equal(methods ? null : "edit/methods", selected.Method?.Path);
    }

    // A build that failed can have left those of another compile, or none.
    [Fact]
    public void NamesThatAreNotInPlaceAreWritten()
    {
        _placed.Paths.Remove("bin/methods");

        Assert.Equal(new(null, "edit/methods"), Paths(Select(types: true, methods: true)));
    }

    [Fact]
    public void NamesWithoutAPlaceAreWritten() =>
        Assert.Equal(new("edit/types", "edit/methods"), Paths(Select(types: true, methods: true, new(null, null))));

    [Fact]
    public void ABuildWritesAllOfThem()
    {
        var request = Request(types: true, methods: true) with { SymbolsInPlace = null };

        Assert.Equal(new("edit/types", "edit/methods"), Paths(Selector().Select(request)));
    }

    [Fact]
    public void NamesThatNobodyAskedForStayOut()
    {
        var request = Request(types: false, methods: false) with { TypeSymbolsPath = null, MethodSymbolsPath = null };

        Assert.Equal(new(null, null), Selector().Select(request));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>("sidecars", () => new ChangedSymbolSidecarSelector(null!, _placed));
        Assert.Throws<ArgumentNullException>("placed", () => new ChangedSymbolSidecarSelector(new CompilerSymbolSidecarSelector(), null!));
        Assert.Throws<ArgumentNullException>("request", () => Selector().Select(null!));
    }

    private static (string? Type, string? Method) Paths(CompilerSymbolSidecars selected) => (selected.Type?.Path, selected.Method?.Path);

    private static CompilerArtifactWriteRequest Request(bool types, bool methods) => new(
        CliTestData.Compilation(methodSymbols: new(SymbolSidecarKind.Method, [4]) { IsUnchanged = methods }) with
        {
            TypeSymbols = new(SymbolSidecarKind.Type, [1, 2, 3]) { IsUnchanged = types },
        }, "edit/app.wasm", "edit/app.callbacks.o")
    {
        TypeSymbolsPath = "edit/types",
        MethodSymbolsPath = "edit/methods",
        SymbolsInPlace = new("bin/types", "bin/methods"),
    };

    private CompilerSymbolSidecars Select(bool types, bool methods, SymbolFilesInPlace? last = null) =>
        Selector().Select(last is null ? Request(types, methods) : Request(types, methods) with { SymbolsInPlace = last });

    private ChangedSymbolSidecarSelector Selector() => new(new CompilerSymbolSidecarSelector(), _placed);

    private sealed class PlacedFiles(params string[] paths) : IPlacedSymbolChecker
    {
        public HashSet<string> Paths { get; } = [.. paths];

        public bool Check(string path, SymbolSidecarArtifact artifact) => Paths.Contains(path);
    }
}
