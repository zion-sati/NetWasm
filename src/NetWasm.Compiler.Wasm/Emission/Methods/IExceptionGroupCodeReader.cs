// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface IExceptionGroupCodeReader
{
    // The code of an exception group, in the order to enumerate it: its protected parts, each clause's handler then
    // filter, its continuations and its continuation dispatcher.
    IReadOnlyList<ExceptionGroupWork> Read(StructuredExceptionGroup group);
}
