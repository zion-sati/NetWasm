// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Inlining.ProtectedCallees;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis.Inlining.ProtectedCallees;

public sealed class HeldValueTypeReaderTests
{
    // One body's stack is followed once, whichever of its calls asks; an instruction nothing reaches has no types.
    [Fact]
    public void ABodyIsReadOnce()
    {
        var stacks = new Stacks(new Dictionary<int, ImmutableArray<CliTypeIdentity?>> { [1] = [Point, null] });
        var reader = new HeldValueTypeReader(stacks);
        var caller = Calling();

        Assert.Equal([Point, null], reader.Read(caller, 1)!.Value);
        Assert.Null(reader.Read(caller, 0));
        Assert.Equal([(caller.Method, caller.Body)], stacks.Asked);

        reader.Read(Calling(), 1);
        Assert.Equal(2, stacks.Asked.Count);
    }

    [Fact]
    public void AStackThatCannotBeFollowedHasNoTypes()
    {
        var stacks = new Stacks(null);
        var reader = new HeldValueTypeReader(stacks);
        var caller = Calling();

        Assert.Null(reader.Read(caller, 1));
        Assert.Null(reader.Read(caller, 1));
        Assert.Single(stacks.Asked);
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, 1));
    }

    private static NetWasm.Compiler.Analysis.Inlining.InliningCaller Calling() =>
        Caller(Producers(Body([], [I(0, CilOperation.Nop), I(1, CilOperation.Return)]), [], []));

    private sealed class Stacks(IReadOnlyDictionary<int, ImmutableArray<CliTypeIdentity?>>? types) : ICilStackTypeResolver
    {
        internal List<(MethodInstanceModel, CilMethodBody)> Asked { get; } = [];

        public IReadOnlyDictionary<int, ImmutableArray<CliTypeIdentity?>>? Resolve(MethodInstanceModel method, CilMethodBody body)
        {
            Asked.Add((method, body));
            return types;
        }
    }
}
