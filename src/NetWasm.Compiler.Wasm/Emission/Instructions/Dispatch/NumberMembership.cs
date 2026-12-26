// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;

/// <summary>Whether the number LoadKey writes is one of the given ones, and the code for either answer.</summary>
internal sealed class NumberMembership(
    IEnumerable<ProgramNumber> numbers, Action whenIn, Action whenOut, Action<IWasmInstructionWriter> loadKey)
{
    public IEnumerable<ProgramNumber> Numbers { get; } = numbers;
    public Action WhenIn { get; } = whenIn;
    public Action WhenOut { get; } = whenOut;
    public Action<IWasmInstructionWriter> LoadKey { get; } = loadKey;
}
