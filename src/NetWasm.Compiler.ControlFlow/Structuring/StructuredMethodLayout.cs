// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// A method's structured code, and its top-level protected blocks in the forms the code places them.
internal sealed record StructuredMethodLayout(
    StructuredSequenceDraft Body,
    ImmutableArray<StructuredExceptionGroupDraft> Groups);
