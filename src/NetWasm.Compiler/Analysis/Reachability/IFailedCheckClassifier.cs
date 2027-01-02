// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability;

internal interface IFailedCheckClassifier
{
    // Whether a check that fails with this exception throws it. One that traps needs neither the exception nor what makes it.
    bool Throws(ManagedExceptionKind kind);
}
