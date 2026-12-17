// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal interface IMemberExecutionDemandClassifier
{
    // The member execution a reachable method asks for, if any: its intrinsic executes a member, reads or writes a
    // field, or invokes a delegate dynamically.
    RuntimeIntrinsic? Classify(MethodInstanceModel method);
}
