// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

// Fakes of the emitters the lowering's emitters call, each marking its place with one element.
internal sealed class FakeContextRestores : IRuntimeAsyncContextRestoreEmitter
{
    public List<string> Helpers { get; } = [];

    public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncLocals locals, string helper)
    {
        Helpers.Add(helper);
        return [CilBodyElements.Op(CilOperation.Nop)];
    }
}

internal sealed class FakeDispatch : IRuntimeAsyncDispatchEmitter
{
    public CilBodyLocal? State { get; private set; }

    public IReadOnlyList<(int State, CilBodyLabel Target)> Targets { get; private set; } = [];

    public CilBodyLabel? Next { get; private set; }

    public ImmutableArray<CilBodyElement> Emit(
        CilBodyLocal state, IReadOnlyList<(int State, CilBodyLabel Target)> targets, CilBodyLabel next)
    {
        (State, Targets, Next) = (state, targets, next);
        return [CilBodyElements.Op(CilOperation.Nop)];
    }
}

internal sealed class FakeAwaitedReads : IRuntimeAsyncAwaitedReadEmitter
{
    public List<string> Names { get; } = [];

    public ImmutableArray<CilBodyElement> Emit(RuntimeAsyncSite site, string name)
    {
        Names.Add(name);
        return [CilBodyElements.Op(CilOperation.Nop)];
    }
}
