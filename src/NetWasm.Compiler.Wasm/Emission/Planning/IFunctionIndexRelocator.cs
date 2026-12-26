// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal interface IFunctionIndexRelocator
{
    // The target with each function at its index in the module its own functions were written into.
    InstructionModuleTarget Relocate(InstructionModuleTarget target, ImmutableDictionary<int, int> functions);
}
