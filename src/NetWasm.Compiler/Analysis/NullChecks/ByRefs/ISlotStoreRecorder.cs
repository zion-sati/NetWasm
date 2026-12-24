// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal interface ISlotStoreRecorder
{
    // Records a store, by the block, of the value of that kind on top of the stack to the local or argument, and takes
    // the value off the stack.
    void Record((bool IsArgument, int Index) slot, CliValueKind kind, int block, ByRefBlockState state, ByRefMethodFacts facts, ByRefEvidence evidence);
}
