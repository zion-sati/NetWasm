// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal interface IMemberMethodSupportChecker
{
    // Methods of reference types and of value types (on a box's contents), constructors, static methods; struct values
    // travel boxed. Nullable and by-reference-like owners stay out: a nullable's box is its underlying value's box, and a
    // ref struct has no box.
    bool Check(MethodInstanceModel method);
}
