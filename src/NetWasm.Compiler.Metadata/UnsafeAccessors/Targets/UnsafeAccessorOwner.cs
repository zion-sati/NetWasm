// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;

// The accessor's first type as declared (the receiver) and the type that owns the member, or why the signature names none.
internal sealed record UnsafeAccessorOwner(CliTypeIdentity Receiver, CliTypeIdentity Owner, UnsafeAccessorFailure? Failure = null);
