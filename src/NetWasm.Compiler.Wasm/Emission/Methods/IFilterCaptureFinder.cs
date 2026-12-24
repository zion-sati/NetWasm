// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface IFilterCaptureFinder
{
    // The locals and arguments a method's exception filters capture; null when the method has no filter.
    ImmutableHashSet<CapturedSlot>? Find(StructuredMethod method, MethodRootMap roots);
}
