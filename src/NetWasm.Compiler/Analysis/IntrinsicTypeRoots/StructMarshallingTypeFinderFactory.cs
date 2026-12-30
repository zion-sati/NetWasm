// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

internal sealed class StructMarshallingTypeFinderFactory : IStructMarshallingTypeFinderFactory
{
    public IStructMarshallingTypeFinder Create(ITypeDefinitionResolver typeDefinitions) => new StructMarshallingTypeFinder(typeDefinitions);
}
