// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal interface IStructuredExceptionReferenceFinder
{
    // The groups a group's code refers to, each with the parent it must name, in the order they are read.
    IEnumerable<StructuredExceptionReference> Find(StructuredExceptionGroup group);
}
