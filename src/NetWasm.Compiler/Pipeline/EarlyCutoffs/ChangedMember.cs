// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>A type, or a field, method or property of one, that an edit added, took away or brought back, and what a user reads of it.</summary>
internal sealed record ChangedMember(AskedMember Member, string Change);
