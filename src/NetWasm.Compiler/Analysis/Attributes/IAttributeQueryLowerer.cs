// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Attributes;

internal interface IAttributeQueryLowerer
{
    CilMethodBody Lower(CilMethodBody body);
}

// A compile without System.Attribute has no queries to lower.
internal sealed class NoAttributeQueries : IAttributeQueryLowerer
{
    public static readonly NoAttributeQueries Instance = new();

    public CilMethodBody Lower(CilMethodBody body) => body;
}
