// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.HotReload;

// A field of the app's own may have a static constructor that the read runs, and one whose address is taken may change. A class
// the C# compiler made up holds what it keeps for the program, such as a lambda's delegate.
internal sealed class AppFieldEffectFinder : IInitialValueEffectFinder
{
    public string? Find(InitialValueCode code, int index, InitialValueScope scope)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(scope);
        var instruction = code.Instructions[index];
        if (instruction.Operation is not (CilOperation.LoadStaticField or CilOperation.LoadStaticFieldAddress)) return null;
        var field = scope.Metadata.Fields.GetField(CilOperands.FieldKey(instruction.Operand));
        if (scope.New.Contains(field.Key) || !scope.App.Contains(field.Key.Assembly.Name)) return null;
        var owner = scope.Metadata.Types.GetTypeDefinition(field.DeclaringType);
        if (owner.Name[(owner.Name.LastIndexOf('+') + 1)..].StartsWith('<')) return null;
        var name = $"{scope.Metadata.Symbols.Format(field.DeclaringType)}.{field.Name}";
        return instruction.Operation == CilOperation.LoadStaticFieldAddress ? $"may change {name}"
            : owner.Key != scope.Class && owner.FindStaticConstructor(scope.Metadata.Methods) is not null ? $"reads {name}, whose class has a static constructor"
            : null;
    }
}
