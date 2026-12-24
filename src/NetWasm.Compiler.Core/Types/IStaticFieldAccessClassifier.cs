// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Types;

public interface IStaticFieldAccessClassifier
{
    // Whether the instruction loads, stores or takes the address of a static field it names, and so checks that the
    // field's type is initialized.
    bool Classify(CilInstruction instruction);
}
