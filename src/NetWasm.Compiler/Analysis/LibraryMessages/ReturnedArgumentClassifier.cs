// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LibraryMessages;

// The lookup every .NET library's SR members call begins `if (UsingResourceKeys()) return resourceKey;`: where the project
// uses resource keys, it gives its key back.
internal sealed class ReturnedArgumentClassifier(ISwitchDecidedEntryFinder entries) : IReturnedArgumentClassifier
{
    private readonly ISwitchDecidedEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public bool Classify(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return _entries.Find(body) is { } entry &&
            body.Instructions.Skip(entry).Where(instruction => instruction.Operation != CilOperation.Nop).Take(2).ToArray() is
                [{ Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: 0 } }, { Operation: CilOperation.Return }];
    }
}
