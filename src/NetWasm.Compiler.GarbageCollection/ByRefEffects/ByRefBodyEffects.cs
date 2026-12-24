// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

// A body's effects, and the methods whose effects they were read from.
internal sealed record ByRefBodyEffects(ManagedByRefMethodEffects Effects, IReadOnlySet<string> Callees);
