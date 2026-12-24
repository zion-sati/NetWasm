// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

// Finds the bodies a call may run, or null when they are not known.
internal interface IManagedCallTargetFinder
{
    IReadOnlyCollection<string>? Find(ByRefBodyRequest request, CilInstruction instruction, ManagedCall call);
}
