// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.FreshObjects;

// What a field of this type gives back once the value is stored to it; null when that is not known, or not the value.
internal interface IFreshFieldValueReader
{
    FreshValue? Read(CilMethodBody body, CliTypeIdentity type, FreshValue? value);
}
