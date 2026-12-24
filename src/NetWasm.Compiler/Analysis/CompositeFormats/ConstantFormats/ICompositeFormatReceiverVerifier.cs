// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;

internal interface ICompositeFormatReceiverVerifier
{
    // Whether the static helper may take the call's place for the object it is called on.
    bool Verify(CompositeFormatScan scan, int index, CompositeFormatCall call, int formatSlot);
}
