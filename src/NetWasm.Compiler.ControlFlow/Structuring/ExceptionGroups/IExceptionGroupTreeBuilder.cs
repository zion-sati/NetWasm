// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// The groups by nesting.
internal interface IExceptionGroupTreeBuilder
{
    ExceptionGroupTree Build(IReadOnlyList<ExceptionGroupSource> groups);
}
