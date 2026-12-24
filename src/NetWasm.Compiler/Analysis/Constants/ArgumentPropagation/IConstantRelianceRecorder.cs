// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal interface IConstantRelianceRecorder
{
    void Record(Dictionary<string, HashSet<ScalarConstant>?[]> relied, string method, HashSet<ScalarConstant>?[] values);
}
