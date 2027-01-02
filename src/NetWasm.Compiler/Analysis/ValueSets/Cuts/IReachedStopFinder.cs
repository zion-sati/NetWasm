// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Cuts;

// A stop that replaced code and that a value of the program leads to, and the method it is in.
internal sealed record ReachedStop(MethodInstanceModel Method, CilInstruction Stop);

internal interface IReachedStopFinder
{
    // The first such stop, or null where no value leads to one.
    ReachedStop? Find(ReachableProgram program, ReachabilityRoots roots);
}
