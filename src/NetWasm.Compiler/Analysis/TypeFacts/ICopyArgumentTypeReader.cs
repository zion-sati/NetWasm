// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeFacts;

internal interface ICopyArgumentTypeReader
{
    // The class any object an argument holds has exactly, by argument, where the body is a known-argument copy's and says so.
    IReadOnlyDictionary<int, CliTypeIdentity> Read(CilMethodBody body);
}
