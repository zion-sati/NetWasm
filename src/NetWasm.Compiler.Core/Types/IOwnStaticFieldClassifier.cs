// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Types;

public interface IOwnStaticFieldClassifier
{
    // Whether a static field access in a class constructor is to the statics that constructor initializes. instantiation is
    // the constructor's declaring type where its body was read for one, and null where it was read from the definition.
    bool Classify(MethodDefinitionModel constructor, CliTypeIdentity? instantiation, CilInstruction access);
}
