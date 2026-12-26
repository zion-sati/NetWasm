// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

/// <summary>A definition of an image, by what the source calls it and everything else it names.</summary>
internal readonly record struct ImageDefinition(DefinitionIdentity Identity, ShapeFingerprint Shape);
