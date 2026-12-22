// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.FormatCalls;

// The method whose result the body returns, called with each parameter of the shape in order; null for a body that does
// anything else.
internal interface IFormatForwardReader
{
    MethodInstanceModel? Read(CilMethodBody body, CompositeFormatCall shape);
}
