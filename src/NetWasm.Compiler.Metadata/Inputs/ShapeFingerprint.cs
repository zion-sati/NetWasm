// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Inputs;

/// <summary>
/// The fingerprint of a part of an assembly's metadata, and apart from it that of its nullability annotations: the C# compiler
/// keeps those on a type or on its members, whichever needs fewer, so a new method can move the annotations of the others.
/// </summary>
internal readonly record struct ShapeFingerprint(InputFingerprint Shape, InputFingerprint Annotations);
