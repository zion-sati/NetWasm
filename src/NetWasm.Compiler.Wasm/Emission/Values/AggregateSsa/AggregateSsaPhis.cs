// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

// The phis that merge different values, and what each dropped phi's value stands for.
internal sealed record AggregateSsaPhis(
    ImmutableArray<ManagedAggregateSsaPhi> Phis,
    IReadOnlyDictionary<ManagedAggregateSsaValue, ManagedAggregateSsaValue> Replacements);
