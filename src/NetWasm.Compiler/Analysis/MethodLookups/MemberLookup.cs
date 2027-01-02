// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MethodLookups;

// A lookup's constant arguments: what it looks for, by name, with its BindingFlags, its parameter types (a property's index
// parameter types) and the return type it asks for, if any.
internal sealed record MemberLookup(
    MemberLookupKind Kind, string Name, int Flags, ImmutableArray<CliTypeIdentity> Parameters, CliTypeIdentity? ReturnType);

// A lookup read from a body, whose constant arguments start at the instruction `First` and run up to the call.
internal sealed record ConstantLookup(MemberLookup Lookup, int First);
