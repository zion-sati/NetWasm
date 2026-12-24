// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats.HexHoles;

// Null is the only plain provider here.
public sealed class ProviderLocalFinderTests
{
    [Fact]
    public void ALocalIsPlainWhenEveryValueStoredIs() => Expect(
        new HandlerCode().Null().Store(0).Null().Store(1).Argument().Store(1).Argument().Store(2).Null().Store(2).Null().Store(0),
        (0, true), (1, false), (2, false));

    [Fact]
    public void ALocalWhoseAddressIsTakenIsNot() => Expect(
        new HandlerCode().Null().Store(0).Address(0).Address(1).Null().Store(1), (0, false), (1, false));

    [Fact]
    public void AStoreOfAnUnknownValueIsNot() => Expect(
        new HandlerCode().Null().Merged().Store(0).Null().Store(1).Unreached(), (0, false), (1, false));

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));

    private static void Expect(HandlerCode code, params (int Local, bool Plain)[] expected)
    {
        var found = Finder().Find(code.Analyzed);
        Assert.Equal(expected.Length, found.Count);
        foreach (var (local, plain) in expected) Assert.Equal(plain, found[local]);
    }

    private static ProviderLocalFinder Finder() => new(new NullIsPlain());
}

internal sealed class NullIsPlain : IPlainProviderClassifier
{
    public bool IsPlain(CilInstruction provider) => provider.Operation == CilOperation.LoadNull;
}
