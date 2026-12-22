// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ConstrainedCalls;

// What a constrained call's two instructions become: whether the prefix is dropped, the call that replaces it, and the box
// the prefix becomes when the call takes its receiver boxed.
internal sealed record ConstrainedCallEdit(bool DropsPrefix, CilInstruction Call, BoxedConstrainedCall? Boxed);
