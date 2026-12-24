// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// The structs a body's address uses view as another type, and the memory they read or write as another type.
internal readonly record struct AddressUseResolution(
    ImmutableArray<CliTypeIdentity> Views, ImmutableArray<MemoryRetyping> Retypings);
