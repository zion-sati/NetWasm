// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

/// <summary>Whether a query for the attributes of the type in a field may be answered from what the constructors store there.</summary>
internal interface IHeldTypeFieldClassifier
{
    bool Classify(FieldDefinitionModel field);
}
