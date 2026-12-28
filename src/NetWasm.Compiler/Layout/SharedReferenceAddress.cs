// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

// The reference fields an explicit layout gives one address, and the type they are all declared as, or null where their types
// differ: an object stored as one of them may then be read as another its class has nothing to do with.
internal sealed record SharedReferenceAddress(ImmutableArray<PlacedReference> References, CliTypeIdentity? Type);
