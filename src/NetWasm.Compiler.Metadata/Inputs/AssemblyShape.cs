// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Inputs;

/// <summary>The fingerprint of an assembly's shape, and of the part of it that is no definition's or reference's.</summary>
internal readonly record struct AssemblyShape(InputFingerprint Whole, InputFingerprint Module, bool HasExtensions);
