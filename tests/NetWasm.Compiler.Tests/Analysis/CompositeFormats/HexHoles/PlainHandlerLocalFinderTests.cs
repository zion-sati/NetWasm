// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats.HexHoles;

// Null is the only plain provider here, and local 5 the only local that holds plain ones.
public sealed class PlainHandlerLocalFinderTests
{
    private static readonly CliTypeIdentity Handler = HandlerCode.DefaultHandler;
    private static readonly MethodInstanceModel Append = HandlerCode.Method("AppendLiteral", Handler);

    [Fact]
    public void AHandlerBuiltWithoutAProviderAndFinishedByItsReadersIsPlain() => Assert.True(IsPlain(
        new HandlerCode().Address(0).Call(HandlerCode.Method(".ctor", Handler, parameters: [HandlerCode.Int]), pops: 1)
            .Address(0).Call(Append, pops: 1)
            .Address(0).Call(HandlerCode.Method("Create", HandlerCode.Text), pops: 1)
            .Address(0).Call(HandlerCode.Method("Append", HandlerCode.Builder), pops: 1, operation: CilOperation.CallVirtual)));

    [Fact]
    public void AHandlerAnythingElseReadsIsNot()
    {
        Assert.False(IsPlain(new HandlerCode().Address(0)));
        Assert.False(IsPlain(new HandlerCode().Address(0).Merged().Call(Append, pops: 1)));
        Assert.False(IsPlain(new HandlerCode().Address(0).Add(CilOperation.InitializeObject, pops: 1, pushes: 0)));
        Assert.False(IsPlain(new HandlerCode().Address(0).Add(CilOperation.Call, pops: 1, pushes: 0)));
        Assert.False(IsPlain(new HandlerCode().Address(0).Call(HandlerCode.Method("Read", HandlerCode.Provider), pops: 1)));
        Assert.False(IsPlain(new HandlerCode().Address(0).Call(HandlerCode.Method("Read", CliTypeIdentity.SzArray(HandlerCode.Int)), pops: 1)));
    }

    // One address that is not, or a store of the whole local, decides for all of them.
    [Fact]
    public void EveryUseOfTheLocalCounts()
    {
        Assert.False(IsPlain(new HandlerCode().Address(0).Call(Append, pops: 1).Address(0).Address(0).Call(Append, pops: 1)));
        Assert.False(IsPlain(new HandlerCode().Argument().Store(0).Address(0).Call(Append, pops: 1)));
        Assert.False(IsPlain(new HandlerCode().Address(0).Call(Append, pops: 1).Argument().Store(0)));
    }

    [Fact]
    public void AConstructorsProviderMustBePlain()
    {
        Assert.True(IsPlain(Built(code => code.Null())));
        Assert.True(IsPlain(Built(code => code.Load(5))));
        Assert.False(IsPlain(Built(code => code.Load(6))));
        Assert.False(IsPlain(Built(code => code.Load(7))));
        Assert.False(IsPlain(Built(code => code.Argument())));
        Assert.False(IsPlain(Built(code => code.Null().Merged())));
    }

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));

    // new Handler(1, provider), with the provider between the other arguments.
    private static HandlerCode Built(Func<HandlerCode, HandlerCode> provider) =>
        provider(new HandlerCode().Address(0).Argument()).Argument()
            .Call(HandlerCode.Method(".ctor", Handler, parameters: [HandlerCode.Int, HandlerCode.Provider, HandlerCode.Int]), pops: 4);

    private static bool IsPlain(HandlerCode code) => Finder().Find(code.Analyzed)[0];

    private static PlainHandlerLocalFinder Finder() => new(new OperandMethods(), new ProviderLocals(), new NullIsPlain());

    private sealed class ProviderLocals : IProviderLocalFinder
    {
        public IReadOnlyDictionary<int, bool> Find(HandlerBody body) => new Dictionary<int, bool> { [5] = true, [6] = false };
    }
}
