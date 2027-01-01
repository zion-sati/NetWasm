// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IKnownLengthCallFinder
{
    // The body's calls of the SpanHelpers method with the name that takes two references and a length in bytes, where the body
    // fixes the length: each call's index and the length.
    ImmutableArray<(int Call, long Length)> Find(CilMethodBody body, string name);
}
