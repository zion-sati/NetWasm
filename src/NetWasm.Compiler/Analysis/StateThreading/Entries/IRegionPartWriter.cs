// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

internal interface IRegionPartWriter
{
    // Adds the part's landing, where it is protected, and its code.
    void Write(LabeledCode code, RegionSplit split, int part);
}
