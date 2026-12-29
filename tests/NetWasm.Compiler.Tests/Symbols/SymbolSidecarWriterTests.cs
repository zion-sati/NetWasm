// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Tests.Symbols;

public sealed class SymbolSidecarWriterTests
{
    private static readonly string BuildId = new('a', 32);

    [Fact]
    public void WritesTheHeaderAndTypesInIdOrderWithTheirNamesInsideTheFullName()
    {
        var artifact = new SymbolSidecarWriter().Write(SymbolSidecarKind.Type, BuildId,
        [
            new(9, ["Order", "Shop", "Shop.Order", "Shop.Order"]),
            new(3, ["Global", null, "Global", "Global"]),
        ]);

        var contents = SymbolSidecarContents.Read(artifact.Bytes);
        Assert.Equal(SymbolSidecarKind.Type, artifact.Kind);
        Assert.Equal(SymbolSidecarArtifact.TypeSymbolsMediaType, artifact.MediaType);
        Assert.Equal((SymbolSidecarWriter.Magic, SymbolSidecarWriter.TypeVersion, (ushort)1, BuildId),
            (contents.Magic, contents.Version, contents.Kind, contents.BuildId));
        Assert.Equal([3, 9], contents.Entries.Select(entry => entry.Id));
        Assert.Equal<IEnumerable<string?>>(["Global", null, "Global", "Global"], contents.Entries[0].Strings);
        Assert.Equal<IEnumerable<string?>>(["Order", "Shop", "Shop.Order", "Shop.Order"], contents.Entries[1].Strings);
        // An entry's names lie in its full name.
        Assert.Equal(SymbolSidecarWriter.HeaderSize + 2 * 36 + "GlobalShop.Order".Length * 2,
            artifact.Bytes.Length);
    }

    // A generic type's full name ends in its arguments, and an assembly's entry has a name but no full name. A text added at
    // the end counts from there, though the text has one like it across the seam ("aba" and then "bab").
    [Theory]
    [InlineData("List`1", "Some", "Some.List`1[[Some.Item, Lib]]", "Some.List<Some.Item>", 49)]
    [InlineData("App, Version=1.0.0.0", null, null, "", 20)]
    [InlineData("Some", "Some", "Some.Some", "Some.Some", 9)]
    [InlineData("a", "a", "aba", "bab", 6)]
    [InlineData("", "", "", "", 0)]
    [InlineData(null, null, null, null, 0)]
    public void AnEntrysTextEndsWithTheLastOfItsStrings(string? name, string? @namespace, string? fullName, string? displayName, int characters)
    {
        SymbolSidecarEntry entry = new(5, [name, @namespace, fullName, displayName]), next = new(6, ["Next", "After", "After.Next", "After.Next"]);

        var bytes = new SymbolSidecarWriter().Write(SymbolSidecarKind.Type, BuildId, [entry, next]).Bytes;

        Assert.Equal(SymbolSidecarWriter.HeaderSize + 2 * 36 + (characters + "After.Next".Length) * 2, bytes.Length);
        var contents = SymbolSidecarContents.Read(bytes).Entries;
        Assert.Equal<IEnumerable<string?>>(entry.Strings, contents[0].Strings);
        Assert.Equal<IEnumerable<string?>>(next.Strings, contents[1].Strings);
        var read = new TypeSymbolReader().Read(bytes);
        Assert.Equal([5, 6], read.Select(static type => type.Id));
        Assert.Equal<IEnumerable<string?>>(entry.Strings, read[0].Strings);
        Assert.Equal<IEnumerable<string?>>(next.Strings, read[1].Strings);
    }

    [Fact]
    public void MethodsThatShareATextShareItsCharacters() =>
        Assert.Equal(SymbolSidecarWriter.HeaderSize + 2 * 12 + "Same".Length * 2,
            new SymbolSidecarWriter().Write(SymbolSidecarKind.Method, BuildId, [new(1, ["Same"]), new(2, ["Same"])]).Bytes.Length);

    // The hosts' reader test (symbol-sidecar-reader.test.mjs) reads these exact bytes.
    [Fact]
    public void WritesTheGoldenTypeSidecar() =>
        Assert.Equal(
            "4E5753590200010061006100610061006100610061006100610061006100610061006100610061006100610061006100"
            + "6100610061006100610061006100610061006100610061000200000004000000"
            + "03000000000000000100000000000000FFFFFFFF00000000010000000000000001000000"
            + "060000000200000001000000000000000100000000000000030000000000000003000000470053002E004F00",
            Convert.ToHexString(new SymbolSidecarWriter().Write(SymbolSidecarKind.Type, BuildId,
                [new(3, ["G", null, "G", "G"]), new(9, ["O", "S", "S.O", "S.O"])]).Bytes));

    [Fact]
    public void WritesMethodSidecarsWithOneStringPerEntry()
    {
        var artifact = new SymbolSidecarWriter().Write(SymbolSidecarKind.Method, BuildId, [new(1, ["App.Program::Main"])]);

        Assert.Equal(SymbolSidecarArtifact.MethodSymbolsMediaType, artifact.MediaType);
        var entry = Assert.Single(SymbolSidecarContents.Read(artifact.Bytes).Entries);
        Assert.Equal((1, "App.Program::Main"), (entry.Id, entry.Strings[0]));
        Assert.Single(entry.Strings);
    }

    // The hosts' reader test (symbol-sidecar-reader.test.mjs) reads these exact bytes.
    [Fact]
    public void WritesTheGoldenMethodSidecar() =>
        Assert.Equal(
            "4E5753590100020061006100610061006100610061006100610061006100610061006100610061006100610061006100"
            + "610061006100610061006100610061006100610061006100010000000100000001000000000000000200000048006900",
            Convert.ToHexString(new SymbolSidecarWriter().Write(SymbolSidecarKind.Method, BuildId, [new(1, ["Hi"])]).Bytes));

    [Fact]
    public void TheSameEntriesInAnyOrderWriteTheSameBytes() =>
        Assert.Equal(
            new SymbolSidecarWriter().Write(SymbolSidecarKind.Method, BuildId, [new(1, ["a"]), new(2, ["b"])]).Bytes,
            new SymbolSidecarWriter().Write(SymbolSidecarKind.Method, BuildId, [new(2, ["b"]), new(1, ["a"])]).Bytes);

    [Fact]
    public void RejectsWhatTheFormatCannotHold()
    {
        var writer = new SymbolSidecarWriter();

        Assert.Throws<ArgumentNullException>(() => writer.Write(SymbolSidecarKind.Type, null!, []));
        Assert.Throws<ArgumentException>(() => writer.Write(SymbolSidecarKind.Type, BuildId, default));
        Assert.Throws<ArgumentOutOfRangeException>(() => writer.Write((SymbolSidecarKind)3, BuildId, []));
        Assert.Equal(DiagnosticCode.RuntimeContract, Assert.Throws<CompilerException>(() =>
            writer.Write(SymbolSidecarKind.Type, "short", [])).Diagnostic.Code);
        Assert.Equal(DiagnosticCode.RuntimeContract, Assert.Throws<CompilerException>(() =>
            writer.Write(SymbolSidecarKind.Method, BuildId, [new(1, ["a", "b"])])).Diagnostic.Code);
        Assert.Equal(DiagnosticCode.RuntimeContract, Assert.Throws<CompilerException>(() =>
            writer.Write(SymbolSidecarKind.Method, BuildId, [new(1, ["a"]), new(1, ["b"])])).Diagnostic.Code);
    }
}
