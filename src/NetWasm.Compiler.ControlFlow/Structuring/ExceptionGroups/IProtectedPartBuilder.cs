// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// The parts of a group's protected code: one range that places the nested groups itself, or the code before the first
// nested group and each nested group as a part of its own.
internal interface IProtectedPartBuilder
{
    ImmutableArray<StructuredExceptionPartDraft> Build(
        ExceptionGroupInputs inputs,
        ExceptionGroupSource group,
        IReadOnlyDictionary<ExceptionGroupSource, StructuredExceptionGroupDraft> built);
}
