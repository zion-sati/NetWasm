// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FieldAccessors;

internal interface IFieldAccessorReader
{
    // The load or store that is all the method does, of a field of its own object and of the type the method returns or
    // takes; null for any other method. It takes from the stack what the call does and leaves what the call leaves.
    CilInstruction? Read(MethodInstanceModel method, CilMethodBody body);
}
