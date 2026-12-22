// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal interface IDescriptorFieldWriter
{
    // Writes the value into the named field of the descriptor object.
    void Write(byte[] descriptor, TypeDefinitionModel type, string fieldName, DescriptorValue value);
}
