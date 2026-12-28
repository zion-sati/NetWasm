// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.Artifacts;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Cli.Tests.Artifacts;

public sealed class PlacedSymbolCheckerTests : IDisposable
{
    private readonly string _path = Path.GetTempFileName();

    [Fact]
    public void AFileOfTheSameNamesIsInPlace() => Assert.True(Check(Names('a', "Run"), Names('a', "Run")));

    [Fact]
    public void AFileOfAnotherBuildIdIsNot() => Assert.False(Check(Names('b', "Run"), Names('a', "Run")));

    [Fact]
    public void AFileOfAnotherLengthIsNot() => Assert.False(Check(Names('a', "Runs"), Names('a', "Run")));

    [Fact]
    public void AFileOfTheOtherKindIsNot() => Assert.False(Check(
        new SymbolSidecarWriter().Write(SymbolSidecarKind.Method, new('a', 32), []), new SymbolSidecarWriter().Write(SymbolSidecarKind.Type, new('a', 32), [])));

    [Fact]
    public void WhatIsTooShortForNamesIsNot() => Assert.False(Check(new(SymbolSidecarKind.Type, [1, 2]), new(SymbolSidecarKind.Type, [1, 2])));

    [Fact]
    public void AFileThatIsGoneIsNot()
    {
        File.Delete(_path);

        Assert.False(new PlacedSymbolChecker().Check(_path, Names('a', "Run")));
    }

    // As a folder in its place is.
    [Fact]
    public void WhatCannotBeReadIsNot() => Assert.False(new PlacedSymbolChecker().Check(Path.GetTempPath(), Names('a', "Run")));

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>("path", () => new PlacedSymbolChecker().Check(null!, Names('a', "Run")));
        Assert.Throws<ArgumentNullException>("artifact", () => new PlacedSymbolChecker().Check(_path, null!));
    }

    public void Dispose() => File.Delete(_path);

    private static SymbolSidecarArtifact Names(char id, string name) => new SymbolSidecarWriter().Write(SymbolSidecarKind.Method, new(id, 32), [new(1, [name])]);

    private bool Check(SymbolSidecarArtifact file, SymbolSidecarArtifact names)
    {
        File.WriteAllBytes(_path, file.Bytes);
        return new PlacedSymbolChecker().Check(_path, names);
    }
}
