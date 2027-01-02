// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

/// <summary>Tells whether a type is an instantiation of an interface that an array of its type argument has.</summary>
internal interface IArrayInterfaceClassifier
{
    bool IsOfArrays(CliTypeIdentity type);
}
