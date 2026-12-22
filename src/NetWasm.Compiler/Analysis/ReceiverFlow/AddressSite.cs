// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// A site's origins are its argument's, as a list like a variable's stores: a view's (Viewed is the struct), or an
// offset's, which shifts them by whole Step values or, where Step is null, by bytes.
internal sealed record AddressSite(CliTypeIdentity? Viewed, List<ImmutableArray<AddressOrigin>> Argument, bool Shifts = false,
    CliTypeIdentity? Step = null);

// A load or store of a type through an address (AddressUses.Accessed).
internal sealed record AddressAccess(ImmutableArray<AddressOrigin> Address, CliTypeIdentity Type, bool Write, bool ThroughData);

// A move of bytes from the memory at one address to that at another.
internal sealed record AddressMove(ImmutableArray<AddressOrigin> Destination, ImmutableArray<AddressOrigin> Source);
