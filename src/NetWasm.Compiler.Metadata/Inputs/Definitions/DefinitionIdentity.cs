// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

/// <summary>What a definition is called (IdentityDefinitionNamer), and how many before it in its table are called the same.</summary>
public readonly record struct DefinitionIdentity(InputFingerprint Name, int Alike);
