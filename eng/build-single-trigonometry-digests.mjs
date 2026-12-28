// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Records what the runtime's C library returns for every float the compiler folds MathF.Sin, Cos and Tan of: each
// finite float below 2^28*(pi/2) in magnitude (MuslSingleTrigonometry.LargeReductionBits), both signs. It calls musl's
// sinf, cosf, tanf and sincosf in the oracle libm (eng/build-oracle-libm.sh: Emscripten's own libc, the one every
// NetWasm program links) for wasm32 and wasm64, hashes each function's results block by block, and writes the hashes
// with the Emscripten version they were taken at. MuslSingleTrigonometryEveryFloatTests computes the same hashes with
// the compiler's port and compares them; sincosf's two results must match sinf's and cosf's, as MathF.SinCos folds a
// constant through Sin and Cos. It also records the bits of each constant musl's sources in that Emscripten's sysroot
// define for these functions, which the port must carry exactly: a coefficient one bit off can leave every float
// result the same and still not be musl's. Run it after the oracle libm is rebuilt for a new Emscripten.
//
// usage: NETWASM_EMSDK_ROOT=<the pinned emsdk> node eng/build-single-trigonometry-digests.mjs
//        (NETWASM_DIGEST_WORKERS: worker threads, default the cores)
import { createHash } from "node:crypto";
import { readFile, writeFile } from "node:fs/promises";
import { availableParallelism } from "node:os";
import { Worker, isMainThread, parentPort, workerData } from "node:worker_threads";

const largeReductionBits = 0x4dc90fdb;
const blockBits = 24;
const blockCount = Math.ceil(largeReductionBits / 2 ** blockBits);
const functions = ["sinf", "cosf", "tanf", "sincosf.sin", "sincosf.cos"];
const chunkInputs = 1 << 16;

// The SHA-256 of a block's results for each function: each result's float bits as a little-endian 32-bit word, in
// input order, hashed a chunk at a time.
function hashBlock(block, negative, evaluate) {
  const first = Math.min(block * 2 ** blockBits, largeReductionBits);
  const end = Math.min((block + 1) * 2 ** blockBits, largeReductionBits);
  const sign = negative ? 0x80000000 : 0;
  const hashes = functions.map(() => createHash("sha256"));
  const chunks = functions.map(() => new Uint32Array(chunkInputs));
  let count = 0;
  const flush = () => {
    chunks.forEach((chunk, index) => hashes[index].update(new Uint8Array(chunk.buffer, 0, count * 4)));
    count = 0;
  };
  for (let magnitude = first; magnitude < end; magnitude++) {
    const results = evaluate((magnitude | sign) >>> 0);
    for (let index = 0; index < results.length; index++) chunks[index][count] = results[index];
    if (++count === chunkInputs) flush();
  }
  flush();
  return { inputs: end - first, hashes: hashes.map(hash => hash.digest("hex")) };
}

// A double's bits as 16 hex digits.
function doubleBits(value) {
  const view = new DataView(new ArrayBuffer(8));
  view.setFloat64(0, value);
  return `0x${view.getBigUint64(0).toString(16).padStart(16, "0")}`;
}

// A C hexadecimal floating constant of musl's form, as `-0x15555554cbac77.0p-55`: its 53-bit significand and power of
// two are exact in a double.
function hexFloat(sign, significand, exponent) {
  const value = Number(BigInt(`0x${significand}`)) * 2 ** Number(exponent);
  return sign === "-" ? -value : value;
}

// The one match of a pattern in a file, or an error naming what is missing.
function only(text, pattern, file, what) {
  const matches = [...text.matchAll(pattern)];
  if (matches.length !== 1) throw new Error(`Expected one ${what} in ${file}, found ${matches.length}.`);
  return matches[0];
}

