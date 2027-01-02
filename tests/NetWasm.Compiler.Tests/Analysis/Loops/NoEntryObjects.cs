// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.DelegateTargets;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// A method that loads no known delegate's target on entry.
internal sealed class NoEntryObjects : IEntryObjectSlotReader
{
    internal static readonly NoEntryObjects Instance = new();

    public ImmutableHashSet<(bool IsArgument, int Index)> Read(CilMethodBody body) => [];
}
