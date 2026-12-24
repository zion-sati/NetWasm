// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal interface IMethodDescriptorWriter
{
    // The method's descriptor object: parameterTypes is its table of parameter type ids, property the one it is an
    // accessor of.
    byte[] Write(DescriptorReservation<MethodInstanceModel> reservation, int parameterTypes, PropertyInstanceModel? property);
}
