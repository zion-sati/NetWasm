// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncDispatchEmitter : IRuntimeAsyncDispatchEmitter
{
    // Null is the target of a state the dispatch cannot carry here: at a loop's head or a protected block's start the state
    // is nonzero only on the way to an await inside it. A resumed activation's state always names one of its awaits, so one
    // target needs no test: the chain ends in a branch to the target most states share, or to `next` when a state goes on
    // there (at the method's start, the first loop or protected block may begin it). Without that, the entry's last test
    // fell through to the method's start, which the call that is not a resumption also reaches, and the structurer gave the
    // two a dispatcher. The tests stay a chain of equalities on the state, which wasm-opt turns into one br_table where it
    // pays; a range test for states sharing a target would stop that. The targets are loop entries the body also reaches,
    // not regions of their own, so the structurer's switch tables would not take them either.
    public ImmutableArray<CilBodyElement> Emit(
        CilBodyLocal state, IReadOnlyList<(int State, CilBodyLabel Target)> targets, CilBodyLabel next)
    {
        // Never empty: the resume dispatch is a method's with awaits that suspend, and a loop's holds its awaits.
        var states = targets.Select(pair => (pair.Target, pair.State)).ToArray();
        var fallback = states.Any(pair => ReferenceEquals(pair.Target, next))
            ? next
            : states.GroupBy(pair => pair.Target, ReferenceEqualityComparer.Instance)
                .OrderByDescending(group => group.Count()).ThenBy(group => group.Min(pair => pair.State))
                .Select(group => (CilBodyLabel)group.Key!).First();
        return [
            .. states.Where(pair => !ReferenceEquals(pair.Target, fallback)).SelectMany(pair => new[]
            {
                Load(state),
                Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(pair.State)),
                Branch(CilOperation.BranchIfEqual, pair.Target),
            }),
            Branch(CilOperation.Branch, fallback),
        ];
    }
}
