// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ConstrainedCalls;

// A constrained prefix that becomes a box of the value at the receiver's address, and the argument types the call carries.
internal sealed record BoxedConstrainedCall(int Prefix, CliTypeIdentity Type, ImmutableArray<CliTypeIdentity> Arguments);
