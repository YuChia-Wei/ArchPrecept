#![doc = include_str!("../README.md")]
#![forbid(unsafe_code)]
use archprecept_analyzers_core::{Report, check};
use std::{env, ffi::OsString, fs, path::PathBuf, process::ExitCode};

const USAGE: &str = "Usage: cargo archprecept check [directory] [--config <file>] [--json]
       cargo archprecept schema
       cargo archprecept --version
Defaults: current directory and <directory>/archprecept.json
Exit code: 0 clean, 1 findings, 2 incomplete scan or invalid input";

fn main() -> ExitCode {
    let mut args = env::args_os().skip(1).peekable();
    if args.peek().is_some_and(|arg| arg == "archprecept") {
        args.next();
    }
    let args: Vec<_> = args.collect();
    if args.len() == 1 && args[0] == "schema" {
        print!("{}", archprecept_analyzers_core::CONFIGURATION_SCHEMA);
        return ExitCode::SUCCESS;
    }
    if args.len() == 1 && (args[0] == "--version" || args[0] == "-V") {
        println!("cargo-archprecept {}", env!("CARGO_PKG_VERSION"));
        return ExitCode::SUCCESS;
    }
    if args.iter().any(|arg| arg == "-h" || arg == "--help") {
        println!("{USAGE}");
        return ExitCode::SUCCESS;
    }
    let json = args.iter().any(|arg| arg == "--json");
    match run(args) {
        Ok(report) => {
            if json {
                println!(
                    "{}",
                    serde_json::to_string(&report).expect("serializable report")
                );
            } else {
                show(&report);
            }
            if report.has_candidates() {
                ExitCode::from(2)
            } else if report.is_clean() {
                ExitCode::SUCCESS
            } else {
                ExitCode::FAILURE
            }
        }
        Err(reason) => {
            if json {
                println!(
                    "{}",
                    serde_json::json!({"language":"rust", "status":"not-evaluated", "reason":reason})
                );
            } else {
                eprintln!("not evaluated: {reason}");
            }
            ExitCode::from(2)
        }
    }
}

fn run(args: Vec<OsString>) -> Result<Report, String> {
    let mut args = args.into_iter();
    if !args.next().is_some_and(|arg| arg == "check") {
        return Err(USAGE.into());
    }
    let mut root = None;
    let mut config = None;
    while let Some(arg) = args.next() {
        if arg == "--json" {
            continue;
        } else if arg == "--config" && config.is_none() {
            let file = args.next().ok_or(USAGE)?;
            if file.to_string_lossy().starts_with('-') {
                return Err(USAGE.into());
            }
            config = Some(PathBuf::from(file));
        } else if root.is_none() && !arg.to_string_lossy().starts_with('-') {
            root = Some(PathBuf::from(arg));
        } else {
            return Err(USAGE.into());
        }
    }
    let root = root.unwrap_or_else(|| PathBuf::from("."));
    let implicit = config.is_none();
    let config = config.unwrap_or_else(|| root.join("archprecept.json"));
    let text = match fs::read_to_string(&config) {
        Ok(text) => text,
        Err(e) if implicit && e.kind() == std::io::ErrorKind::NotFound => "{}".into(),
        Err(e) => return Err(format!("{}: {e}", config.display())),
    };
    check(root, &text)
}

fn show(report: &Report) {
    for s in &report.skipped {
        println!("{} {} skipped ({})", s.diagnostic, s.subject, s.reason);
    }
    for check in &report.checks {
        println!(
            "{} [{} / {} / {}] {} -> {}",
            check.diagnostic,
            check.mechanism,
            check.coverage,
            check.activation,
            check.subject,
            check.targets.join(", ")
        );
        if check.findings.is_empty() {
            println!("  no matches");
        }
        for f in &check.findings {
            let level = if f.candidate {
                "candidate"
            } else {
                &check.severity
            };
            println!(
                "  {}:{}:{}: {} {}: {} ({} {})",
                f.file, f.line, f.column, level, check.diagnostic, check.message, f.kind, f.target
            );
        }
    }
}
