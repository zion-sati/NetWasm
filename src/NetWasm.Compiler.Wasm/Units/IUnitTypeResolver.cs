// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IUnitTypeResolver
{
    // A type by canonical name: one the arguments name, the type of a field the method names by definition, or an array
    // of one, as emission builds arrays from their element types. None for any other name.
    CliTypeIdentity? Resolve(string name, UnitQueryArguments arguments);
}
