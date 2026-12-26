// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

// The CIL of one method body and the metadata its tokens name.
internal sealed record MethodCode(MetadataReader Metadata, byte[] Bytes);
