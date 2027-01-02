// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.Barebones;

// UsesExceptions: the program that the development mode reaches has a throw or a catch, so it is the same answer at every level.
internal sealed record BarebonesProgramFacts(bool UsesExceptions);
