// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A method whose code has cases for types, with the virtual method they answer, or none for a list of types. The cases that
// calls share are in a function of their own, so none of those methods is named.
internal readonly record struct TypeCase(UnitTypeCaseReason Reason, MethodInstanceModel? Declaration, MethodInstanceModel? Method)
{
    // The one enum the method has the case for (UnitTypeCaseReason.NamedEnumText).
    public EntityKey? Enum { get; init; }
}
