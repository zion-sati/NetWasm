// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WebAssembly;
using System.Threading;
using System.Threading.Tasks;

namespace NetWasm.Wit.Netwasm.Test.Waits._1._0._0;

public static partial class SynchronousWaitExports
{
    private const int BlockSize = 256;

    public static partial uint Touch() => 1;

    // Reads standard input as a synchronous export's body would, before the input arrives, then fills blocks of its
    // own and looks at them again once the input has arrived. Only this method writes to them.
    public static async partial Task<string> Probe(bool reads)
    {
        var outcome = reads ? ReadInSynchronousExport() : "no read";
        var blocks = new IntPtr[8];
        for (var index = 0; index < blocks.Length; index++)
        {
            blocks[index] = Marshal.AllocHGlobal(BlockSize);
            for (var offset = 0; offset < BlockSize; offset++)
            {
                Marshal.WriteByte(blocks[index], offset, 0xAA);
            }
        }
        await Task.Delay(2000);
        var changed = 0;
        foreach (var block in blocks)
        {
            for (var offset = 0; offset < BlockSize; offset++)
            {
                if (Marshal.ReadByte(block, offset) != 0xAA)
                {
                    changed++;
                }
            }
            Marshal.FreeHGlobal(block);
        }
        return $"{outcome}, {changed} bytes changed";
    }

    // Waits as HttpClient.Send does: in place, with a token that a timer cancels later. The export itself is synchronous,
    // so the host ends the program if anything here blocks.
    public static partial string ProbeTimed()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        try
        {
            CanonicalAbi.RunSynchronously(async () =>
            {
                await MonotonicClockImports.WaitFor(1_000_000_000, timeout.Token);
                return true;
            });
            return "waited";
        }
        catch (InvalidOperationException)
        {
            return "refused";
        }
    }

    // The function entry nwc compiles a library from.
    public static int Run(int value) => value;

    private static string ReadInSynchronousExport()
    {
        // What generated bindings do around a synchronous export's body.
        using (CanonicalAbi.EnterSynchronousExport())
        {
            try
            {
                return $"read {Console.OpenStandardInput().Read(new byte[BlockSize], 0, BlockSize)}";
            }
            catch (InvalidOperationException)
            {
                return "refused";
            }
        }
    }
}
