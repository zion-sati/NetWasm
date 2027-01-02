// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal interface IAddedDelegateFunctionEmitter
{
    /// <summary>The functions that call the delegates of types the running program had none for, with those it was built with.</summary>
    AddedDelegateCode Emit(AddedDelegates added, IEntryLookup<string, StaticInitializerGuard> guards, IFunctionIndexResolver functions);
}
