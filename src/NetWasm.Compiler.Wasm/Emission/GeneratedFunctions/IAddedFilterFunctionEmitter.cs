// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal interface IAddedFilterFunctionEmitter
{
    /// <summary>The functions of the added filters. Bodies are those of the edit's methods, each with the frame that its filters read.</summary>
    AddedFilterCode Emit(AddedFilters added, IReadOnlyCollection<ManagedBodyEmission> bodies, InstructionModuleTarget target, IFunctionIndexResolver functions);
}
