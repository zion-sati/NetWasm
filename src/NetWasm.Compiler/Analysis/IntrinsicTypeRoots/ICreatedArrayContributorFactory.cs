// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.IntrinsicTypeRoots;

/// <summary>Creates the contributor of the arrays that Array.CreateInstance can make, for the types of one compile.</summary>
internal interface ICreatedArrayContributorFactory
{
    IIntrinsicRootContributor Create(ITypeDefinitionResolver definitions);
}
