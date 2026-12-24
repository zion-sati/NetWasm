// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Attributes;

namespace NetWasm.Compiler.Analysis.MethodLookups;

// The instructions that answer a lookup call whose receiver is on the stack: the member's descriptor, or null for none.
internal interface ILookupAnswerWriter
{
    AttributeCilFragment Write(LookupMember? member);
}
