// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

// One [GeneratedRegex] declaration: a pattern, the options that change how it matches, and whether it takes a timeout.
internal sealed record RegexDeclaration(string Pattern, RegexOptions Options, bool HasTimeout);
