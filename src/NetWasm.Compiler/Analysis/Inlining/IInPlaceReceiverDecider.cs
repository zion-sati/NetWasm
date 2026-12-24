// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

// Decides whether a value type's instance method uses its receiver only in place.
internal interface IInPlaceReceiverDecider
{
    bool UsesReceiverInPlace(CilMethodBody body, IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks);
}
