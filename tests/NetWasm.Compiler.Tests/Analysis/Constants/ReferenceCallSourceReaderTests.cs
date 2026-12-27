// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

public sealed class ReferenceCallSourceReaderTests
{
    private static readonly MethodInstanceModel Caller = Method(1);
    private static readonly MethodInstanceModel Getter = Method(2, isStatic: false, isVirtual: true);
    private static readonly MethodInstanceModel One = Method(3, isStatic: false, isVirtual: true);
    private static readonly MethodInstanceModel Two = Method(4, isStatic: false, isVirtual: true);
    private static readonly ImmutableDictionary<string, DispatchCallSiteModel> NoSites = ImmutableDictionary<string, DispatchCallSiteModel>.Empty;

    // Only a call that returns a reference has a source: its callee, or its site's targets. A constrained virtual call's
    // is never known, and an unresolved call's neither.
    [Fact]
    public void ReadsTheCallsThatReturnAReference()
    {
        var factory = Method(5);
        var body = Body(Caller,
        [
            Call(factory), Pop(),
            Call(Method(6, returns: Int32)), Pop(),
            New(Owner), (CilOperation.CallVirtual, new CilOperand.MethodInstance(Getter)), Ret(),
        ]);

        var sources = new ReferenceCallSourceReader(new Calls()).Read(body, Sites(5, One));

        Assert.Equal(2, sources.Calls.Length);
        Assert.Equal(factory.CanonicalName, sources.Calls[0].Callee);
        Assert.Null(sources.Calls[0].Site);
        Assert.Null(sources.Calls[1].Callee);
        Assert.Equal(Site(Caller, 5), sources.Calls[1].Site);
        Assert.Same(One, Assert.Single(sources.Calls[1].Targets).Method);
    }

    [Fact]
    public void LeavesOutConstrainedVirtualAndUnresolvedCalls()
    {
        var unresolved = Method(7, name: "Unresolved");
        var constrained = Block(
            new(0, 1, CilOperation.Call, new CilOperand.MethodInstance(unresolved)),
            new(1, 2, CilOperation.Constrained, new CilOperand.None()),
            new(2, 3, CilOperation.CallVirtual, new CilOperand.MethodInstance(Getter)));

        Assert.Empty(new ReferenceCallSourceReader(new Calls()).Read(constrained, Sites(2, One)).Calls);
    }

    // In another program the sources are the same object while each site's targets are the same methods in order.
    [Fact]
    public void AreTheSameObjectWhileTheTargetsAreTheSame()
    {
        var body = Body(Caller, [New(Owner), (CilOperation.CallVirtual, new CilOperand.MethodInstance(Getter)), Ret()]);
        var sites = Sites(1, One, Two);
        var reader = new ReferenceCallSourceReader(new Calls());
        var sources = reader.Read(body, sites);

        Assert.Same(sources, reader.Read(body, sites, sources));
        Assert.Same(sources, reader.Read(body, Sites(1, One, Two), sources));
        Assert.NotSame(sources, reader.Read(body, Sites(1, Two, One), sources));
        Assert.Equal([One], reader.Read(body, Sites(1, One), sources).Calls[0].Targets.Select(static target => target.Method));
        var unknown = reader.Read(body, NoSites, sources);
        Assert.True(unknown.Calls[0].Targets.IsDefault);
        Assert.Same(unknown, reader.Read(body, NoSites, unknown));
        Assert.Equal(2, reader.Read(body, sites, unknown).Calls[0].Targets.Length);
        var directBody = Body(Caller, [Call(Method(5)), Ret()]);
        var direct = reader.Read(directBody, sites);
        Assert.Same(direct, reader.Read(directBody, NoSites, direct));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new ReferenceCallSourceReader(null!));
        var reader = new ReferenceCallSourceReader(new Calls());
        var body = Body(Caller, [Null(), Ret()]);
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, NoSites));
        Assert.Throws<ArgumentNullException>(() => reader.Read(body, null!));
    }

    internal static Dictionary<string, DispatchCallSiteModel> Sites(int offset, params MethodInstanceModel[] targets) =>
        new(StringComparer.Ordinal)
        {
            [Site(Caller, offset)] = new(Caller.CanonicalName, offset, Getter, [.. targets.Select(static target => new DispatchTargetModel(Owner, target))]),
        };

    private static ManagedMethodBody Block(params CilInstruction[] instructions)
    {
        var body = new CilMethodBody(Caller.Definition, 8, [], [.. instructions, new(3, 4, CilOperation.Return, new CilOperand.None())]) { MethodInstance = Caller };
        return new(Caller, new(new ControlFlowGraphBuilderFactory().Create().Build(body),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty));
    }
}
