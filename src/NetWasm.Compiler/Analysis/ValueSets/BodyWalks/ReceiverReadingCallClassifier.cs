// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// Object's and Enum's members that read the value they are called on and change nothing.
internal sealed class ReceiverReadingCallClassifier : IReceiverReadingCallClassifier
{
    public bool Classify(MethodInstanceModel callee)
    {
        ArgumentNullException.ThrowIfNull(callee);
        return callee.Definition.Name is "ToString" or "GetHashCode" or "Equals" or "HasFlag" or "CompareTo" &&
            (callee.DeclaringType.CanonicalName is "primitive:object" or "primitive:bool" ||
             callee.DeclaringType.CoreLibFullName is "System.Object" or "System.ValueType" or "System.Enum" or "System.Boolean");
    }
}
