// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.NonNullBlocks;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.Constants.NonNullTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.Constants.NonNullBlocks;

public sealed class NonNullNeedsResolverTests
{
    private readonly NonNullNeedsResolver _needs = new();
    private static readonly MethodInstanceModel Caller = Method(1);

    private static ImmutableArray<CilInstruction> Block(CilOperation operation) =>
        [new CilInstruction(0, 1, operation, new CilOperand.None())];

    private ImmutableHashSet<string>? Resolve(CilOperation operation, MethodInstanceModel target, params MethodInstanceModel[] targets)
    {
        var sites = new Dictionary<string, DispatchCallSiteModel>
        {
            [Site(Caller, 0)] = new(Caller.CanonicalName, 0, target,
                [.. targets.Select(static method => new DispatchTargetModel(Owner, method))]),
        };
        return _needs.Resolve(Caller, Block(operation), 0, target, sites);
    }

    [Fact]
    public void ADirectCallNeedsItsCalleeOnceMadeForTheCallee()
    {
        var callee = Method(2);

        var needs = Resolve(CilOperation.Call, callee);

        Assert.Equal([callee.CanonicalName], needs!);
        Assert.Same(needs, Resolve(CilOperation.Call, callee));
        Assert.Null(Resolve(CilOperation.Call, Method(3, returns: NonNullTestSupport.Int32)));
    }

    [Fact]
    public void AVirtualCallNeedsEveryTargetOfItsSiteUpToTheLimit()
    {
        var declaration = Method(4, isStatic: false, isVirtual: true);
        var targets = Enumerable.Range(0, NonNullValueFlow.MaximumSources + 1)
            .Select(index => Method(100 + index, isStatic: false, isVirtual: true)).ToArray();

        Assert.Equal(2, Resolve(CilOperation.CallVirtual, declaration, targets[0], targets[1])!.Count);
        Assert.Null(Resolve(CilOperation.CallVirtual, declaration, targets));
        Assert.Null(Resolve(CilOperation.CallVirtual, declaration));
    }

    [Fact]
    public void AFieldNeedsItsFieldOnce()
    {
        var field = new EntityKey(Assembly, 0x04000001);

        var needs = _needs.Resolve(field);

        Assert.Equal([NonNullFlow.FieldNeed(field)], needs);
        Assert.Same(needs, _needs.Resolve(field));
    }
}
