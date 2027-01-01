// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// The methods of a program that takes edits whose code has cases for types for one reason. The declaration is the virtual method
/// they call or load, and none for a list. A method that is no instantiation has no encoding. A function that serves every call
/// of its declaration (UnitTypeCaseReason.SharedVirtualCall) belongs to no method.
/// </summary>
internal sealed record UnitTypeCases(UnitTypeCaseReason Reason, UnitDeclaration? Declaration, ImmutableArray<UnitMethodInstance> Methods)
{
    // The one enum the code has the case for (UnitTypeCaseReason.NamedEnumText).
    public EntityKey? Enum { get; init; }
}
