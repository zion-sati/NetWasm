// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using System.Collections.Generic;
using NetWasm.Compiler.Wasm.Emission.Results;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IRunningDataComparer
{
    // The data of the compiled parts that differs from the running program's as it started; placements are all of its data's.
    RunningDataChanges Compare(RunningProgram running, ModuleParts compiled, IEnumerable<KeyValuePair<StaticDataKey, StaticDataPlacement>> placements);
}
