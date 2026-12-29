// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Guards;

// A call through an interface on a value declared as a class others may extend: where it is, the class, and what an object
// of exactly that class runs.
internal readonly record struct DeclaredClassCall(int Index, CliTypeIdentity Class, MethodInstanceModel Own);
