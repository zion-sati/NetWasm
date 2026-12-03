use netwasm_wasmtime_scalar_host::{WasiHostState, engine, load};
use std::{env, path::PathBuf};

use wasmtime::{
    Error, Result, Store,
    component::{HasSelf, Linker, bindgen},
};
use wasmtime_wasi::WasiCtx;

const SAMPLE: u64 = 0x0123_4567_89ab_cdef;

bindgen!({
    path: "../../fixtures/browser-wasi-wit",
    world: "test-wasi",
    imports: { default: trappable },
    exports: { default: async },
});

// The fixture's random numbers are fixed; the NetWasm runtime's own environment and
// standard error come from Wasmtime's WASI 0.3.
impl wasi::random::random::Host for WasiHostState {
    fn get_random_bytes(&mut self, length: u64) -> Result<Vec<u8>> {
        let length = usize::try_from(length)
            .map_err(|_| Error::msg("random byte length does not fit the host"))?;
        Ok(vec![0x5a; length])
    }

    fn get_random_u64(&mut self) -> Result<u64> {
        Ok(SAMPLE)
    }
}

#[tokio::main(flavor = "current_thread")]
async fn main() -> Result<()> {
    let mut arguments = env::args_os().skip(1);
    let component_path = PathBuf::from(
        arguments
            .next()
            .ok_or_else(|| Error::msg("usage: netwasm-wasmtime-wasi-host <component>"))?,
    );
    if arguments.next().is_some() {
        return Err(Error::msg("unexpected extra argument"));
    }

    let engine = engine()?;
    let component = load(&engine, &component_path)?;
    let mut linker = Linker::<WasiHostState>::new(&engine);
    wasmtime_wasi::p3::cli::add_to_linker(&mut linker)?;
    wasi::random::random::add_to_linker::<WasiHostState, HasSelf<WasiHostState>>(
        &mut linker,
        |state| state,
    )?;
    let mut store = Store::new(&engine, WasiHostState::new(WasiCtx::builder().build()));
    let bindings = TestWasi::instantiate_async(&mut store, &component, &linker).await?;
    let acceptance = bindings.netwasm_test_wasi_acceptance();
    if acceptance.call_sample(&mut store).await? != SAMPLE {
        return Err(Error::msg("WASI random result mismatch"));
    }

    println!("WASI 0.3 component PASS");
    Ok(())
}
