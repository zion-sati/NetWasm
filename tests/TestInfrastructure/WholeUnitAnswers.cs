// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.TestInfrastructure;

// An answer's encoding in one piece, as a segment gives it back.
internal static class WholeUnitAnswers
{
    internal static byte[]? Encode(UnitQueryKind kind, string key, object? value) => UnitAnswerCodec.Encode(kind, key, value) is { } answer
        ? [.. answer.Head.Span, .. answer.Tail.Span]
        : null;
}
