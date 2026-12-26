// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FreshObjects;

// What a field of this type holds before anything is stored to it; null for a value no one constant is.
internal interface IFreshFieldDefaultReader
{
    FreshValue? Read(CliTypeIdentity type);
}
