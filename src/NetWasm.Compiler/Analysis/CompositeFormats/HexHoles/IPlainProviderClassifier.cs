// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;

// Whether the format provider an instruction pushes is known to give no custom formatter.
internal interface IPlainProviderClassifier
{
    bool IsPlain(CilInstruction provider);
}
