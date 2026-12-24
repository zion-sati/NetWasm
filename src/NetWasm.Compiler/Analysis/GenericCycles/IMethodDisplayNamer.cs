// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.GenericCycles;

internal interface IMethodDisplayNamer
{
    // The method as a user reads it, for NW1021 and the exception's message.
    string Name(MethodInstanceModel method);
}
