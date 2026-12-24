// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Barebones;

// C# makes objects of classes the program never names. Their names tell which C# made them: a lambda's captured variables
// are in a <>c__DisplayClass, a lambda that captures nothing in <>c, and an iterator or async method is a <Name>d__.
internal sealed class NewObjectDescriber(ITypeDisplayNamer names) : INewObjectDescriber
{
    private readonly ITypeDisplayNamer _names = names ?? throw new ArgumentNullException(nameof(names));

    public string Describe(CliTypeIdentity type, ProgramReachability program)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(program);
        var definition = program.TypeDefinitions.ResolveTypeIdentity(type);
        // A nested type's name starts with its outer types'.
        var name = definition.Name[(definition.Name.LastIndexOf('+') + 1)..];
        return name switch
        {
            _ when program.TypeClassifier.IsDelegateType(definition.Key) => "a delegate (a lambda or method group)",
            ['<', '>', 'c', '_', '_', 'D', ..] => "a closure (the variables a lambda captures)",
            ['<', '>', 'c', ..] => "a lambda's object",
            _ when name.Contains(">d", StringComparison.Ordinal) => "an iterator or async method's object",
            _ => $"new {_names.Name(type)}",
        };
    }
}
