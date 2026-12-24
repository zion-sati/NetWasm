// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal interface IDescriptorOwnerWriter
{
    // Writes the type that declares the member, and whether using the member needs that type given.
    void Write(byte[] descriptor, TypeDefinitionModel type, CliTypeIdentity declaringType);
}
