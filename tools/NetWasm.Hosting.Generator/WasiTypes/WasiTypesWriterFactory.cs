// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Frozen;
using NetWasm.Hosting.Generator.WasiTypes.Kinds;

namespace NetWasm.Hosting.Generator.WasiTypes;

internal static class WasiTypesWriterFactory
{
    public static IWasiTypesWriter Create()
    {
        var bodies = new WasiTypeBodyWriter(new Dictionary<string, IWasiTypeKindWriter>
        {
            ["type"] = new AliasTypeKindWriter(),
            ["enum"] = new EnumTypeKindWriter(),
            ["flags"] = new FlagsTypeKindWriter(),
            ["future"] = new FutureTypeKindWriter(),
            ["handle"] = new HandleTypeKindWriter(),
            ["list"] = new ListTypeKindWriter(),
            ["option"] = new OptionTypeKindWriter(),
            ["record"] = new RecordTypeKindWriter(),
            ["result"] = new ResultTypeKindWriter(),
            ["stream"] = new StreamTypeKindWriter(),
            ["tuple"] = new TupleTypeKindWriter(),
            ["variant"] = new VariantTypeKindWriter(),
        }.ToFrozenDictionary(StringComparer.Ordinal));
        var expressions = new WasiTypeExpressionWriter(bodies);
        return new WasiTypesWriter(
            new ServedWasiInterfaceReader(ServedWasiImports.All),
            new WasiInterfaceWriter(new WasiFunctionTypeWriter(expressions), bodies, expressions));
    }
}
