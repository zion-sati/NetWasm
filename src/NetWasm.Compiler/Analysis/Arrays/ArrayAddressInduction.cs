// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

// A body whose counted loops read their arrays' elements through references, and the data references taken before those
// loops whose arrays the loops themselves do not prove non-null.
internal sealed record ArrayAddressInduction(CilMethodBody Body, ImmutableArray<UnprovenDataReference> UnprovenDataReferences);
