// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IConstructorCallReader
{
    // Reads a call: its arguments leave the stack and its result, if it has one, joins it. Gives its receiver (Other
    // where it has no arguments) and whether any argument may be the object.
    (ConstructorValue Receiver, bool PassesObject) Read(CilInstruction instruction, MethodInstanceModel callee, ConstructorBlockState state);
}
