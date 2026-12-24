// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission;

// The definition of a CoreLib type the emitters name (System.Object, System.Exception, System.EnumAlgorithms) among the
// program's type descriptors: the program's only type of that name, or CoreLib's when a program or library declares its
// own type of the same name.
internal interface IProgramCoreLibraryTypeFinder
{
    // The definition, or null when the program has no type of that name.
    TypeDefinitionModel? Find(string fullName);
}
