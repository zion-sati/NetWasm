// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.FormatCalls;

// The call a method would make if it formats its parameters: null for one whose signature is not a composite format's.
internal interface IFormatShapeReader
{
    CompositeFormatCall? Read(MethodInstanceModel method);
}
