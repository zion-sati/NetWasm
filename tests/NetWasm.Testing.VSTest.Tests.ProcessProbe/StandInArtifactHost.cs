// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Globalization;
using NetWasm.Hosting.Execution;

namespace NetWasm.Testing.VSTest.Tests.ProcessProbe;

/// <summary>Answers the hosting client as a program's local host does, for a program that ends with the exit code its request's first argument gives.</summary>
internal static class StandInArtifactHost
{
    internal static int Run(string requestPath, string resultPath)
    {
        var request = new NetWasmExecutionRequestReader(new NetWasmExecutionRequestValidator())
            .Read(File.ReadAllBytes(requestPath));
        Console.Out.WriteLine("The program ran.");
        var exitCode = int.Parse(request.Arguments[0], CultureInfo.InvariantCulture);
        File.WriteAllBytes(resultPath, new NetWasmExecutionResultWriter(new NetWasmExecutionResultValidator())
            .Write(new(1, NetWasmCompletionKind.Normal, exitCode, null, [])));
        return 0;
    }
}
