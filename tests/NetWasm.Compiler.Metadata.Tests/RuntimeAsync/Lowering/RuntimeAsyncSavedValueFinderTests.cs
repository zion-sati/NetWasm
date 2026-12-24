// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncSavedValueFinderTests
{
    private readonly ByRefLikes _byRefLike = new();

    private RuntimeAsyncSavedValueFinder Finder() => new(_byRefLike, CilLivenessAnalyzerFactory.Create());

    [Fact]
    public void KeepsTheArgumentsLocalsAndAwaitValuesLiveAfterTheAwait()
    {
        CilBodyLocal[] locals = [new(Integer), new(Reference, pinned: true), new(Struct("Span")),
            new(CliTypeIdentity.ManagedByReference(Integer)), new(Integer)];
        var method = Method("Run", Task(), [Reference]);
        var body = Body((CilOperation.Call, null), (CilOperation.LoadArgument, new CilOperand.Index(0)), (CilOperation.Pop, null),
            Read(0), (CilOperation.Pop, null), Read(1), (CilOperation.Pop, null), Read(2), (CilOperation.Pop, null), Read(3),
            (CilOperation.Pop, null), (CilOperation.Return, null)) with
        {
            Locals = [CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.ValueType, CliValueKind.ManagedAddress,
                CliValueKind.I4],
            LocalSignatureTypes = [.. locals.Select(local => local.Type)],
        };
        var site = Site(1, 0) with { Temporary = new(Task()), Spills = [new(Integer)] };

        var saved = Assert.Single(Finder().Find(Lowered(method), body, locals, [site])).Saved;

        Assert.Equal(
            [
                new(Reference, 0, null),
                new(Integer, null, locals[0]),
                new(Task(), null, site.Temporary),
                new(Integer, null, site.Spills[0]),
            ],
            saved);
    }

    // A direct await reads no awaited value again, and an awaiter's result is taken by the body.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void KeepsNoAwaitedValueOfADirectOrAnAwaiterAwait(bool direct, bool awaiter)
    {
        var method = Method("Run", Task());
        var site = Site(1, 0) with { Temporary = new(Task()), IsAwaiter = awaiter, DirectCallOffset = direct ? 0 : null };

        var found = Finder().Find(Lowered(method), Body((CilOperation.Call, null), (CilOperation.Return, null)), [], [site]);

        Assert.Empty(Assert.Single(found).Saved);
    }

    // The frame keeps no copy of an instance method's this as an argument.
    [Fact]
    public void SkipsThisOfAnInstanceMethod()
    {
        var method = Method("Run", Task(), [Reference], isStatic: false);
        var site = Site(1, 0) with { Temporary = new(Task()), IsAwaiter = true };
        var body = Body((CilOperation.Call, null), (CilOperation.LoadArgument, new CilOperand.Index(0)), (CilOperation.Pop, null),
            (CilOperation.LoadArgument, new CilOperand.Index(1)), (CilOperation.Pop, null), (CilOperation.Return, null));

        var saved = Assert.Single(Finder().Find(Lowered(method), body, [], [site])).Saved;

        Assert.Equal([new(Reference, 1, null)], saved);
    }

    private static (CilOperation, CilOperand?) Read(int local) => (CilOperation.LoadLocal, new CilOperand.Index(local));

    private static RuntimeAsyncMethod Lowered(MethodInstanceModel method) => new(method, method, method, Task(),
        RuntimeAsyncAwaits.ResultShape.Task, null, method.Signature.ParameterSignatureTypes);

    private sealed class ByRefLikes : IByRefLikeChecker
    {
        public bool Check(CliTypeIdentity type) => type.Equals(Struct("Span"));
    }
}
