// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.CallReplacements;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

// A call in a program that builds or uses a regex from a constant pattern and constant options.
internal sealed record ConstantRegexCall(CallReplacementMethod Caller, int IlOffset, RegexMember Member, RegexDeclaration Declaration);
