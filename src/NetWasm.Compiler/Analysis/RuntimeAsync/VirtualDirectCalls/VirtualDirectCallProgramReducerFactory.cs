// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;

// The reducer composed of its actors.
internal static class VirtualDirectCallProgramReducerFactory
{
    public static VirtualDirectCallProgramReducer Create(
        ITypeFinder types,
        IMethodRepository methods,
        IDelegateTypeRecognizer delegates,
        IRuntimeIntrinsicRegistry intrinsics)
    {
        var declinable = new DeclinableMethodProver(intrinsics);
        return new VirtualDirectCallProgramReducer(
            new DirectRequestPlanner(new VirtualCallTargetFinder(delegates, declinable), declinable),
            new VirtualRequestDowngrader(new AwaitHelperSiblingFinder(types, methods)),
            new DeclineCallInserter(new RuntimeAsyncMethodFinder(types, methods, RuntimeAsyncVirtualRequest.DeclineName)));
    }
}
