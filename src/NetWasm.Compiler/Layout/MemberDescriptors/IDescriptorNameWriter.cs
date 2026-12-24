// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal interface IDescriptorNameWriter
{
    // Writes the member's name where the program asks for the names of its descriptors.
    void Write(byte[] descriptor, TypeDefinitionModel type, string identity, string name);
}
