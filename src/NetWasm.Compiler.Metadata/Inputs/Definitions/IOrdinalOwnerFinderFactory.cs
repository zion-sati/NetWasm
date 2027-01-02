// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal interface IOrdinalOwnerFinderFactory
{
    IOrdinalOwnerFinder Create(PEReader image, MetadataReader reader);
}
