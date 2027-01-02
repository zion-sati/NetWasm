// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

/// <summary>Creates the finder of the types that Marshal's structure members may be passed, for the types of one compile.</summary>
internal interface IStructMarshallingTypeFinderFactory
{
    IStructMarshallingTypeFinder Create(ITypeDefinitionResolver typeDefinitions);
}
