// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

// AllocatingMethods are the callees that may collect and then return (ReachableProgram.ReturnsAfterCollectingMethods):
// a call to one publishes the roots its normal path reads. A call to a callee that collects only on its way to throwing
// is, like any point that may raise, a decision only where a handler here may receive what it throws.
public sealed record RootMapAnalysisRequest(
    ManagedMethodBody Method,
    IMembership<EntityKey> AllocatingMethods,
    IMembership<string> AllocatingConstructedMethods);
