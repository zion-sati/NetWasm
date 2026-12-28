// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// A local that holds null or the one new object the local Source holds, by index in the body: the object's class, Source's store, the local's
// stores of null and of the object, the loads a null test takes, and the loads that use the object.
internal sealed record NullOrObjectLocal(int Local, int Source, CliTypeIdentity Type, int Made, ImmutableArray<int> NullStores, ImmutableArray<int> ObjectStores,
    ImmutableArray<int> Tests, ImmutableArray<int> Objects);
