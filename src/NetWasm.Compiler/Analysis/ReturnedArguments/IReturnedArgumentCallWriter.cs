// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

internal interface IReturnedArgumentCallWriter
{
    // The code in the call's place, and the type of the local it keeps several returned values in, if it needs one.
    (ImmutableArray<(CilOperation Operation, CilOperand Operand)> Code, CliTypeIdentity? Local) Write(CilOperation operation, ReturnedArgumentCall call, int local);
}