// The constants of musl's float trigonometry (src/math in Emscripten's libc), by the names the compiler's port gives
// them (MuslSingleTrigonometry).
async function muslConstants(sysroot) {
  const math = new URL("system/lib/libc/musl/src/math/", sysroot);
  const read = async file => [file, await readFile(new URL(file, math), "utf8")];
  const constants = {};
  const hex = "(-?)\\s*0x([0-9a-fA-F]+)\\.0p(-?\\d+)";
  for (const [file, names] of [["__sindf.c", ["S1", "S2", "S3", "S4"]], ["__cosdf.c", ["C0", "C1", "C2", "C3"]]]) {
    const [, text] = await read(file);
    for (const name of names) {
      const [, sign, significand, exponent] = only(text, new RegExp(`^${name}\\s*=\\s*${hex}\\s*[,;]`, "gm"), file, name);
      constants[name] = hexFloat(sign, significand, exponent);
    }
  }
  const [, tan] = await read("__tandf.c");
  const table = only(tan, /static const double T\[\] = \{([^}]*)\};/g, "__tandf.c", "T[]")[1];
  const entries = [...table.matchAll(new RegExp(hex, "g"))];
  if (entries.length !== 6) throw new Error(`Expected six entries in __tandf.c's T[], found ${entries.length}.`);
  entries.forEach(([, sign, significand, exponent], index) => { constants[`T${index}`] = hexFloat(sign, significand, exponent); });
  // sinf, cosf and tanf each define the multiples of pi/2 they reduce by from math.h's M_PI_2.
  const header = await readFile(new URL("system/lib/libc/musl/include/math.h", sysroot), "utf8");
  const halfPi = Number(only(header, /^#define M_PI_2\s+([0-9.]+)/gm, "math.h", "M_PI_2")[1]);
  const multiples = ["OnePio2", "TwoPio2", "ThreePio2", "FourPio2"];
  for (const [file, prefix] of [["sinf.c", "s"], ["cosf.c", "c"], ["tanf.c", "t"]]) {
    const [, text] = await read(file);
    multiples.forEach((name, index) => {
      const factor = Number(only(text, new RegExp(`^${prefix}${index + 1}pio2\\s*=\\s*(\\d)\\*M_PI_2\\s*[,;]`, "gm"), file,
        `${prefix}${index + 1}pio2`)[1]);
      const value = factor * halfPi;
      if (name in constants && constants[name] !== value) throw new Error(`${file}'s ${prefix}${index + 1}pio2 differs from sinf.c's.`);
      constants[name] = value;
    });
  }
  const [, reduction] = await read("__rem_pio2f.c");
  for (const [name, symbol] of [["InvPio2", "invpio2"], ["Pio2_1", "pio2_1"], ["Pio2_1t", "pio2_1t"]]) {
    constants[name] = Number(only(reduction, new RegExp(`^${symbol}\\s*=\\s*([0-9.]+e[-+]\\d+)\\s*[,;]`, "gm"), "__rem_pio2f.c", symbol)[1]);
  }
  // toint is 1.5/EPS, EPS being DBL_EPSILON where FLT_EVAL_METHOD is 0, as it is on WebAssembly.
  only(reduction, /^toint\s*=\s*1\.5\/EPS\s*[,;]/gm, "__rem_pio2f.c", "toint");
  only(reduction, /^#if FLT_EVAL_METHOD==0 \|\| FLT_EVAL_METHOD==1\n#define EPS DBL_EPSILON$/gm, "__rem_pio2f.c", "EPS");
  constants.ToInt = 1.5 / 2 ** -52;
  return Object.fromEntries(Object.entries(constants).map(([name, value]) => [name, doubleBits(value)]));
}

async function evaluator(directory, target) {
  const bytes = await readFile(new URL(`oracle-libm-${target}.wasm`, directory));
  const { instance } = await WebAssembly.instantiate(bytes, {});
  const libm = instance.exports;
  libm._initialize();
  const wide = target === "wasm64";
  const cell = libm.malloc(wide ? 16n : 16);
  const sinCell = cell;
  const cosCell = wide ? cell + 4n : cell + 4;
  const bits = new Uint32Array(1);
  const value = new Float32Array(bits.buffer);
  const toBits = result => { value[0] = result; return bits[0]; };
  // sincosf allocates nothing, so libm's memory keeps its buffer.
  const memory = new Uint32Array(libm.memory.buffer);
  const sinWord = Number(sinCell) / 4;
  const cosWord = Number(cosCell) / 4;
  return input => {
    bits[0] = input;
    const x = value[0];
    const results = [toBits(libm.sinf(x)), toBits(libm.cosf(x)), toBits(libm.tanf(x))];
    libm.sincosf(x, sinCell, cosCell);
    results.push(memory[sinWord], memory[cosWord]);
    return results;
  };
}

if (isMainThread) {
  const root = new URL("../", import.meta.url);
  const oracle = new URL("tests/NetWasm.Compiler.Tests/Correctness/", root);
  const manifest = JSON.parse(await readFile(new URL("oracle-libm.json", oracle), "utf8"));
  const toolchain = JSON.parse(await readFile(new URL("eng/toolchain.json", root), "utf8"));
  if (manifest.emscripten !== toolchain.emscripten) {
    throw new Error(`The oracle libm was built with Emscripten ${manifest.emscripten}; eng/toolchain.json pins ` +
      `${toolchain.emscripten}. Rebuild it first (eng/build-oracle-libm.sh).`);
  }
  for (const name of ["sinf", "cosf", "tanf", "sincosf"]) {
    if (!manifest.functions.includes(name)) throw new Error(`The oracle libm does not export '${name}'.`);
  }
  const emsdk = process.env.NETWASM_EMSDK_ROOT ?? process.env.EMSDK_ROOT;
  if (!emsdk) throw new Error("Set NETWASM_EMSDK_ROOT to the pinned emsdk installation.");
  const sysroot = new URL(`file://${emsdk.replace(/\/?$/, "/")}upstream/emscripten/`);
  const version = JSON.parse(await readFile(new URL("emscripten-version.txt", sysroot), "utf8"));
  if (version !== toolchain.emscripten) {
    throw new Error(`${emsdk} holds Emscripten ${version}; eng/toolchain.json pins ${toolchain.emscripten}.`);
  }
  const constants = await muslConstants(sysroot);
  const workers = Number(process.env.NETWASM_DIGEST_WORKERS ?? availableParallelism());
  const jobs = [];
  for (const target of ["wasm32", "wasm64"]) {
    for (const negative of [false, true]) {
      for (let block = 0; block < blockCount; block++) jobs.push({ target, negative, block });
    }
  }
  const results = new Map();
  let next = 0;
  await Promise.all(Array.from({ length: workers }, () => new Promise((resolve, reject) => {
    const worker = new Worker(new URL(import.meta.url), { workerData: { oracle: oracle.href } });
    const post = () => next < jobs.length ? worker.postMessage(jobs[next++]) : worker.terminate().then(resolve);
    worker.on("message", ({ job, block }) => {
      results.set(`${job.target} ${job.negative} ${job.block}`, block);
      post();
    });
    worker.on("error", reject);
    post();
  })));
  const digests = Object.fromEntries(functions.map(name => [name, []]));
  let inputs = 0;
  for (const negative of [false, true]) {
    for (let block = 0; block < blockCount; block++) {
      const narrow = results.get(`wasm32 ${negative} ${block}`).hashes;
      const wide = results.get(`wasm64 ${negative} ${block}`).hashes;
      inputs += results.get(`wasm32 ${negative} ${block}`).inputs;
      functions.forEach((name, index) => {
        if (narrow[index] !== wide[index]) {
          throw new Error(`wasm32 and wasm64 differ for ${name}, ${negative ? "negative" : "positive"} block ${block}.`);
        }
        digests[name].push(narrow[index]);
      });
    }
  }
  const output = new URL("tests/NetWasm.Compiler.Tests/Analysis/Constants/single-trigonometry-digests.json", root);
  await writeFile(output, JSON.stringify({
    emscripten: manifest.emscripten,
    largeReductionBits: "0x4dc90fdb",
    inputs,
    blockBits,
    hash: "SHA-256 of each result's bits as little-endian 32-bit words",
    order: "positive blocks, then negative blocks; each block's magnitudes ascending",
    constants,
    digests,
  }, null, 2) + "\n");
  console.log(`wrote ${functions.length} x ${2 * blockCount} digests over ${inputs} inputs (Emscripten ${manifest.emscripten})`);
} else {
  const evaluators = {};
  parentPort.on("message", async job => {
    evaluators[job.target] ??= await evaluator(new URL(workerData.oracle), job.target);
    parentPort.postMessage({ job, block: hashBlock(job.block, job.negative, evaluators[job.target]) });
  });
}
