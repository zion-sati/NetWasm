// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.GarbageCollection;

public interface IIdleTargetReader
{
    // The targets of a dispatched call that never collect, by canonical name: none where the call does not dispatch,
    // where a handler here may see what it throws, or where more of its methods may collect than are to store the
    // call's roots.
    ImmutableHashSet<string> Read(RootDecisionRequest request);
}
