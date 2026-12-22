// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Cli;

// A response file's arguments, and its faults in line order.
internal sealed record NwcResponseFile(ImmutableArray<string> Arguments, ImmutableArray<string> Errors);
