// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core;

// The definition a compiler lookup of a type name means when a program or another library may declare a type of the
// same name.
public interface ITypeNamesakeResolver
{
    // The only definition of the name, or the owning assembly's among namesakes where the name allows one; null when
    // there is none. Otherwise the lookup fails (NW1004), naming the assemblies that define the name.
    TypeDefinitionModel? Resolve(ReadOnlySpan<TypeDefinitionModel> named, string owner);
}
