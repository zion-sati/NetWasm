// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// The instructions that change where a parameter's class is known, by position, and the declared parameters whose class
// they rely on.
internal sealed record ParameterTypeReads(IReadOnlyDictionary<int, CilInstruction> Replacements, IReadOnlySet<int> Parameters);
