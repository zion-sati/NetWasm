// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IWrittenDispatchPlanner
{
    // The shared dispatch functions the methods' virtual calls need and no method of the last full compile's program did.
    ImmutableArray<SharedVirtualDispatchPlan> Plan(EditedMethods analyzed, IReadOnlySet<InputFingerprint> items, WrittenFunctions functions,
        ProgramMetadataServices metadata);
}
