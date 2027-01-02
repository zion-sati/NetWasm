// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IExactArgumentBodyReader
{
    // The method's body as a caller that passes a new object of the exact type for the argument has it once it is inlined;
    // null for a method without one.
    CilMethodBody? Read(MethodInstanceModel method, int argument, CliTypeIdentity exactType);
}
