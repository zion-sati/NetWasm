// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class DefinedTypeItemReaderTests
{
    [Fact]
    public void OnlyATypeThatIsBuiltFromNoneIsHeld()
    {
        var hasher = new ProgramItemHasher();
        var (named, number) = (CliTypeIdentity.Named(App, "", "Unit", false), CliTypeIdentity.FromStackKind(CliValueKind.I4));
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));
        analysis = analysis with
        {
            Instructions = analysis.Instructions with
            {
                ConstructedTypes = [named, number, CliTypeIdentity.SzArray(named), CliTypeIdentity.Array(named, 2), CliTypeIdentity.GenericInstantiation(named, [number]), CliTypeIdentity.UnmanagedPointer(number)],
            },
        };

        Assert.Equal([hasher.Hash(ProgramItemKinds.ConstructedTypes, named.CanonicalName), hasher.Hash(ProgramItemKinds.ConstructedTypes, number.CanonicalName)],
            new DefinedTypeItemReader(hasher).Read(analysis, EditedMethodFixtures.NoSites, Program(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("hasher", () => new DefinedTypeItemReader(null!));
        Assert.Throws<ArgumentNullException>("analysis", () => new DefinedTypeItemReader(hasher).Read(null!, EditedMethodFixtures.NoSites, Program(), EditedMethodFixtures.Metadata()));
    }
}
