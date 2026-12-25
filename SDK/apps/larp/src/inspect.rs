//! FRD Upgraded Reverse-Engineering PE64 & Console Zen 2 Opcode Inspector.
//! Adds per-section Shannon entropy (encryption/packing detection), R/W/X protection analysis,
//! `.pdata` unwind function counting, and static console-specific instruction scanning
//! (`clzero`, `rdpru`, `monitorx`, `mwaitx`, `clwb`).

use std::collections::BTreeMap;
use std::path::Path;

use anyhow::{Context, Result};
use larp_pe::implib::ImportLibrary;
use larp_pe::{ImageInfo, SectionInfo, layout};

#[derive(Default)]
struct ConsoleOpcodeScan {
    clzero: usize,
    rdpru: usize,
    monitorx: usize,
    mwaitx: usize,
    clwb: usize,
}

impl ConsoleOpcodeScan {
    fn total(&self) -> usize {
        self.clzero + self.rdpru + self.monitorx + self.mwaitx + self.clwb
    }
}

/// Scans executable sections for Xbox Scarlett / Zen 2 console opcodes that require
/// host emulation or hot-patching on Windows PCs.
fn scan_console_opcodes(info: &ImageInfo, data: &[u8]) -> ConsoleOpcodeScan {
    let mut stats = ConsoleOpcodeScan::default();
    for sec in info.sections.iter().filter(|s| s.is_executable()) {
        let Some(bytes) = sec.raw_slice(data) else {
            continue;
        };
        let mut i = 0;
        while i + 3 <= bytes.len() {
            match (bytes[i], bytes[i + 1], bytes[i + 2]) {
                (0x0F, 0x01, 0xFC) => {
                    stats.clzero += 1;
                    i += 3;
                    continue;
                }
                (0x0F, 0x01, 0xFD) => {
                    stats.rdpru += 1;
                    i += 3;
                    continue;
                }
                (0x0F, 0x01, 0xFA) => {
                    stats.monitorx += 1;
                    i += 3;
                    continue;
                }
                (0x0F, 0x01, 0xFB) => {
                    stats.mwaitx += 1;
                    i += 3;
                    continue;
                }
                (0x66, 0x0F, 0xAE) if i + 4 <= bytes.len() && (bytes[i + 3] >> 3) & 0b111 == 6 => {
                    stats.clwb += 1;
                    i += 4;
                    continue;
                }
                _ => {}
            }
            i += 1;
        }
    }
    stats
}

fn perm_tag(s: &SectionInfo) -> String {
    let r = if s.is_readable() { 'R' } else { '-' };
    let w = if s.is_writable() { 'W' } else { '-' };
    let x = if s.is_executable() { 'X' } else { '-' };
    if s.is_rwx() {
        format!("{r}{w}{x} [RWX!]")
    } else {
        format!("{r}{w}{x}")
    }
}

