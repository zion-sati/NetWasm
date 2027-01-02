// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

// What the methods of a nest of types do with the fields they name. Stores has the one delegate every write of a field makes,
// or null when a write makes another or an instruction other than a load names the field; LoadedElsewhere has the static
// fields a load outside the caching code (ICachedDelegateWindowFinder) names.
internal sealed record CachedDelegateNest(
    IReadOnlyDictionary<EntityKey, CachedDelegateStore?> Stores, IReadOnlySet<EntityKey> LoadedElsewhere);
