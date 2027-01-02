// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

internal interface IRepeatedCodeReader
{
    // A method's repeated code, each before what it encloses.
    IReadOnlyList<RepeatedCode> Read(StructuredMethod method);
}
