// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Cli.Tests;

public sealed class EditFilePlacerTests
{
    private const string Edit = "0123456789abcdef0123456789abcdef";
    private static readonly string[] Build =
    [
        "obj/App.dll", "-out:bin/App.core.wasm", "-runtimelayout:obj/layout.json", "-interopmanifest:bin/interop.json",
        "-compilermetadata:obj/metadata.json", "-typesymbols:bin/App.wasm.type-symbols", "-methodsymbols:bin/App.wasm.method-symbols",
    ];

    [Fact]
    public void ABuildsFilesAreWhereItsOptionsSay() => Assert.Equal(
        new CompileFiles("obj/App.dll", "bin/App.core.wasm", "bin/App.core.callbacks.o")
        {
            RuntimeLayout = "obj/layout.json",
            InteropManifest = "bin/interop.json",
            CompilerMetadata = "obj/metadata.json",
            TypeSymbols = "bin/App.wasm.type-symbols",
            MethodSymbols = "bin/App.wasm.method-symbols",
        },
        Place([.. Build, "-editfolder:obj/edits"]));

    [Fact]
    public void AnEditHasAllOfThemInItsFolder() => Assert.Equal(
        new CompileFiles(In("App.dll"), In("App.core.wasm"), In("App.callbacks.o"))
        {
            RuntimeLayout = In("layout.json"),
            InteropManifest = In("interop.json"),
            CompilerMetadata = In("metadata.json"),
            TypeSymbols = In("App.wasm.type-symbols"),
            MethodSymbols = In("App.wasm.method-symbols"),
            NameDigests = In("App.core.wasm.names.json"),
            SymbolsInPlace = new("bin/App.wasm.type-symbols", "bin/App.wasm.method-symbols"),
        },
        Place([.. Build, "-callbackobject:bin/App.callbacks.o", "-editfolder:obj/edits", $"-edit:{Edit}", "-loadpatch+"]));

    [Fact]
    public void AFileThatWasNotAskedForIsNotWritten()
    {
        var files = Place("obj/App.dll", "-out:bin/App.wasm", "-editfolder:obj/edits", $"-edit:{Edit}", "-loadpatch+");

        Assert.Equal(new CompileFiles(In("App.dll"), In("App.wasm"), In("App.callbacks.o")) { NameDigests = In("App.wasm.names.json"), SymbolsInPlace = new(null, null) }, files);
    }

    [Fact]
    public void TwoFilesOfOneNameDoNotFit()
    {
        var error = Assert.Throws<CompilerException>(() =>
            Place("obj/App.dll", "-out:bin/App.wasm", "-interopmanifest:bin/app.WASM", "-editfolder:obj/edits", $"-edit:{Edit}", "-loadpatch+"));

        Assert.Contains("two files of an edit are called 'app.WASM'", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("../0123456789abcdef0123456789abc")]
    [InlineData("0123456789ABCDEF0123456789ABCDEF")]
    [InlineData("0123456789abcdef0123456789abcde")]
    [InlineData("0123456789abcdef0123456789abcdef0")]
    public void TheNameLeadsNowhereElse(string name)
    {
        var error = Assert.Throws<CompilerException>(() => Place("App.dll", "-out:app.wasm", "-editfolder:obj/edits", $"-edit:{name}", "-loadpatch+"));

        Assert.Contains("-edit must be 32 hexadecimal digits", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("-loadpatch+")]
    [InlineData("-editfolder:obj/edits")]
    public void AnEditNeedsItsFolderAndThePatch(string option)
    {
        var error = Assert.Throws<CompilerException>(() => Place("App.dll", "-out:app.wasm", $"-edit:{Edit}", option));

        Assert.Contains("-edit needs -editfolder and -loadpatch+", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("files", () => new EditFilePlacer(null!));
        Assert.Throws<ArgumentNullException>("options", () => new EditFilePlacer(new CompileFilePlacer()).Place(null!));
        Assert.Throws<ArgumentNullException>("options", () => new CompileFilePlacer().Place(null!));
    }

    private static string In(string file) => Path.Combine("obj/edits", Edit, file);

    private static CompileFiles Place(params string[] arguments) =>
        new EditFilePlacer(new CompileFilePlacer()).Place(CompileCliOptions.Parse(NwcTestArguments.Read(CompileCliOptions.Names, arguments)));
}
