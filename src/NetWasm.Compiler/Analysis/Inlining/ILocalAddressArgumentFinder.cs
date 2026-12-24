// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

// Finds the arguments of a call that are the address of one of the caller's locals or arguments.
internal interface ILocalAddressArgumentFinder
{
    ImmutableHashSet<int> Find(StackSlotProducers producers, int call, MethodInstanceModel method, IJoinedLocalAddresses joined);
}
