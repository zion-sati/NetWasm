// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StaticData;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal interface IDescriptorReserver
{
    // Gives the member's descriptor object the next aligned place in static data, recorded under its identity.
    DescriptorReservation<T> Reserve<T>(T value, TypeDefinitionModel type, StaticDataKind kind, Dictionary<string, int> addresses,
        string identity);
}
