// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Globalization;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

// The constants that take the place of loads of the type's fields (ConstantStaticFieldRewriter).
internal sealed class ConstructorStoreFactReader(IStaticConstructorStoreReader stores, ITypeRepository types) : ICalleeFactReader
{
    private readonly IStaticConstructorStoreReader _stores = stores ?? throw new ArgumentNullException(nameof(stores));
    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));

    public string? Read(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (method.Definition.Name != ".cctor") return null;
        var stored = _stores.Read(_types.GetTypeDefinition(method.Definition.DeclaringType));
        // A literal comes last with its length, so that no text in it reads as another field's store.
        return string.Join('\n', stored.Constants.OrderBy(static pair => pair.Key.MetadataToken).Select(static pair => string.Create(CultureInfo.InvariantCulture,
                $"{pair.Key.MetadataToken:x8} {pair.Value.Kind} {pair.Value.Integer} {BitConverter.DoubleToInt64Bits(pair.Value.Real)} {pair.Value.Literal?.Length ?? -1} {pair.Value.Literal}"))
            .Concat(stored.ZeroFields.Select(static field => field.MetadataToken).Order().Select(static token => string.Create(CultureInfo.InvariantCulture, $"{token:x8} zero")))
            .Append(stored.Complete ? "complete" : "more"));
    }
}
