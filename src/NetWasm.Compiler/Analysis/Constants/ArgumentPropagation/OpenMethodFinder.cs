// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// Opens the roots, and the methods called other than from IL (from the host, native callbacks, descriptors, generated
// callers), the targets of a site sharing the object dispatch body or declared on object, a target whose parameters are
// not its declaration's (a delegate's closed or open-instance target), which does not take the site's arguments one for
// one, and the methods a body inlined.
internal sealed class OpenMethodFinder(IInlinedMethodOpener inlined) : IOpenMethodFinder
{
    private const string ObjectType = "primitive:object";

    private readonly IInlinedMethodOpener _inlined = inlined ?? throw new ArgumentNullException(nameof(inlined));

    public bool[] Find(ReachableProgram program, ReachabilityRoots roots, ManagedMethodBody[] bodies,
        DispatchCallSiteModel[] distinctSites, MethodPlaces places)
    {
        var boundaryKeys = roots.Methods.Concat(roots.InvokedMethods).Concat(program.Exports.Select(export => export.Method)).ToHashSet();
        if (program.EntryPoint is not null) boundaryKeys.Add(program.EntryPoint.Key);
        var boundary = new bool[bodies.Length];
        for (var position = 0; position < bodies.Length; position++)
        {
            // A known-argument copy shares its method's key, but only the direct calls that pass its values reach it.
            boundary[position] = bodies[position].Method.KnownArguments is null &&
                boundaryKeys.Contains(bodies[position].Method.Definition.Key);
        }
        foreach (var name in program.CallableMethods.Keys.Concat(program.NativeCallbacks.Keys)
                     .Concat(program.MethodDescriptors.Values.Select(static method => method.CanonicalName))
                     .Concat(program.GeneratedCallees))
        {
            if (places.TryFind(name, out var position)) boundary[position] = true;
        }
        foreach (var site in distinctSites)
        {
            if (site.SharesObjectDispatch || site.Declaration.DeclaringType.CanonicalName == ObjectType)
                Open(boundary, places.Of(site.Targets));
        }
        // Reading every site's targets' signatures is most of this and reads only the program, so it runs on all cores.
        foreach (var mismatched in OrderedParallel.Map(distinctSites.Length, index => Mismatched(distinctSites[index], places)))
        {
            if (mismatched is not null) Open(boundary, mismatched);
        }
        foreach (var body in bodies) _inlined.Open(boundary, places, body);
        return boundary;
    }

    // The places of a site's targets whose parameter count is not its declaration's.
    private static int[]? Mismatched(DispatchCallSiteModel site, MethodPlaces places)
    {
        List<int>? found = null;
        var count = site.Declaration.Signature.ParameterTypes.Length;
        foreach (var target in site.Targets)
        {
            if (target.Method.Signature.ParameterTypes.Length != count &&
                places.TryFind(target.Method.CanonicalName, out var position))
            {
                (found ??= []).Add(position);
            }
        }
        return found?.ToArray();
    }

    private static void Open(bool[] open, int[] places)
    {
        foreach (var place in places) open[place] = true;
    }
}
