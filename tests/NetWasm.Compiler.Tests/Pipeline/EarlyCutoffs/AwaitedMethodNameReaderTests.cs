// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AwaitedMethodNameReaderTests
{
    private static readonly MethodInstanceModel Caller = Method(0x06000001), Awaited = Method(0x06000002), Constructed = Instantiation(0x06000003);

    [Theory]
    [InlineData("CallDirect")]
    [InlineData("TakeCallMode")]
    [InlineData("TakeVirtualCallMode")]
    public void AMethodWhoseAddressTheRuntimeComparesIsCalled(string helper)
    {
        var (awaited, constructed) = (Site(ManagedCallOperation.LoadFunction, Awaited), Site(ManagedCallOperation.LoadFunction, Constructed));

        Assert.Equal([new(Item(awaited), Awaited.Definition), new(Item(constructed), Constructed.Definition, Constructed)],
            Read(Helper(helper), awaited, constructed, Site(ManagedCallOperation.Direct, Awaited), awaited with { ConstrainedType = Awaited.DeclaringType },
                awaited with { Key = new(new(Caller.CanonicalName), 1) }));
    }

    // Code that calls what it is given needs a function in the program's table.
    [Fact]
    public void OneGivenToAnotherMethodIsNot()
    {
        Assert.Empty(Read(Helper("Suspend"), Site(ManagedCallOperation.LoadFunction, Awaited)));
        Assert.Empty(Read(Helper("CallDirect") with { DeclaringType = Caller.DeclaringType }, Site(ManagedCallOperation.LoadFunction, Awaited)));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new AwaitedMethodNameReader(new ProgramItemHasher());

        Assert.Throws<ArgumentNullException>("hasher", () => new AwaitedMethodNameReader(null!));
        Assert.Throws<ArgumentNullException>("analysis", () => reader.Read(null!, NoSites, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("sites", () => reader.Read(EditedMethodFixtures.Analysis(Caller), null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(EditedMethodFixtures.Analysis(Caller), NoSites, null!));
    }

    private static InputFingerprint Item(ManagedCallSite site) => new ProgramItemHasher().Hash(ProgramItemKinds.CallSites, ProgramItemNames.Of(site));

    private static ManagedCallSite Site(ManagedCallOperation operation, MethodInstanceModel target) =>
        new(new(new(Caller.CanonicalName), 3), operation, new(target.CanonicalName), target, null);

    private static MethodInstanceModel Helper(string name)
    {
        var method = Method(0x06000009);
        return method with
        {
            Definition = method.Definition with { Name = name },
            DeclaringType = CliTypeIdentity.Named(App, "System.Runtime.CompilerServices", "RuntimeAsync", false),
        };
    }

    // The addresses are loaded at 3, and the call comes after that.
    private static CalledMethod[] Read(MethodInstanceModel called, params ManagedCallSite[] sites)
    {
        var none = new CilOperand.None();
        var analysis = EditedMethodFixtures.Analysis(Caller, new(1, 3, CilOperation.LoadNull, none), new(3, 9, CilOperation.LoadFunction, none),
            new(9, 14, CilOperation.Call, new CilOperand.MethodInstance(called)), new(14, 15, CilOperation.Return, none));
        return [.. new AwaitedMethodNameReader(new ProgramItemHasher()).Read(
            analysis with { Instructions = analysis.Instructions with { CallSites = [.. sites] } }, NoSites, EditedMethodFixtures.Metadata())];
    }
}
