// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout.MemberDescriptors;

internal interface IAccessorPropertyIndexer
{
    // The property each accessor belongs to, by the accessor's canonical name; an accessor of two fails.
    IReadOnlyDictionary<string, PropertyInstanceModel> Index(IEnumerable<PropertyInstanceModel> properties);
}
