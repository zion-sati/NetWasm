// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal interface IFieldDescriptorWriter
{
    // The field's descriptor object.
    byte[] Write(DescriptorReservation<FieldInstanceModel> reservation);
}
