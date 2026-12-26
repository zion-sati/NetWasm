// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ConstrainedCalls;

// A value type that inherits a parameterless ToString from Object or ValueType still has its
// managed pointer on the stack, not a box, so a direct call would read the value as an object.
// CoreLib's by-reference helper answers with the value type's name, as the boxed call does.
internal sealed class InheritedToStringFinder(
    ITypeFinder types,
    IMethodRepository methods,
    ISymbolFormatter symbols,
    IConstrainedInstanceBuilder instances) : IInheritedToStringFinder
{
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ISymbolFormatter _symbols = symbols ?? throw new ArgumentNullException(nameof(symbols));
    private readonly IConstrainedInstanceBuilder _instances = instances ?? throw new ArgumentNullException(nameof(instances));

    public MethodInstanceModel? Find(ConstrainedCallSite site)
    {
        var implementation = site.Implementation;
        if (!site.ConcreteType.IsValueType || site.ConcreteType.IsEnum || implementation.IsStatic ||
            implementation.Name != "ToString" || !implementation.Signature.ParameterTypes.IsEmpty ||
            _symbols.Format(implementation.DeclaringType) is not ("System.Object" or "System.ValueType"))
        {
            return null;
        }
        var helper = _types.FindType("System.Runtime.CompilerServices.RuntimeHelpers", "ToString on a struct that does not override it").Methods
            .Select(_methods.GetMethod)
            .ContractMember(method => method.Name == "ValueTypeToString" && method.GenericArity == 1,
                "System.Runtime.CompilerServices.RuntimeHelpers", "ValueTypeToString", "of 1 type parameter(s)");
        return _instances.Build(helper, [], [site.ConstrainedType]);
    }
}
