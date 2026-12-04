// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline;

internal interface IJsonEnumMemberNameValidator
{
    void Validate(ReachableProgram program, ITypeDefinitionResolver definitions, IFieldRepository fields,
        IFieldAttributeDescriptorReader attributes);
}

// System.Text.Json names an enum's values by its fields, and on .NET reads each field's [JsonStringEnumMemberName]
// through member reflection, which NetWasm does not have: its build of System.Text.Json takes the names from
// Enum.GetNames. An enum the program serializes (an EnumConverter<T> it reaches) whose field carries the attribute
// would be written and read under the field's own name, so the build fails, naming the enum and each such field.
internal sealed class JsonEnumMemberNameValidator : IJsonEnumMemberNameValidator
{
    internal const string ConverterDefinition = "System.Text.Json.Serialization.Converters.EnumConverter`1";
    internal const string AttributeName = "System.Text.Json.Serialization.JsonStringEnumMemberNameAttribute";

    public void Validate(ReachableProgram program, ITypeDefinitionResolver definitions, IFieldRepository fields,
        IFieldAttributeDescriptorReader attributes)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(attributes);
        var enums = new SortedDictionary<string, CliTypeIdentity>(StringComparer.Ordinal);
        foreach (var body in program.Methods.Values.Concat(program.ConstructedMethods.Values))
        {
            if (body.Method.DeclaringType is
                {
                    Shape: CliTypeShape.GenericInstantiation, ElementType.FullName: ConverterDefinition,
                    TypeArguments: [var serialized],
                })
            {
                enums.TryAdd(serialized.CanonicalName, serialized);
            }
        }
        var named = new List<string>();
        foreach (var serialized in enums.Values)
        {
            foreach (var key in definitions.ResolveTypeIdentity(serialized).Fields)
            {
                var field = fields.GetField(key);
                if (field.IsStatic && !attributes.Read(key, AttributeName).IsEmpty)
                    named.Add($"{serialized.FullName}.{field.Name}");
            }
        }
        if (named.Count == 0) return;
        throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.UnreadableMemberAttribute,
            $"[JsonStringEnumMemberName] on {string.Join(", ", named)}: System.Text.Json reads it through member " +
            "reflection, which NetWasm does not have, so the value would be written and read under the field's own name. " +
            "Remove the attribute, or give the enum a JsonConverter that names its values."));
    }
}
