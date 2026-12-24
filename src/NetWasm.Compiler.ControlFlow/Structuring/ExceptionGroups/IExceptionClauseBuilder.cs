// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// A group's clauses, each with the code of its handler and of its filter, if any.
internal interface IExceptionClauseBuilder
{
    ImmutableArray<StructuredExceptionClauseDraft> Build(
        ExceptionGroupInputs inputs,
        ExceptionGroupSource group,
        IReadOnlyDictionary<ExceptionGroupSource, StructuredExceptionGroupDraft> built);
}
