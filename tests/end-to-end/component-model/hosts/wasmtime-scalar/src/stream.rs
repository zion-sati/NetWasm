use netwasm_wasmtime_scalar_host::{engine, load, wasi_linker};
use std::{env, path::PathBuf};
use wasmtime::{
    Error, Result, Store,
    component::{Linker, ResourceTable},
    error::Context,
};
use wasmtime_wasi::p2::pipe::MemoryOutputPipe;
use wasmtime_wasi::{WasiCtx, WasiCtxView, WasiView};

const ACCEPTANCE: &str = "netwasm:test-stream/acceptance@1.0.0";
const USAGE: &str = "usage: netwasm-wasmtime-stream-host [--deny] <component>";

struct HostState {
    table: ResourceTable,
    wasi: WasiCtx,
}

impl HostState {
    fn new(stdout: MemoryOutputPipe) -> Self {
        let mut builder = WasiCtx::builder();
        builder.stdout(stdout);
        Self {
            table: ResourceTable::new(),
            wasi: builder.build(),
        }
    }
}

impl WasiView for HostState {
    fn ctx(&mut self) -> WasiCtxView<'_> {
        WasiCtxView {
            ctx: &mut self.wasi,
            table: &mut self.table,
        }
    }
}

#[tokio::main(flavor = "current_thread")]
async fn main() -> Result<()> {
    let mut arguments = env::args_os().skip(1);
    let first = arguments.next().ok_or_else(|| Error::msg(USAGE))?;
    let denied = first == "--deny";
    let component_path = PathBuf::from(if denied {
        arguments.next().ok_or_else(|| Error::msg(USAGE))?
    } else {
        first
    });
    if arguments.next().is_some() {
        return Err(Error::msg("unexpected extra argument"));
    }

    let engine = engine()?;
    let component = load(&engine, &component_path)?;
    let stdout = MemoryOutputPipe::new(64);
    let mut store = Store::new(&engine, HostState::new(stdout.clone()));

    if denied {
        let linker = Linker::<HostState>::new(&engine);
        return match linker.instantiate_async(&mut store, &component).await {
            Ok(_) => Err(Error::msg(
                "component instantiated without wasi:cli/stdout",
            )),
            Err(_) if stdout.contents().is_empty() => {
                println!("WASI stream capability denial PASS");
                Ok(())
            }
            Err(error) => Err(error.context("managed code ran during capability denial")),
        };
    }

    let linker = wasi_linker(&engine)?;
    let instance = linker.instantiate_async(&mut store, &component).await?;
    let acceptance = instance
        .get_export_index(&mut store, None, ACCEPTANCE)
        .context("component export 'acceptance' was not found")?;
    let write = instance
        .get_export_index(&mut store, Some(&acceptance), "write")
        .context("component export 'acceptance.write' was not found")?;
    let write = instance.get_typed_func::<(), (u32,)>(&mut store, &write)?;
    let (result,) = write.call_async(&mut store, ()).await?;
    if result != 42 {
        return Err(Error::msg("WASI stream managed result mismatch"));
    }
    if stdout.contents().as_ref() != [1, 2, 3, 4] {
        return Err(Error::msg(format!(
            "WASI stream output mismatch: {:?}",
            stdout.contents()
        )));
    }

    println!("WASI stream component PASS");
    Ok(())
}
