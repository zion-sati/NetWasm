// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.GarbageCollection.Continuations;

internal interface ICleanupRouter
{
    // Routes control from the origin offset to the target, or out of the method when there is none, through the cleanups
    // it leaves on the way: each cleanup's end gains an edge to what follows it, and where the route starts is returned
    // (the innermost cleanup, else the target, else nowhere). A fault runs only on an exceptional exit.
    HashSet<StackStorageFlowEdge> Route(ExceptionFlow flow, int origin, int? target, bool exceptionalExit);
}
