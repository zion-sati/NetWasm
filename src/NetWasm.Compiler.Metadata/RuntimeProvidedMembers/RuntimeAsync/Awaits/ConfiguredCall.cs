// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;

// A call whose task is awaited through ConfigureAwait with a constant: the instructions that configured the task, which are
// dropped, whether the await continues anywhere, and the task's type.
internal sealed record ConfiguredCall(int CallOffset, ImmutableArray<int> Dropped, bool ContinuesAnywhere, CliTypeIdentity Task);
