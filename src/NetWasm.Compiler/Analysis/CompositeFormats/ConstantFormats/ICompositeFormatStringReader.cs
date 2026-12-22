// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;

internal interface ICompositeFormatStringReader
{
    // The constant format the call alone reads, naming only the arguments given; null for any other.
    ConstantFormat? Read(CompositeFormatScan scan, int index, CompositeFormatCall call, CompositeFormatSources sources);
}
