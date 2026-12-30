// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

// What a method's receivers are known to hold, with the blocks and dominators its loads are ordered by.
internal sealed record ReceiverFacts(
    Lazy<IReadOnlyDictionary<int, ExactLocal>> Allocations,
    Lazy<IReadOnlyDictionary<int, CliTypeIdentity>> Arrays,
    Lazy<StorePlaces> Places);
