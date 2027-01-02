// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability;

internal interface IStructComparisonReacher
{
    // Adds what a call of the method runs for a receiver of the type, where the method is ValueType's own Equals or
    // GetHashCode: the methods that ask the struct's fields.
    void Reach(ReachabilitySession session, MethodInstanceModel method, CliTypeIdentity receiver);
}
