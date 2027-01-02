// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal interface IPassedAddressResolver
{
    // The use as what the callee does with the address or object makes it: kept, where something may still reach the struct or
    // object by it once the callee has returned; of the whole struct, where only the callee may, and past the part it is given.
    StructFieldUse Resolve(StructFieldUse use);
}
