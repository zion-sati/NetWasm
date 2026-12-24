// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

// The slots a publication writes, and whether a root it publishes is live (rather than deferred until its slot holds a value).
internal sealed record StoredRootSlots(IReadOnlySet<int> Slots, bool PublishesLiveRoot);
