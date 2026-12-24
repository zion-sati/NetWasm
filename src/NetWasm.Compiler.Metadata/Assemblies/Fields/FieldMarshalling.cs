// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.InteropServices;

namespace NetWasm.Compiler.Metadata.Assemblies.Fields;

// A field's [MarshalAs]: its native type when its descriptor is just that, and whether it says more (IsComplex). An inline
// string or array (ByValTStr or ByValArray) also gives its SizeConst and, for an array, its ArraySubType.
internal readonly record struct FieldMarshalling(UnmanagedType? Native, bool IsComplex, int? SizeConst, UnmanagedType? ArraySubType);