pub fn run(file: &Path, list_imports: bool, list_exports: bool) -> Result<()> {
    let data = std::fs::read(file).with_context(|| format!("reading {}", file.display()))?;
    let info = ImageInfo::parse(&data).with_context(|| format!("parsing {}", file.display()))?;

    println!("engine         FRD Reverse-Engineering Inspector");
    println!("file           {}", file.display());
    println!("blake3         {}", blake3::hash(&data).to_hex());
    if let Some(cv) = &info.codeview {
        println!("pdb            {}  (key {})", cv.pdb_path, cv.symbol_key());
    }
    println!(
        "kind           {}",
        if info.is_dll() { "dll" } else { "exe" }
    );
    println!(
        "subsystem      {} ({})",
        info.subsystem,
        info.subsystem_name()
    );
    println!(
        "image base     {:#x}  size {:#x}",
        info.image_base, info.size_of_image
    );
    println!("entry rva      {:#x}", info.entry_rva);
    println!(
        "stack          reserve {:#x} commit {:#x}",
        info.stack_reserve, info.stack_commit
    );
    println!(
        "dll flags      {:#06x}{}",
        info.dll_characteristics,
        dll_flags(info.dll_characteristics)
    );
    println!(
        "relocations    {}   exception table {} ({} functions)   load config {}",
        yes(info.has_relocations),
        yes(info.has_exception_table),
        info.exception_function_count,
        yes(info.has_load_config)
    );
    if let Some(tls) = &info.tls {
        println!("tls            {} callback(s)", tls.callback_rvas.len());
    }

    println!("\nsections (with FRD Shannon entropy & memory protection)");
    for s in &info.sections {
        let ent = s.entropy(&data);
        let note = if ent >= 7.20 { " [packed/compressed]" } else { "" };
        println!(
            "  {:<8} rva {:#010x} vsize {:#010x} raw {:#010x} perm {:<10} entropy {:>4.2}{note}",
            s.name.trim_end_matches('\0'),
            s.rva,
            s.virtual_size,
            s.file_size,
            perm_tag(s),
            ent
        );
    }

    let opcodes = scan_console_opcodes(&info, &data);
    if opcodes.total() > 0 {
        println!(
            "\nconsole opcodes (Zen 2 static scan): total {} (clzero {}, clwb {}, rdpru {}, monitorx {}, mwaitx {})",
            opcodes.total(),
            opcodes.clzero,
            opcodes.clwb,
            opcodes.rdpru,
            opcodes.monitorx,
            opcodes.mwaitx
        );
    }

    println!(
        "\nimports        {} functions from {} DLLs",
        info.import_count(),
        info.imports.len()
    );
    for m in &info.imports {
        println!("  {:<48} {:>5}", m.dll, m.entries.len());
        if list_imports {
            for e in &m.entries {
                println!("      {}", e.symbol);
            }
        }
    }
    if !info.delay_imports.is_empty() {
        println!("\ndelay-load imports");
        for m in &info.delay_imports {
            println!("  {:<48} {:>5}", m.dll, m.entries.len());
            if list_imports {
                for e in &m.entries {
                    println!("      {}", e.symbol);
                }
            }
        }
    }

    println!("\nexports        {}", info.exports.len());
    if list_exports {
        for e in &info.exports {
            let name = e.name.as_deref().unwrap_or("(by ordinal)");
            match (&e.rva, &e.forward) {
                (_, Some(fwd)) => println!("  {:>5}  {name} -> {fwd}", e.ordinal),
                (Some(rva), _) => println!("  {:>5}  {name}  {rva:#x}", e.ordinal),
                _ => println!("  {:>5}  {name}", e.ordinal),
            }
        }
    }
    Ok(())
}

pub fn lib_exports(lib: &Path, list: bool) -> Result<()> {
    let data = std::fs::read(lib).with_context(|| format!("reading {}", lib.display()))?;
    let parsed =
        ImportLibrary::parse(&data).with_context(|| format!("parsing {}", lib.display()))?;
    let mut by_dll: BTreeMap<String, Vec<String>> = BTreeMap::new();
    for i in &parsed.imports {
        by_dll
            .entry(i.dll.to_ascii_lowercase())
            .or_default()
            .push(i.export.to_string());
    }
    println!(
        "{} exports from {} DLLs ({} other members)",
        parsed.imports.len(),
        by_dll.len(),
        parsed.other_members
    );
    for (dll, names) in &by_dll {
        println!("{dll:<60} {:>5}", names.len());
        if list {
            for n in names {
                println!("    {n}");
            }
        }
    }
    Ok(())
}

fn yes(b: bool) -> &'static str {
    if b { "yes" } else { "no" }
}

fn dll_flags(v: u16) -> String {
    use layout::dll_flags::*;
    let names = [
        (HIGH_ENTROPY_VA, "high-entropy-va"),
        (DYNAMIC_BASE, "dynamic-base"),
        (FORCE_INTEGRITY, "force-integrity"),
        (NX_COMPAT, "nx"),
        (APPCONTAINER, "appcontainer"),
        (GUARD_CF, "cfg"),
    ];
    let set: Vec<_> = names
        .iter()
        .filter(|(f, _)| v & f != 0)
        .map(|(_, n)| *n)
        .collect();
    if set.is_empty() {
        String::new()
    } else {
        format!("  ({})", set.join(", "))
    }
}
