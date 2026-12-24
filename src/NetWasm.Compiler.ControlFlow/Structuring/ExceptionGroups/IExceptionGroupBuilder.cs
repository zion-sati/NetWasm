// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// Builds a group and the groups nested in it. Heap-recursive: it yields each nested group's build as a call on the recursion
// and returns the group's draft. Its continuations may run up to the boundary, where the code after it starts.
internal interface IExceptionGroupBuilder
{
    IEnumerable<HeapCall<StructuredExceptionGroupDraft>> Build(
        ExceptionGroupInputs inputs,
        ExceptionGroupSource group,
        int continuationBoundary,
        HeapRecursion<StructuredExceptionGroupDraft> recursion);
}
