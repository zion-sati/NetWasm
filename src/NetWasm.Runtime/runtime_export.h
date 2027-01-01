// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#ifndef NETWASM_RUNTIME_EXPORT_H
#define NETWASM_RUNTIME_EXPORT_H

/* A runtime pack exports nothing itself: each program's link exports the runtime functions the program uses. */
#ifdef NETWASM_RUNTIME_PACK
#define NETWASM_EXPORT(name)
#define NETWASM_TEST_EXPORT(name)
#else
#define NETWASM_EXPORT(name) __attribute__((export_name(name)))
#define NETWASM_TEST_EXPORT(name) __attribute__((export_name(name)))
#endif

/* The tests also compile the collectors for the machine they run on, whose compiler knows no exports. */
#if defined(NETWASM_RUNTIME_PACK) || defined(NETWASM_NO_FINALIZATION) || !defined(__wasm__)
#define NETWASM_FINALIZATION_EXPORT(name)
#else
#define NETWASM_FINALIZATION_EXPORT(name) __attribute__((export_name(name)))
#endif

#endif
