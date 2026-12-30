// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface ILambdaClassClassifier
{
    // Whether the C# compiler made the class for the lambdas and local functions of a method, by the class's name, with or without what it is nested in.
    bool IsLambdaClass(string name);
}
