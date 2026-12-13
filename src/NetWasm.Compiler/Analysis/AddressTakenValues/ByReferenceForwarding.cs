// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressTakenValues;

// A body whose by-reference locals that held a variable's address became that address, and the variables other than
// System.Numerics vectors whose holders went.
internal sealed record ByReferenceForwarding(CilMethodBody Body, ImmutableHashSet<AddressedVariable> Others);
