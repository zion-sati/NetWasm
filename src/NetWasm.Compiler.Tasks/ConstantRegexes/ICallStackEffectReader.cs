// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal interface ICallStackEffectReader
{
    // How many arguments the method or standalone signature takes, its receiver included, and whether it returns a value.
    CallStackEffect Read(MetadataReader metadata, EntityHandle method);
}
