// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A GetType call at an instruction index, and the position of the static type it names among the distinct ones.
internal readonly record struct GetTypeSite(int Index, int TypeIndex);

// The GetType calls of one method, and the offsets something branches to.
internal sealed record GetTypeMethodSites(ManagedMethodBody Method, IReadOnlySet<int> Targets, ImmutableArray<GetTypeSite> Sites);

// The GetType calls of a program, method by method, and the distinct static types they name in the order they are met.
internal sealed record GetTypeSiteSet(ImmutableArray<GetTypeMethodSites> Methods, ImmutableArray<CliTypeIdentity> Types);
