// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// A method's comparisons with typeof once the closure finished: the groups that never opened and are to fold, and the
// types of the groups that opened, which stay.
internal sealed record ClosedTypeSwitchGroups(ImmutableArray<TypeSwitchGroup> Closed, ImmutableArray<CliTypeIdentity> Open);
