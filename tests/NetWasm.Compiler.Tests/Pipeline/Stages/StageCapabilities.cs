// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

// The collaborators of a pipeline stage: each records the calls it gets, in the order the stage makes them.
internal sealed class StageCapabilities
{
    public List<(Type Capability, object?[] Arguments)> Calls { get; } = [];

    // A capability that answers every call with the result.
    public T Of<T>(object? result = null)
        where T : class
    {
        var capability = DispatchProxy.Create<T, Recording>();
        var recording = (Recording)(object)capability;
        recording.Record = arguments => Calls.Add((typeof(T), arguments));
        recording.Result = result;
        return capability;
    }

    public object?[] ArgumentsOf<T>() => Assert.Single(Calls, call => call.Capability == typeof(T)).Arguments;

#pragma warning disable CA1852 // DispatchProxy derives each capability's type from it.
    public class Recording : DispatchProxy
#pragma warning restore CA1852
    {
        internal Action<object?[]> Record { get; set; } = null!;

        internal object? Result { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Record(args ?? []);
            return Result;
        }
    }
}
