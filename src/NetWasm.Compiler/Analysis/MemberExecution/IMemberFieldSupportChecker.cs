// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

internal interface IMemberFieldSupportChecker
{
    // A field member execution reads or writes: an instance field of a supported owner, or a static field that is no
    // literal, of a supported type.
    bool Check(FieldInstanceModel field);
}
