// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.FormatCalls;

// Whether the body of a method of the shape joins a resource key and its objects, so its call is one of keys.
internal interface IKeyJoinRecognizer
{
    bool Recognizes(CilMethodBody body, CompositeFormatCall shape);
}
