// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// Each nested group's parent: of the groups with a scope (its try, a filter, a handler) holding the group from its try to
// the end of its code, the one whose scope is shortest, the earlier group on a tie.
internal interface IExceptionGroupParentFinder
{
    IReadOnlyDictionary<ExceptionGroupSource, ExceptionGroupSource> Find(IReadOnlyList<ExceptionGroupSource> groups);
}
