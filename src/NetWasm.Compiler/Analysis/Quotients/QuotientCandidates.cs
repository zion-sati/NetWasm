// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Quotients;

// The divisions and remainders of a body that can take part, by the index of the operation.
internal sealed record QuotientCandidates(
    IReadOnlyDictionary<int, QuotientDivision> Divisions, IReadOnlyDictionary<int, QuotientKey> Remainders);
