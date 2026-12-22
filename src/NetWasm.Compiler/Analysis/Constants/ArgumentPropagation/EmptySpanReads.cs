// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// The reads of spans every caller passes empty: the instructions that answer their Length and IsEmpty, by position,
// and the positions of their _length loads.
internal sealed record EmptySpanReads(Dictionary<int, CilInstruction> Replacements, List<int> LengthLoads);
