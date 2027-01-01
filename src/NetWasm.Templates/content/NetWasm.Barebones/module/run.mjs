// `dotnet run` starts this with the module's path. A browser runs the module the same way, with fetch in place of readFile.
import { readFile } from 'node:fs/promises';

const { instance } = await WebAssembly.instantiate(await readFile(process.argv[2]));
const { add, sum, memory } = instance.exports;

console.log(`add(2, 40) = ${add(2, 40)}`);

// The module's own data ends within the pages it starts with, so the numbers go in a new one of 64 KiB.
const numbers = [1, 2, 3, 4];
const address = memory.grow(1) * 65536;
new Int32Array(memory.buffer, address, numbers.length).set(numbers);
console.log(`sum(${numbers}) = ${sum(address, numbers.length)}`);
